using System;
using UnityEngine;
using System.IO;

public class FileIO : SingletonMonoBehaviour<FileIO>
{
    private static readonly string filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VishaSTD", "vishamos", "config.json");
    private static SynapseConfig cfg;
    public static string GetServer => cfg?.ServerHost;
    public static int GetPort => cfg?.ServerPort ?? 4000;
    public static float GetReconnectSeconds => Mathf.Max(0.1f, cfg?.ReconnectSeconds ?? 3f);
    public static float GetRegisterTimeoutSeconds => Mathf.Max(0.1f, cfg?.RegisterTimeoutSeconds ?? 10f);

    // 명세 01 §2.6: 로그에는 펼친 경로 대신 이 표기를 쓴다
    public const string ConfigPathLabel = @"%LOCALAPPDATA%\VishaSTD\vishamos\config.json";

    // 컨트롤러 config.set(명세 01 §3.6). 값 검사는 호출하는 쪽에서 한다
    public static void SetReconnectSeconds(float value)
    {
        if (cfg != null)
            cfg.ReconnectSeconds = value;
    }

    public static void SetRegisterTimeoutSeconds(float value)
    {
        if (cfg != null)
            cfg.RegisterTimeoutSeconds = value;
    }

    public static void SaveConfig()
    {
        if (cfg == null)
            return; // 읽지 못한 설정 파일을 덮어쓰지 않는다
        File.WriteAllText(filePath, JsonUtility.ToJson(cfg, true));
    }

    // 2.4: 주소가 없으면 접속하지 않는다
    public static bool HasServer => !string.IsNullOrWhiteSpace(cfg?.ServerHost);

    // 머리 정면 보정(plan_review 3-4). 저장된 값이 없거나 0이면 identity
    public static Quaternion GetFaceFront => ValidRotation(cfg != null ? cfg.FaceFront : Quaternion.identity);

    // 몸 정면 보정(카메라가 정면에서 벗어난 각도)
    public static Quaternion GetBodyFront => ValidRotation(cfg != null ? cfg.BodyFront : Quaternion.identity);

    public static void SaveFaceFront(Quaternion front)
    {
        if (cfg == null)
            return; // 읽지 못한 설정 파일을 덮어쓰지 않는다
        cfg.FaceFront = front;
        File.WriteAllText(filePath, JsonUtility.ToJson(cfg, true));
    }

    public static void SaveBodyFront(Quaternion front)
    {
        if (cfg == null)
            return;
        cfg.BodyFront = front;
        File.WriteAllText(filePath, JsonUtility.ToJson(cfg, true));
    }

    private static Quaternion ValidRotation(Quaternion q) =>
        q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 0.25f ? Quaternion.identity : q.normalized;

    protected override void OnAwake()
    {
        if (!File.Exists(filePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            cfg = new SynapseConfig();
            File.WriteAllText(filePath, JsonUtility.ToJson(cfg, true));
            SocketManager.Report("error", $"[Config] 설정 파일이 없어 새로 만들었습니다. ServerHost를 채우고 다시 실행하세요: {ConfigPathLabel}");
            return;
        }

        try
        {
            cfg = JsonUtility.FromJson<SynapseConfig>(File.ReadAllText(filePath));
        }
        catch (Exception e)
        {
            cfg = null;
            SocketManager.Report("error", $"[Config] 설정 파일을 읽지 못했습니다({e.GetType().Name}). 고친 뒤 다시 실행하세요: {ConfigPathLabel}");
            return;
        }

        if (!HasServer)
            SocketManager.Report("error", $"[Config] ServerHost가 비어 있어 접속하지 않습니다. 채우고 다시 실행하세요: {ConfigPathLabel}");
    }
}


[Serializable]
public class SynapseConfig
{
    public string ServerHost;
    public int ServerPort = 4000;
    public float ReconnectSeconds = 3f;
    public float RegisterTimeoutSeconds = 10f;
    public Quaternion FaceFront = Quaternion.identity;
    public Quaternion BodyFront = Quaternion.identity;
}
