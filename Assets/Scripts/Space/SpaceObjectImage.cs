using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

// 그림을 받는 배치 오브젝트의 프리팹에 붙인다(명세 09 o4). 읽기·한도·실패는 면 그림과 같다(f13·f13a)
public class SpaceObjectImage : MonoBehaviour
{
    [Tooltip("그림을 보여 줄 Quad. 프리팹 루트가 아닌 자식으로 둔다(가로 1, 세로는 그림 비율로 코드가 맞춤)")]
    [SerializeField] private Renderer target;
    [Tooltip("그림을 입힐 때 쓰는 머티리얼. 복제해서 _BaseMap만 바꾼다")]
    [SerializeField] private Material imageMaterial;

    private string objectId;
    private Action<SpaceObjectImage> onReverted;
    private Material material;
    private Texture2D texture;
    private string image;
    private string shownName;
    private string pendingName;
    private string baseImage;
    private bool pending;
    private int loadId;
    private CancellationTokenSource cts;

    public bool IsValid => target && imageMaterial && target.transform != transform;
    public string Image => image;
    public bool IsLoading => pending;

    // 지금 그림을 읽고 있는 오브젝트가 있으면 그것이 끝났는지 묻는 함수, 없으면 null(명세 15 x22a)
    public static Func<bool> LoadingOf(List<GameObject> targets)
    {
        var images = new List<SpaceObjectImage>();
        foreach (GameObject go in targets)
        {
            SpaceObjectImage img = go.GetComponentInChildren<SpaceObjectImage>(true);
            if (img && img.pending)
                images.Add(img);
        }
        if (images.Count == 0)
            return null;
        return () => images.Exists(img => img && img.pending);
    }

    public void Init(string objectId, Action<SpaceObjectImage> onReverted)
    {
        this.objectId = objectId;
        this.onReverted = onReverted;
        material = new Material(imageMaterial);
        target.sharedMaterial = material;
        target.enabled = false;
    }

    // startup: 켤 때 저장된 그림을 읽지 못하면 저장값은 두고 보이지 않게 한다(명세 09 o11)
    public void SetImage(string name, bool startup = false)
    {
        if (name == null)
        {
            CancelLoad();
            ReleaseTexture();
            image = null;
            target.enabled = false;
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
        if (startup)
            baseImage = name;
        else if (!pending)
            baseImage = image;
        CancelLoad();
        pending = true;
        pendingName = name;
        image = name;
        cts = new CancellationTokenSource();
        _ = LoadAsync(name, loadId, cts.Token);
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
        if (!this || requestId != loadId)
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
            Destroy(tex);
            Fail(name, "이미지 형식 오류");
            return;
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 4;
        Complete(name, tex);
    }

    private void Complete(string name, Texture2D tex)
    {
        Texture2D old = texture;
        texture = tex;
        shownName = name;
        material.SetTexture("_BaseMap", tex);
        pending = false;
        pendingName = null;
        // 명세 09 o8a: 가로 1, 세로는 그림 비율
        Vector3 scale = target.transform.localScale;
        target.transform.localScale = new Vector3(1f, tex.height / (float)tex.width, scale.z);
        target.enabled = true;
        if (old)
            Destroy(old);
    }

    // 명세 09 f13a: 이전 값으로 되돌린다. 보이는 그림이 없으면 계속 보이지 않는다
    private void Fail(string name, string reason)
    {
        pending = false;
        pendingName = null;
        image = baseImage;
        SocketManager.Report("warn", $"[공간] {objectId} 그림을 읽지 못함: {name} ({reason})");
        onReverted?.Invoke(this);
    }

    private void ReleaseTexture()
    {
        if (texture)
            Destroy(texture);
        texture = null;
        shownName = null;
        if (material)
            material.SetTexture("_BaseMap", null);
    }

    private void OnDestroy()
    {
        CancelLoad();
        if (texture)
            Destroy(texture);
        if (material)
            Destroy(material);
    }
}
