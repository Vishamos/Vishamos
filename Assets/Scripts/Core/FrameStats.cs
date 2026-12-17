using Newtonsoft.Json.Linq;
using UnityEngine;

// 프레임 통계. 명세 01 §3.6aa. 컨트롤러 frame_stats로만 켜고, 꺼져 있으면 컴포넌트를 꺼서 Update가 돌지 않는다
public class FrameStats : MonoBehaviour
{
    private const float StatsSeconds = 5f;

    private static FrameStats instance;

    private int startFrame;
    private float startTime;
    private int frames;
    private float slowest;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var go = new GameObject(nameof(FrameStats));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FrameStats>();
        instance.enabled = false;

        SocketManager.RegisterConfigKey("frame_stats", value =>
        {
            if (value.Type != JTokenType.Boolean)
                return SocketManager.EConfigResult.Invalid;
            if (instance)
                instance.enabled = (bool)value;
            return SocketManager.EConfigResult.Handled;
        }, () => instance && instance.enabled);
    }

    private void OnEnable()
    {
        startFrame = Time.frameCount;
        ResetWindow();
    }

    private void ResetWindow()
    {
        startTime = Time.unscaledTime;
        frames = 0;
        slowest = 0f;
    }

    private void Update()
    {
        // 켠 프레임의 unscaledDeltaTime은 켜기 전 시간이라 세지 않는다
        if (Time.frameCount == startFrame)
            return;

        frames++;
        slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
        float elapsed = Time.unscaledTime - startTime;
        if (elapsed < StatsSeconds)
            return;

        SocketManager.Report("info", $"[프레임 통계] 평균 {frames / elapsed:F1}FPS, 가장 느린 프레임 {slowest * 1000f:F0}ms");
        ResetWindow();
    }
}
