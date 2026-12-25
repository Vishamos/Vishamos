using System;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// 공간 프리팹의 면 하나. 그림이 있으면 원래 면을 끄고 코드가 만든 Quad를 둔다(명세 09 f4·f5). 읽기는 f13·f13a
public class SpaceFace
{
    public const float DefaultSize = 10f;
    private const float OffsetLimit = 100f;
    private const float MinSize = 0.1f;
    private const float MaxSize = 200f;
    private const int MaxRepeat = 100;

    public struct Values
    {
        public bool hasOn, hasImage, hasX, hasY, hasZ, hasSize, hasRepeatX, hasRepeatY;
        public bool on;
        public string image;
        public float x, y, z, size;
        public int repeatX, repeatY;
    }

    private static Mesh quadMesh;

    private readonly string id;
    private readonly SpaceRoot.Face def;
    private readonly Transform root;
    private readonly Vector3 basePosition;
    private readonly bool defaultOn;
    private readonly Action<SpaceFace> onReverted;

    private bool on;
    private string image;
    private Vector3 offset;
    private float size = DefaultSize;
    private int repeatX = 1;
    private int repeatY = 1;

    private GameObject quad;
    private Material material;
    private Texture2D texture;
    private string shownName;
    private bool pending;
    private string pendingName;
    private string baseImage;
    private bool startupHide;
    private bool failedHidden;
    private int loadId;
    private CancellationTokenSource cts;
    private bool disposed;

    public string Id => id;
    public string Image => image;
    public Vector3 BasePosition => basePosition;
    public Vector3 Offset => offset;
    public int RepeatX => repeatX;
    public int RepeatY => repeatY;
    public Quaternion Rotation => FaceRotation(id);
    public float Aspect => texture ? texture.width / (float)texture.height : 1f;
    // 명세 09 f12a: 그림이 있고 읽는 중이 아닐 때만
    public bool CanFit => texture && !pending;
    public bool IsLoading => on && pending;

    public SpaceFace(Transform root, SpaceRoot.Face def, Values saved, Action<SpaceFace> onReverted)
    {
        this.root = root;
        this.def = def;
        this.onReverted = onReverted;
        id = def.Id;
        basePosition = root.InverseTransformPoint(def.Target.bounds.center);
        on = defaultOn = def.Target.enabled && def.Target.gameObject.activeSelf;
        Set(saved);
        if (pending)
        {
            baseImage = image;
            startupHide = true;
        }
        Refresh();
    }

    // 명세 09 f4: 앞면이 보는 방향과 그림 위쪽. Quad는 앞면이 로컬 -Z를 향하므로 바라보는 방향이 -N
    private static Quaternion FaceRotation(string faceId)
    {
        switch (faceId)
        {
            case "floor": return Quaternion.LookRotation(Vector3.down, Vector3.back);
            case "ceiling": return Quaternion.LookRotation(Vector3.up, Vector3.forward);
            case "left": return Quaternion.LookRotation(Vector3.right, Vector3.up);
            case "right": return Quaternion.LookRotation(Vector3.left, Vector3.up);
            default: return Quaternion.LookRotation(Vector3.back, Vector3.up);
        }
    }

    public static bool TryParse(JToken token, out Values v)
    {
        v = default;
        if (token is not JObject o)
            return false;
        foreach (JProperty p in o.Properties())
        {
            JToken t = p.Value;
            switch (p.Name)
            {
                case "on":
                    if (t.Type != JTokenType.Boolean)
                        return false;
                    v.hasOn = true;
                    v.on = (bool)t;
                    break;
                case "image":
                    if (t.Type == JTokenType.Null)
                        v.image = null;
                    else if (!SpaceImageStore.IsValidName(v.image = SocketManager.AsString(t)))
                        return false;
                    v.hasImage = true;
                    break;
                case "x":
                    if (!TryRange(t, -OffsetLimit, OffsetLimit, out v.x))
                        return false;
                    v.hasX = true;
                    break;
                case "y":
                    if (!TryRange(t, -OffsetLimit, OffsetLimit, out v.y))
                        return false;
                    v.hasY = true;
                    break;
                case "z":
                    if (!TryRange(t, -OffsetLimit, OffsetLimit, out v.z))
                        return false;
                    v.hasZ = true;
                    break;
                case "size":
                    if (!TryRange(t, MinSize, MaxSize, out v.size))
                        return false;
                    v.hasSize = true;
                    break;
                case "repeat_x":
                    if (!TryRepeat(t, out v.repeatX))
                        return false;
                    v.hasRepeatX = true;
                    break;
                case "repeat_y":
                    if (!TryRepeat(t, out v.repeatY))
                        return false;
                    v.hasRepeatY = true;
                    break;
            }
        }
        return true;
    }

    public static bool TryRange(JToken t, float min, float max, out float value)
    {
        value = 0f;
        if (t is not JValue jv || !(jv.Value is long || jv.Value is int || jv.Value is double || jv.Value is float || jv.Value is decimal))
            return false;
        double d = Convert.ToDouble(jv.Value);
        if (double.IsNaN(d) || double.IsInfinity(d) || d < min || d > max)
            return false;
        value = (float)d;
        return true;
    }

    private static bool TryRepeat(JToken t, out int value)
    {
        value = 0;
        if (!SocketManager.TryGetLong(t, out long l) || l < 1 || l > MaxRepeat)
            return false;
        value = (int)l;
        return true;
    }

    public static bool InRange(Vector3 offset, float size) =>
        Mathf.Abs(offset.x) <= OffsetLimit && Mathf.Abs(offset.y) <= OffsetLimit && Mathf.Abs(offset.z) <= OffsetLimit
        && size >= MinSize && size <= MaxSize;

    public JObject ToJson() => new JObject
    {
        ["on"] = on,
        ["image"] = image == null ? JValue.CreateNull() : new JValue(image),
        ["x"] = offset.x,
        ["y"] = offset.y,
        ["z"] = offset.z,
        ["size"] = size,
        ["repeat_x"] = repeatX,
        ["repeat_y"] = repeatY,
    };

    public void Apply(Values v)
    {
        Set(v);
        UpdateLayout();
        Refresh();
    }

    // 명세 09 f10a
    public void ResetToDefault()
    {
        on = defaultOn;
        offset = Vector3.zero;
        size = DefaultSize;
        repeatX = 1;
        repeatY = 1;
        SetImage(null);
        UpdateLayout();
        Refresh();
    }

    // 맞춤 결과. 호출하는 쪽이 범위를 확인했다
    public void ApplyFit(Vector3 newOffset, float newSize)
    {
        offset = newOffset;
        size = newSize;
        UpdateLayout();
    }

    private void Set(Values v)
    {
        if (v.hasOn) on = v.on;
        if (v.hasX) offset.x = v.x;
        if (v.hasY) offset.y = v.y;
        if (v.hasZ) offset.z = v.z;
        if (v.hasSize) size = v.size;
        if (v.hasRepeatX) repeatX = v.repeatX;
        if (v.hasRepeatY) repeatY = v.repeatY;
        if (v.hasImage)
            SetImage(v.image);
    }

    // 같은 그림을 다시 보내면(슬라이더) 다시 읽지 않는다(명세 09 f13)
    private void SetImage(string name)
    {
        if (name == null)
        {
            CancelLoad();
            ReleaseTexture();
            image = null;
            failedHidden = false;
            startupHide = false;
            return;
        }
        if (name == shownName)
        {
            CancelLoad();
            image = name;
            return;
        }
        if (pending && name == pendingName)
            return;
        StartLoad(name);
    }

    private void CancelLoad()
    {
        loadId++;
        cts?.Cancel();
        cts?.Dispose();
        cts = null;
        pending = false;
        pendingName = null;
    }

    private void StartLoad(string name)
    {
        if (!pending)
            baseImage = image;
        CancelLoad();
        pending = true;
        pendingName = name;
        image = name;
        cts = new CancellationTokenSource();
        _ = LoadAsync(name, loadId, cts.Token);
    }

    private async Awaitable LoadAsync(string name, int requestId, CancellationToken token)
    {
        SpaceImageStore.ReadResult result;
        try
        {
            string folder = SpaceImageStore.ResolveFolder(out _);
            await Awaitable.BackgroundThreadAsync();
            result = SpaceImageStore.Read(folder, name, token);
            await Awaitable.MainThreadAsync();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e)
        {
            result = new SpaceImageStore.ReadResult { reason = e.GetType().Name };
        }
        if (disposed || requestId != loadId)
            return;

        if (!result.Ok)
        {
            Fail(name, result.reason);
            return;
        }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        bool ok = false;
        try
        {
            ok = tex.LoadImage(result.bytes, true);
        }
        catch (Exception)
        {
        }
        if (!ok || !SpaceImageStore.IsAllowedSize(tex.width, tex.height))
        {
            UnityEngine.Object.Destroy(tex);
            Fail(name, "이미지 형식 오류");
            return;
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;
        Complete(name, tex);
    }

    private void Complete(string name, Texture2D tex)
    {
        Texture2D old = texture;
        EnsureQuad();
        texture = tex;
        shownName = name;
        material.SetTexture("_BaseMap", tex);
        pending = false;
        pendingName = null;
        failedHidden = false;
        startupHide = false;
        if (old)
            UnityEngine.Object.Destroy(old);
        UpdateLayout();
        Refresh();
    }

    // 명세 09 f13a: 이전 값으로 되돌린다. 그래도 그림이 있어야 하는데 못 보이면 원래 면 대신 그 면을 숨긴다
    private void Fail(string name, string reason)
    {
        pending = false;
        pendingName = null;
        image = baseImage;
        startupHide = false;
        failedHidden = image != null && texture == null;
        SocketManager.Report("warn", $"[공간] {id} 그림을 읽지 못함: {name} ({reason})");
        Refresh();
        onReverted?.Invoke(this);
    }

    private void ReleaseTexture()
    {
        if (texture)
            UnityEngine.Object.Destroy(texture);
        texture = null;
        shownName = null;
        if (material)
            material.SetTexture("_BaseMap", null);
    }

    private static Mesh QuadMesh()
    {
        if (!quadMesh)
        {
            quadMesh = new Mesh { name = "SpaceFaceQuad" };
            quadMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            quadMesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            quadMesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quadMesh.RecalculateBounds();
        }
        return quadMesh;
    }

    // 원래 면의 로컬 회전·크기가 섞이지 않게 공간 루트의 자식으로 만든다
    private void EnsureQuad()
    {
        if (quad)
            return;
        quad = new GameObject($"SpaceFace_{id}");
        quad.layer = def.Target.gameObject.layer;
        quad.transform.SetParent(root, false);
        quad.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
        var mr = quad.AddComponent<MeshRenderer>();
        material = new Material(def.ImageMaterial);
        mr.sharedMaterial = material;
        mr.shadowCastingMode = def.Target.shadowCastingMode;
        mr.receiveShadows = def.Target.receiveShadows;
        quad.SetActive(false);
    }

    private void UpdateLayout()
    {
        if (!quad)
            return;
        Transform t = quad.transform;
        t.localPosition = basePosition + offset;
        t.localRotation = FaceRotation(id);
        t.localScale = new Vector3(size * repeatX, size / Aspect * repeatY, 1f);
        material.SetTextureScale("_BaseMap", new Vector2(repeatX, repeatY));
    }

    // 명세 09 f4·f13a·f15: 원래 면은 그림이 없을 때만. 시작 때 그림을 읽는 중이거나 읽지 못한 면은 원래 면도 숨긴다
    private void Refresh()
    {
        bool hasImage = texture && !failedHidden;
        if (def.Target)
            def.Target.enabled = on && !hasImage && !startupHide && !failedHidden;
        if (quad)
            quad.SetActive(on && hasImage);
    }

    public void Dispose()
    {
        disposed = true;
        CancelLoad();
        if (texture)
            UnityEngine.Object.Destroy(texture);
        if (material)
            UnityEngine.Object.Destroy(material);
        if (quad)
            UnityEngine.Object.Destroy(quad);
        texture = null;
        material = null;
        quad = null;
    }
}
