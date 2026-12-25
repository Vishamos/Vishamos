using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 고른 렌더러만 방송 카메라와 같은 모습으로 찍는다(명세 15 x3·x4). 바꾼 레이어·그림자는 찍고 나서 바로 되돌린다
public class TransitionCapture
{
    private const int CaptureLayer = 30; // 이름 없는 레이어. 찍는 동안만 쓴다
    private const RenderTextureFormat Format = RenderTextureFormat.ARGBHalf;

    private struct Changed
    {
        public Renderer renderer;
        public int layer;
        public ShadowCastingMode shadow;
    }

    private readonly Camera camera;
    private readonly UniversalAdditionalCameraData data;
    private readonly List<Changed> changed = new List<Changed>();
    private readonly List<Renderer> found = new List<Renderer>();
    private readonly List<Renderer> casters = new List<Renderer>();
    private readonly List<ChatBoard> boards = new List<ChatBoard>();

    public TransitionCapture(Transform parent)
    {
        var go = new GameObject("TransitionCamera");
        go.transform.SetParent(parent, false);
        camera = go.AddComponent<Camera>();
        camera.enabled = false;
        data = camera.GetUniversalAdditionalCameraData();
    }

    // 켜져 있는 렌더러. 채팅창은 뺀다(x13)
    public void Collect(GameObject root, List<Renderer> into)
    {
        if (!root || !root.activeInHierarchy)
            return;
        root.GetComponentsInChildren(false, found);
        root.GetComponentsInChildren(false, boards);
        foreach (Renderer r in found)
            if (r.enabled && !r.forceRenderingOff && !IsChat(r))
                into.Add(r);
    }

    private bool IsChat(Renderer r)
    {
        foreach (ChatBoard board in boards)
            if (r.transform.IsChildOf(board.transform))
                return true;
        return false;
    }

    public void Render(Camera view, List<Renderer> targets, bool withShadows, ref RenderTexture image)
    {
        int width = view.pixelWidth;
        int height = view.pixelHeight;
        if (!image)
            image = RenderTexture.GetTemporary(width, height, 0, Format, RenderTextureReadWrite.Linear);
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24, Format, RenderTextureReadWrite.Linear, Samples(view));
        RenderTexture active = RenderTexture.active;
        try
        {
            foreach (Renderer r in targets)
                if (r)
                    Change(r, r.shadowCastingMode);
            if (withShadows)
            {
                casters.Clear();
                Collect(SpaceManager.CurrentObject, casters);
                Collect(CharacterManager.CurrentObject, casters);
                foreach (Renderer r in casters)
                    if (r.shadowCastingMode != ShadowCastingMode.Off && r.gameObject.layer != CaptureLayer)
                        Change(r, ShadowCastingMode.ShadowsOnly);
            }

            camera.CopyFrom(view);
            camera.enabled = false;
            camera.targetTexture = target;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.projectionMatrix = view.projectionMatrix;
            camera.cullingMask = 1 << CaptureLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            camera.Render();
            Graphics.Blit(target, image);
        }
        finally
        {
            foreach (Changed c in changed)
                if (c.renderer)
                {
                    c.renderer.gameObject.layer = c.layer;
                    c.renderer.shadowCastingMode = c.shadow;
                }
            changed.Clear();
            camera.targetTexture = null;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private void Change(Renderer r, ShadowCastingMode mode)
    {
        changed.Add(new Changed { renderer = r, layer = r.gameObject.layer, shadow = r.shadowCastingMode });
        r.gameObject.layer = CaptureLayer;
        r.shadowCastingMode = mode;
        // 찍은 뒤 같은 프레임에 트래킹이 자세를 바꾸면 방송 화면이 찍을 때 자세로 남는다. 그 화면까지 필요해 되돌리지 않는다
        if (r is SkinnedMeshRenderer skinned)
            skinned.forceMatrixRecalculationPerRender = true;
    }

    private static int Samples(Camera view)
    {
        if (!view.allowMSAA)
            return 1;
        if (view.targetTexture)
            return view.targetTexture.antiAliasing;
        return UniversalRenderPipeline.asset ? UniversalRenderPipeline.asset.msaaSampleCount : 1;
    }

    public void Release(ref RenderTexture image)
    {
        if (image)
            RenderTexture.ReleaseTemporary(image);
        image = null;
    }
}
