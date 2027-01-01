using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using System.IO;

public class FileIOManager : SingletonMonoBehaviour<FileIOManager>
{
    private static readonly string filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VishaSTD", "vishamos", "config.json");
    private static SynapseConfig cfg;
    private static JObject extra = new JObject(); // SynapseConfig에 없는 캐릭터 저장 키(명세 08 c15). JsonUtility가 딕셔너리를 못 다뤄 따로 둔다
    private static readonly string[] ExtraKeys = { "LastCharacter", "LastMotion", "LastGame", "RootLocked", "Characters", "CharacterGames", "Outfits", "LastSpace", "Spaces", "SpaceImageFolder", "PhotoFolder", "Gesture", "FrontObjects", "Transition", "CameraAdjust" };
    public static string GetServer => cfg?.ServerHost;
    public static int GetPort => cfg?.ServerPort ?? 4000;
    public static float GetReconnectSeconds => Mathf.Max(0.1f, cfg?.ReconnectSeconds ?? 3f);
    public static float GetRegisterTimeoutSeconds => Mathf.Max(0.1f, cfg?.RegisterTimeoutSeconds ?? 10f);

    // 명세 01 §2.6: 로그에는 펼친 경로 대신 이 표기를 쓴다
    public const string ConfigPathLabel = @"%LOCALAPPDATA%\VishaSTD\vishamos\config.json";
    private const string ConfigDirLabel = @"%LOCALAPPDATA%\VishaSTD\vishamos";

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
        WriteFile();
    }

    // 2.4: 주소가 없으면 접속하지 않는다
    public static bool HasServer => !string.IsNullOrWhiteSpace(cfg?.ServerHost);

    // 머리 정면 보정(명세 02 m10). 저장된 값이 없거나 0이면 identity
    public static Quaternion GetFaceFront => ValidRotation(cfg != null ? cfg.FaceFront : Quaternion.identity);

    // 몸 정면 보정(카메라가 정면에서 벗어난 각도)
    public static Quaternion GetBodyFront => ValidRotation(cfg != null ? cfg.BodyFront : Quaternion.identity);

    // 목 옆으로 밀기 기준 위치(명세 02 m15c)
    public static bool TryGetNeckShiftOrigin(out Vector3 head, out Vector3 root)
    {
        head = cfg?.FaceOrigin ?? Vector3.zero;
        root = cfg?.FaceOriginRoot ?? Vector3.zero;
        return cfg != null && cfg.HasFaceOrigin;
    }

    public static void SaveFaceFront(Quaternion front, bool hasOrigin, Vector3 head, Vector3 root)
    {
        if (cfg == null)
            return; // 읽지 못한 설정 파일을 덮어쓰지 않는다
        cfg.FaceFront = front;
        cfg.HasFaceOrigin = hasOrigin;
        cfg.FaceOrigin = head;
        cfg.FaceOriginRoot = root;
        WriteFile();
    }

    public static void SaveBodyFront(Quaternion front)
    {
        if (cfg == null)
            return;
        cfg.BodyFront = front;
        WriteFile();
    }

    // 캐릭터 설정 저장(명세 08 c13·c15). 값만 바꾸고 파일은 SaveConfig가 쓴다
    public static string LastCharacter =>
        extra["LastCharacter"] is JValue { Type: JTokenType.String } v ? (string)v : null;

    public static bool? SavedRootLocked =>
        extra["RootLocked"] is JValue { Type: JTokenType.Boolean } v ? (bool)v : null;

    public static void SetLastCharacter(string id) => extra["LastCharacter"] = id;

    public static string LastMotion =>
        extra["LastMotion"] is JValue { Type: JTokenType.String } v ? (string)v : null;

    public static void SetLastMotion(string motion) => extra["LastMotion"] = motion;

    public static void SetRootLocked(bool locked) => extra["RootLocked"] = locked;

    // 제스처 전체 스위치(명세 13 g12). 없으면 null
    public static bool? SavedGesture =>
        extra["Gesture"] is JValue { Type: JTokenType.Boolean } v ? (bool)v : null;

    public static void SetGesture(bool on) => extra["Gesture"] = on;

    public static string LastGame =>
        extra["LastGame"] is JValue { Type: JTokenType.String } v ? (string)v : null;

    public static void SetLastGame(string game)
    {
        if (game == null)
            extra.Remove("LastGame");
        else
            extra["LastGame"] = game;
    }

    // game이 null이면 Characters(게임 지정 없음), 아니면 CharacterGames[프리셋][게임](명세 08 c15·c17)
    public static JToken GetPresetKey(string presetId, string game, string key)
    {
        if (game == null)
            return extra["Characters"] is JObject all && all[presetId] is JObject preset ? preset[key] : null;
        return extra["CharacterGames"] is JObject games && games[presetId] is JObject byGame
            && byGame[game] is JObject entry ? entry[key] : null;
    }

    public static void SetPresetKey(string presetId, string game, string key, JToken value)
    {
        JObject entry = EnsureObject(EnsureObject(extra, game == null ? "Characters" : "CharacterGames"), presetId);
        if (game != null)
            entry = EnsureObject(entry, game);
        if (value == null)
            return;
        entry[key] = value.DeepClone();
    }

    public static string GetOutfit(string presetId) =>
        extra["Outfits"] is JObject all && all[presetId] is JValue { Type: JTokenType.String } v ? (string)v : null;

    public static void SetOutfit(string presetId, string outfitId) => EnsureObject(extra, "Outfits")[presetId] = outfitId;

    // 공간 설정 저장(명세 09 s15). 값만 바꾸고 파일은 SaveConfig가 쓴다
    public static string LastSpace =>
        extra["LastSpace"] is JValue { Type: JTokenType.String } v ? (string)v : null;

    public static void SetLastSpace(string id) => extra["LastSpace"] = id;

    public static JToken GetSpacePose(string spaceId) =>
        extra["Spaces"] is JObject all && all[spaceId] is JObject entry ? entry["pose"] : null;

    public static void SetSpacePose(string spaceId, JObject pose) =>
        EnsureObject(EnsureObject(extra, "Spaces"), spaceId)["pose"] = pose;

    public static JToken GetSpaceFaces(string spaceId) =>
        extra["Spaces"] is JObject all && all[spaceId] is JObject entry ? entry["faces"] : null;

    public static void SetSpaceFaces(string spaceId, JObject faces) =>
        EnsureObject(EnsureObject(extra, "Spaces"), spaceId)["faces"] = faces;

    public static JToken GetSpaceObjects(string spaceId) =>
        extra["Spaces"] is JObject all && all[spaceId] is JObject entry ? entry["objects"] : null;

    public static void SetSpaceObjects(string spaceId, JObject objects) =>
        EnsureObject(EnsureObject(extra, "Spaces"), spaceId)["objects"] = objects;

    // 명세 14 v6
    public static JToken FrontObjects
    {
        get => extra["FrontObjects"];
        set => extra["FrontObjects"] = value;
    }

    // 명세 15 x23b
    public static JToken Transition
    {
        get => extra["Transition"];
        set => extra["Transition"] = value;
    }

    // 명세 17 k19
    public static JToken GetCameraAdjust(string framing) =>
        extra["CameraAdjust"] is JObject all ? all[framing] : null;

    public static void SetCameraAdjust(string framing, JObject adjust) => EnsureObject(extra, "CameraAdjust")[framing] = adjust;

    // 명세 09 f8a: 비면 null(기본 폴더). PC별 경로라 로그·컨트롤러에 내보내지 않는다
    public static string SpaceImageFolder =>
        extra["SpaceImageFolder"] is JValue { Type: JTokenType.String } v && !string.IsNullOrWhiteSpace((string)v) ? ((string)v).Trim() : null;

    // 명세 16 ph17: 비면 null(기본 폴더). PC별 경로라 로그·컨트롤러에 내보내지 않는다
    public static string PhotoFolder =>
        extra["PhotoFolder"] is JValue { Type: JTokenType.String } v && !string.IsNullOrWhiteSpace((string)v) ? ((string)v).Trim() : null;

    private static JObject EnsureObject(JObject parent, string name)
    {
        if (parent[name] is not JObject child)
            parent[name] = child = new JObject();
        return child;
    }

    // JsonUtility가 모르는 키(ExtraKeys)를 잃지 않도록 합쳐서 쓴다
    private static bool WriteFile()
    {
        JObject obj = JObject.Parse(JsonUtility.ToJson(cfg));
        foreach (string key in ExtraKeys)
            if (extra[key] != null)
                obj[key] = extra[key];
        // 쓰는 중에 죽어도 원본이 깨지지 않도록 임시 파일에 쓴 뒤 바꾼다
        string tempPath = filePath + ".tmp";
        try
        {
            File.WriteAllText(tempPath, obj.ToString(Formatting.Indented));
            if (File.Exists(filePath))
                File.Replace(tempPath, filePath, null);
            else
                File.Move(tempPath, filePath);
            return true;
        }
        catch (Exception e)
        {
            // 백신·다른 프로그램이 파일을 잡고 있을 때. 예외 문장의 펼친 경로는 표기로 바꾼다(명세 01 §2.6, 3.6m)
            string message = e.Message.Replace(Path.GetDirectoryName(filePath), ConfigDirLabel);
            SocketManager.Report("error",
                $"[Config] 설정을 저장하지 못함({e.GetType().Name}): {message} 다른 프로그램이 파일을 쓰고 있는지 확인하세요.",
                $"[Config] 설정을 저장하지 못함({e.GetType().Name})");
            return false;
        }
    }

    private static Quaternion ValidRotation(Quaternion q) =>
        q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 0.25f ? Quaternion.identity : q.normalized;

    protected override void OnAwake()
    {
        if (!File.Exists(filePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            cfg = new SynapseConfig();
            if (!WriteFile())
                return;
            SocketManager.Report("error", $"[Config] 설정 파일이 없어 새로 만들었습니다. ServerHost를 채우고 다시 실행하세요: {ConfigPathLabel}");
            return;
        }

        try
        {
            string text = File.ReadAllText(filePath);
            cfg = JsonUtility.FromJson<SynapseConfig>(text);
            extra = JObject.Parse(text);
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
    public bool HasFaceOrigin;
    public Vector3 FaceOrigin;
    public Vector3 FaceOriginRoot;
}
