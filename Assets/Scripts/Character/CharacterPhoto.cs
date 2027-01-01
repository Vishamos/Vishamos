using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 컨트롤러 키 character_photo로 지금 캐릭터를 방송 화면과 따로 찍어 투명 PNG로 저장한다. 명세 16 ph1∼ph20.
// 배치: CharacterManager가 자기 오브젝트에 붙인다. 값을 바꿔 두려면 그 오브젝트에 미리 붙인다. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class CharacterPhoto : MonoBehaviour
{
    private const int PhotoLayer = 29; // 이름 없는 레이어. 전환 연출은 30을 쓴다
    private static readonly Vector3 studioOrigin = new Vector3(0f, -1000f, 0f);

    [Tooltip("그림 가로(픽셀)")]
    [Min(16)] [SerializeField] private int photoWidth = 2160;
    [Tooltip("그림 세로(픽셀)")]
    [Min(16)] [SerializeField] private int photoHeight = 3840;
    [Tooltip("MSAA. 1, 2, 4, 8만 쓴다(다른 값은 가까운 값으로)")]
    [Range(1, 8)] [SerializeField] private int photoSamples = 4;
    [Tooltip("세로 화각(도). 좁을수록 원근 왜곡이 적다")]
    [Range(5f, 90f)] [SerializeField] private float photoFov = 20f;
    [Tooltip("사방에 남길 여백(그림 높이 비율)")]
    [Range(0f, 0.2f)] [SerializeField] private float photoMargin = 0.05f;

    private bool running;
    private int width; // 찍는 동안 인스펙터 값이 바뀌어도 그대로
    private int height;
    private CharacterPhotoPose pose;
    private CharacterPhotoModel model;
    private Camera view;
    private RenderTexture image;
    private NativeArray<ushort> pixels;
    private AsyncGPUReadbackRequest request;
    private bool reading;
    private bool readFailed;
    private Task<string> saving;

    [ContextMenu("촬영: 지금 의상")]
    private void TestCurrent() => Test(false);

    [ContextMenu("촬영: 모든 의상")]
    private void TestAll() => Test(true);

    private void Test(bool all)
    {
        if (!Application.isPlaying || !CharacterManager.HasCharacter)
            Debug.LogWarning("[촬영] 플레이 중이고 캐릭터가 있을 때만 찍습니다.");
        else
            Begin(all);
    }

    private void Begin(bool all)
    {
        if (running)
        {
            SocketManager.Report("warn", "[촬영] 이미 찍는 중");
            return;
        }
        running = true;
        StartCoroutine(Run(all));
    }

    private IEnumerator Run(bool all)
    {
        yield return new WaitForEndOfFrame(); // ph4

        var outfits = new List<CharacterPreset.Outfit>();
        int failed = 0;
        string reason = Try(() => Prepare(all, outfits));
        if (reason != null)
        {
            int count = Mathf.Max(1, outfits.Count);
            Finish(count, count, reason);
            yield break;
        }

        // ph8: 만들기·찍기·지우기를 다른 프레임에 한다
        foreach (CharacterPreset.Outfit outfit in outfits)
        {
            yield return null;
            string fileName = CharacterPhotoStore.FileName(pose.Preset.Id, outfit.Id, DateTime.Now);
            string error = Try(() => model = new CharacterPhotoModel(pose, outfit, studioOrigin, PhotoLayer));
            yield return null;
            error ??= Try(Shoot);
            yield return null;
            model?.Dispose();
            model = null;
            while (reading)
                yield return null;
            ReleaseImage();
            if (error == null && readFailed)
                error = "그림을 읽지 못함";
            error ??= Try(() => StartSaving(fileName));
            if (saving != null)
            {
                while (!saving.IsCompleted)
                    yield return null;
                error = saving.Result;
                saving = null;
            }
            if (pixels.IsCreated)
                pixels.Dispose();
            if (error != null)
            {
                failed++;
                reason ??= error;
            }
        }
        Finish(outfits.Count, failed, reason);
    }

    private static string Try(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception e)
        {
            return e is CharacterPhotoException ? e.Message : e.GetType().Name;
        }
    }

    private void Prepare(bool all, List<CharacterPreset.Outfit> outfits)
    {
        if (!CharacterManager.HasCharacter)
            throw new CharacterPhotoException("캐릭터가 없음");
        width = photoWidth;
        height = photoHeight;
        CharacterPreset preset = CharacterManager.CurrentPreset;
        if (all)
        {
            foreach (CharacterPreset.Outfit outfit in preset.Outfits)
                if (preset.FindOutfit(outfit.Id) == outfit)
                    outfits.Add(outfit);
        }
        else
            outfits.Add(CharacterManager.CurrentOutfit);
        pose = BroadcastCamera.RunInFullView(() => new CharacterPhotoPose(CharacterManager.CurrentObject, preset, CharacterManager.CurrentOutfit, Camera.main));
    }

    private void Shoot()
    {
        if (!view)
        {
            view = new GameObject("CharacterPhotoCamera").AddComponent<Camera>();
            view.enabled = false;
        }
        Frame();

        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        image = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        RenderTexture active = RenderTexture.active;
        try
        {
            target.antiAliasing = Mathf.ClosestPowerOfTwo(photoSamples);
            if (!target.Create() || !image.Create())
                throw new CharacterPhotoException("그림 버퍼를 만들지 못함");
            view.targetTexture = target;
            model.SetVisible(true);
            SpaceManager.RenderWithSceneLighting(view); // ph14
            Graphics.Blit(target, image);
        }
        finally
        {
            model.SetVisible(false);
            view.targetTexture = null;
            RenderTexture.active = active;
            target.Release();
            Destroy(target);
        }

        pixels = new NativeArray<ushort>(width * height * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        readFailed = false;
        reading = true;
        try
        {
            request = AsyncGPUReadback.RequestIntoNativeArray(ref pixels, image, 0, TextureFormat.RGBAHalf, r =>
            {
                readFailed = r.hasError;
                reading = false;
            });
        }
        catch
        {
            reading = false;
            throw;
        }
    }

    // ph11: 모든 점이 여백 안에 드는 가장 가까운 거리. 캐릭터는 +z를 보고 카메라는 -z를 본다
    private void Frame()
    {
        List<Vector3> points = model.CollectPoints();
        if (points.Count == 0)
            throw new CharacterPhotoException("그릴 메시가 없음");

        float tan = Mathf.Tan(photoFov * 0.5f * Mathf.Deg2Rad);
        float tanY = tan * (1f - 2f * photoMargin);
        float tanX = tan * Mathf.Max(0.01f, (float)width / height - 2f * photoMargin); // 여백은 높이 비율이라 가로에서도 같은 픽셀
        float left = float.MinValue, right = float.MinValue, up = float.MinValue, down = float.MinValue;
        Vector3 min = points[0];
        Vector3 max = points[0];
        foreach (Vector3 p in points)
        {
            left = Mathf.Max(left, -p.x + p.z * tanX);
            right = Mathf.Max(right, p.x + p.z * tanX);
            up = Mathf.Max(up, p.y + p.z * tanY);
            down = Mathf.Max(down, -p.y + p.z * tanY);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        float distance = Mathf.Max((up + down) / (2f * tanY), (left + right) / (2f * tanX));
        var position = new Vector3((right - left) * 0.5f, (up - down) * 0.5f, distance);

        view.transform.SetPositionAndRotation(model.Origin + position, Quaternion.Euler(0f, 180f, 0f));
        view.fieldOfView = photoFov;
        view.nearClipPlane = Mathf.Max(0.01f, (distance - max.z) * 0.5f);
        view.farClipPlane = distance - min.z + 10f; // 배경 깊이가 림 임계값보다 충분히 멀게(명세 05 4d)
        view.cullingMask = 1 << PhotoLayer;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Color.clear;
        UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        data.renderShadows = false;
        data.requiresDepthOption = CameraOverrideOption.On;

        if (!pose.HasView)
            return;
        Vector3 center = (min + max) * 0.5f;
        model.MatchLineWidth(Vector3.Distance(pose.ViewPosition, center), pose.ViewPixels,
            Vector3.Distance(position, center), height / tan * 0.5f);
    }

    private void StartSaving(string fileName)
    {
        string folder = CharacterPhotoStore.ResolveFolder(out bool isDefault);
        NativeArray<ushort> source = pixels;
        int w = width;
        int h = height;
        saving = Task.Run(() => CharacterPhotoStore.Save(source, w, h, folder, isDefault, fileName));
        pixels = default; // 이제 Save가 없앤다
    }

    private void Finish(int count, int failed, string reason)
    {
        Cleanup();
        if (failed == 0)
            SocketManager.Report("info", $"[촬영] {count}장 저장");
        else
            SocketManager.Report("warn", $"[촬영] {count}장 중 {failed}장 실패: {reason}");
    }

    private void ReleaseImage()
    {
        if (!image)
            return;
        image.Release();
        Destroy(image);
        image = null;
    }

    private void Cleanup()
    {
        if (reading)
            request.WaitForCompletion();
        reading = false;
        ReleaseImage();
        if (pixels.IsCreated)
            pixels.Dispose();
        model?.Dispose();
        model = null;
        pose?.Dispose();
        pose = null;
        if (view)
            Destroy(view.gameObject);
        view = null;
        running = false;
    }

    private void OnDisable()
    {
        if (!running)
            return;
        StopAllCoroutines();
        Cleanup();
        saving?.Wait(10000); // 끄는 중에 쓰다 만 파일을 남기지 않는다
        saving = null;
    }

    // 명세 16 ph3
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("character_photo", value =>
        {
            if (!CharacterManager.Instance)
                return CharacterManager.NoManager(nameof(CharacterManager), "character_photo");
            string target = SocketManager.AsString(value);
            if (target != "current" && target != "all" || !CharacterManager.HasCharacter)
                return SocketManager.EConfigResult.Invalid;
            CharacterManager.Photo.Begin(target == "all");
            return SocketManager.EConfigResult.Handled;
        }, order: SocketManager.CharacterPhotoConfigOrder);
    }
}
