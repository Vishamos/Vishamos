using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum ETransitionEffect { none, fade, dissolve, iris, scan, pop, flash }

// 함께 찍어 그림 한 장으로 그리는 묶음 하나(명세 15 x9a·x24a). 찍은 그림, 가릴 렌더러, 화면에 그리는 면을 갖는다
public class TransitionLayer
{
    private const int MaxRects = 8; // 셰이더 MAX_RECTS
    private const float NearMargin = 0.02f;

    private static readonly int OldTexId = Shader.PropertyToID("_OldTex");
    private static readonly int NewTexId = Shader.PropertyToID("_NewTex");
    private static readonly int EffectId = Shader.PropertyToID("_Effect");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int ZTestId = Shader.PropertyToID("_ZTest");
    private static readonly int HasOldId = Shader.PropertyToID("_HasOld");
    private static readonly int HasNewId = Shader.PropertyToID("_HasNew");
    private static readonly int OldOffsetId = Shader.PropertyToID("_OldOffset");
    private static readonly int ViewDepthId = Shader.PropertyToID("_ViewDepth");
    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int RectId = Shader.PropertyToID("_Rect");
    private static readonly int OldRectsId = Shader.PropertyToID("_OldRects");
    private static readonly int NewRectsId = Shader.PropertyToID("_NewRects");
    private static readonly int OldCountId = Shader.PropertyToID("_OldCount");
    private static readonly int NewCountId = Shader.PropertyToID("_NewCount");
    private static readonly int SplitId = Shader.PropertyToID("_Split");

    // 한 번 훑어 얻은 화면 범위
    private class Area
    {
        public readonly Vector4[] rects = new Vector4[MaxRects];
        public int count;
        public float depth = float.MaxValue;
        public int order;
    }

    private readonly ETransitionPart part;
    private readonly TransitionCapture capture;
    private readonly Area oldArea = new Area();
    private readonly Area newArea = new Area();
    private readonly List<GameObject> targets = new List<GameObject>();
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly Material material;
    private readonly MeshRenderer surface;
    private RenderTexture oldImage;
    private RenderTexture newImage;
    private Transform anchor; // 옛 그림이 따라가는 손(x20)
    private Vector3 anchorStart;
    private int drawnFrame = -1;

    public List<GameObject> Targets => targets;
    public List<Renderer> Renderers => renderers;
    public MeshRenderer Surface => surface;
    public bool HasOld => oldImage;
    public bool IsDrawn => drawnFrame == Time.frameCount;
    public bool AnchorLost => anchor is not null && !anchor;
    public Vector2 Center { get; set; } = new Vector2(0.5f, 0.5f);
    public bool Split { get; set; } // x18a

    private bool IsHand => part == ETransitionPart.leftHand || part == ETransitionPart.rightHand;

    public TransitionLayer(ETransitionPart part, TransitionCapture capture, Shader shader, Mesh mesh, Transform parent)
    {
        this.part = part;
        this.capture = capture;
        material = new Material(shader);
        bool front = part == ETransitionPart.front;
        bool space = part == ETransitionPart.space;
        material.SetFloat(ZTestId, (float)(front || space ? CompareFunction.Always : CompareFunction.LessEqual));
        if (space)
            material.renderQueue = (int)RenderQueue.Background; // 불투명보다 먼저 그려 캐릭터가 앞에 남는다(x7a)

        var go = new GameObject($"Transition_{part}");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface = go.AddComponent<MeshRenderer>();
        surface.sharedMaterial = material;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
        surface.lightProbeUsage = LightProbeUsage.Off;
        surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
        surface.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        surface.sortingOrder = space ? short.MinValue : 0;
        surface.enabled = false;
    }

    // 보이는 것이 없으면 찍지 않고 HasOld가 false로 남는다
    public void CaptureOld(Camera view, List<GameObject> olds)
    {
        if (!Scan(view, olds, oldArea))
            return;
        if (IsHand && olds[0].transform.parent)
        {
            anchor = olds[0].transform.parent;
            anchorStart = view.WorldToViewportPoint(olds[0].transform.position);
        }
        capture.Render(view, renderers, part != ETransitionPart.front, ref oldImage);
    }

    // 지금 새것이 보이는지
    public bool ScanNew(Camera view) => Scan(view, targets, newArea);

    public void CaptureNew(Camera view)
    {
        capture.Render(view, renderers, part != ETransitionPart.front, ref newImage);
    }

    // progress 0이면 옛 그림만 그린다. ScanNew(그리고 0보다 크면 CaptureNew) 뒤에 부른다
    public void Draw(Camera view, ETransitionEffect effect, float progress, Color glow)
    {
        bool hasNew = progress > 0f && renderers.Count > 0;
        material.SetTexture(OldTexId, oldImage);
        material.SetTexture(NewTexId, newImage);
        material.SetFloat(HasOldId, oldImage ? 1f : 0f);
        material.SetFloat(HasNewId, hasNew ? 1f : 0f);
        material.SetFloat(EffectId, (float)effect);
        material.SetFloat(ProgressId, progress);
        material.SetColor(GlowColorId, glow);
        material.SetVector(CenterId, Center);
        material.SetVectorArray(OldRectsId, oldArea.rects);
        material.SetVectorArray(NewRectsId, newArea.rects);
        material.SetFloat(OldCountId, oldArea.count);
        material.SetFloat(NewCountId, newArea.count);
        material.SetFloat(SplitId, Split && oldArea.count > 0 && newArea.count > 0 ? 1f : 0f);
        Vector2 offset = anchor ? view.WorldToViewportPoint(anchor.position) - anchorStart : Vector3.zero;
        material.SetVector(OldOffsetId, offset);
        material.SetVector(RectId, part == ETransitionPart.space ? new Vector4(0f, 0f, 1f, 1f) : Union(offset));

        float near = view.nearClipPlane + NearMargin;
        float depth = part == ETransitionPart.front ? near : Mathf.Max(near, Mathf.Min(oldArea.depth, newArea.depth));
        if (part == ETransitionPart.space)
            depth = view.farClipPlane * 0.5f;
        material.SetFloat(ViewDepthId, depth);
        if (part == ETransitionPart.front)
            surface.sortingOrder = Mathf.Max(oldArea.order, newArea.order);
        // 정점은 셰이더가 정한다. 여기 위치는 컬링과 반투명끼리의 앞뒤 순서에 쓰인다
        surface.transform.SetPositionAndRotation(view.transform.position + view.transform.forward * depth, view.transform.rotation);
        drawnFrame = Time.frameCount;
    }

    private Vector4 Union(Vector2 oldOffset)
    {
        var rect = new Vector4(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (int i = 0; i < oldArea.count; i++)
            rect = Merge(rect, oldArea.rects[i] + new Vector4(oldOffset.x, oldOffset.y, oldOffset.x, oldOffset.y));
        for (int i = 0; i < newArea.count; i++)
            rect = Merge(rect, newArea.rects[i]);
        return rect.x <= rect.z ? rect : new Vector4(0f, 0f, 1f, 1f);
    }

    private static Vector4 Merge(Vector4 a, Vector4 b) =>
        new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.z, b.z), Mathf.Max(a.w, b.w));

    // renderers에 보이는 렌더러를 모으고 대상마다 화면 범위를 구한다. 대상이 MaxRects보다 많으면 나머지는 마지막 범위에 합친다
    private bool Scan(Camera view, List<GameObject> roots, Area area)
    {
        renderers.Clear();
        area.count = 0;
        area.depth = float.MaxValue;
        area.order = 0;
        foreach (GameObject root in roots)
        {
            int start = renderers.Count;
            capture.Collect(root, renderers);
            if (renderers.Count == start)
                continue;
            Vector4 rect = Measure(view, start, ref area.depth);
            if (area.count < MaxRects)
                area.rects[area.count++] = rect;
            else
                area.rects[MaxRects - 1] = Merge(area.rects[MaxRects - 1], rect);
            if (part == ETransitionPart.front && root.TryGetComponent(out SortingGroup sorting))
                area.order = Mathf.Max(area.order, sorting.sortingOrder);
        }
        return renderers.Count > 0;
    }

    private Vector4 Measure(Camera view, int start, ref float nearest)
    {
        var rect = new Vector4(1f, 1f, 0f, 0f);
        for (int i = start; i < renderers.Count; i++)
        {
            Bounds bounds = renderers[i].bounds;
            for (int k = 0; k < 8; k++)
            {
                var sign = new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1);
                Vector3 p = view.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                nearest = Mathf.Min(nearest, p.z);
                if (p.z < view.nearClipPlane)
                    return new Vector4(0f, 0f, 1f, 1f);
                rect = Merge(rect, new Vector4(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y), Mathf.Clamp01(p.x), Mathf.Clamp01(p.y)));
            }
        }
        return rect;
    }

    public void Clear()
    {
        capture.Release(ref oldImage);
        capture.Release(ref newImage);
        targets.Clear();
        renderers.Clear();
        oldArea.count = newArea.count = 0;
        oldArea.depth = newArea.depth = float.MaxValue;
        oldArea.order = newArea.order = 0;
        anchor = null;
        drawnFrame = -1;
    }

    public void Dispose()
    {
        Clear();
        UnityEngine.Object.Destroy(material);
        if (surface)
            UnityEngine.Object.Destroy(surface.gameObject);
    }
}
