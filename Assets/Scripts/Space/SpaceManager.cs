using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 space·space_pose로 공간(배경)을 켜고 끄고, 캐릭터 위치를 공간 기준점에 맞춘다. 명세 09 s2∼s9·s11·s15·s16, 01 §3.6r·3.6u.
// 배치: 씬에 하나. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class SpaceManager : MonoBehaviour
{
    [Serializable]
    private class SpaceEntry
    {
        public string id;
        [Tooltip("공간 루트 오브젝트. 비우면 투명 공간(아무것도 켜지 않음)")]
        public GameObject root;
    }

    private struct Pose
    {
        public float x, y, z, yaw;

        public JObject ToJson() => new JObject { ["x"] = x, ["y"] = y, ["z"] = z, ["yaw"] = yaw };
    }

    [Tooltip("컨트롤러가 고를 수 있는 공간. id가 비거나 겹치는 항목은 목록에서 빠진다")]
    [SerializeField] private SpaceEntry[] spaces = new SpaceEntry[0];
    [Tooltip("처음 켤 공간 id. 저장된 마지막 공간이 있으면 그것이 먼저. 비면 목록 첫 항목")]
    [SerializeField] private string startSpace;
    [Tooltip("공간 루트에 SpaceRoot·characterPoint가 없을 때 쓰는 캐릭터 기준점(SpaceManager/CharacterPoint)")]
    [SerializeField] private Transform defaultCharacterPoint;

    private static SpaceManager instance;

    private bool initialized;
    private int current = -1;
    private Pose currentPose;

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Start()
    {
        Init();
    }

    // 목록의 공간을 모두 끄고 시작 공간만 켠다(s5). 캐릭터 생성이 먼저 와도 쓸 수 있게 처음 부를 때 한 번만 한다
    private void Init()
    {
        if (initialized)
            return;
        initialized = true;

        var skipped = new List<string>();
        var assets = new List<string>();
        for (int i = 0; i < spaces.Length; i++)
        {
            GameObject root = spaces[i] != null ? spaces[i].root : null;
            if (root && !root.scene.IsValid())
            {
                assets.Add(spaces[i].id);
                continue;
            }
            if (!IsValid(i))
                skipped.Add(spaces[i] != null ? spaces[i].id : null);
            if (root)
                root.SetActive(false);
        }
        if (assets.Count > 0)
            Debug.LogWarning($"[공간] 루트가 씬 오브젝트가 아닌 항목을 목록에서 뺍니다: {string.Join(", ", assets)}. 씬의 SpaceManager 아래 오브젝트를 넣으세요.");
        if (skipped.Count > 0)
            Debug.LogWarning($"[공간] id가 비었거나 겹친 항목을 목록에서 뺍니다: {string.Join(", ", skipped.ConvertAll(s => string.IsNullOrEmpty(s) ? "(빈 id)" : s))}. 인스펙터 spaces의 id를 고치세요.");

        int index = -1;
        string saved = FileIOManager.LastSpace;
        if (!string.IsNullOrEmpty(saved))
        {
            index = IndexOf(saved);
            if (index < 0)
                Debug.LogWarning($"[공간] 저장된 공간 {saved}가 목록에 없음");
        }
        if (index < 0 && !string.IsNullOrEmpty(startSpace))
        {
            index = IndexOf(startSpace);
            if (index < 0)
                Debug.LogWarning("[공간] startSpace가 목록에 없어 첫 항목을 씁니다.");
        }
        if (index < 0)
            index = FirstValid();
        if (index < 0)
        {
            Debug.LogWarning("[공간] 사용할 수 있는 공간이 목록에 없습니다. 인스펙터 spaces에 id를 넣으세요.");
            return;
        }
        Activate(index);
    }

    private bool IsValid(int i)
    {
        SpaceEntry e = spaces[i];
        if (e == null || string.IsNullOrEmpty(e.id) || (e.root && !e.root.scene.IsValid()))
            return false;
        for (int k = 0; k < i; k++)
            if (spaces[k] != null && spaces[k].id == e.id)
                return false;
        return true;
    }

    private int IndexOf(string id)
    {
        for (int i = 0; i < spaces.Length; i++)
            if (IsValid(i) && spaces[i].id == id)
                return i;
        return -1;
    }

    private int FirstValid()
    {
        for (int i = 0; i < spaces.Length; i++)
            if (IsValid(i))
                return i;
        return -1;
    }

    private void Activate(int index)
    {
        if (current >= 0 && spaces[current].root)
            spaces[current].root.SetActive(false);
        current = index;
        if (spaces[current].root)
            spaces[current].root.SetActive(true);
        currentPose = LoadPose(spaces[current].id);
    }

    // 저장값이 없으면 0, 형식이 틀리면 그 공간 값만 버리고 warn(s15)
    private Pose LoadPose(string id)
    {
        JToken saved = FileIOManager.GetSpacePose(id);
        if (saved == null)
            return default;
        if (TryParsePose(saved, out Pose pose))
            return pose;
        Debug.LogWarning($"[공간] {id} 저장된 위치를 읽지 못함");
        return default;
    }

    private static bool TryParsePose(JToken value, out Pose pose)
    {
        pose = default;
        if (value is not JObject o)
            return false;
        if (!TryNumber(o["x"], out pose.x) || !TryNumber(o["y"], out pose.y)
            || !TryNumber(o["z"], out pose.z) || !TryNumber(o["yaw"], out pose.yaw))
            return false;
        pose.yaw = Mathf.DeltaAngle(0f, pose.yaw);
        return true;
    }

    private static bool TryNumber(JToken t, out float v)
    {
        v = 0f;
        if (t == null || t.Type != JTokenType.Integer && t.Type != JTokenType.Float)
            return false;
        v = (float)t;
        return !float.IsNaN(v) && !float.IsInfinity(v);
    }

    // 지금 공간의 캐릭터 기준점. 없으면 null(호출하는 쪽이 옛 spawnPoint를 쓴다)
    private Transform CurrentPoint()
    {
        if (current >= 0 && spaces[current].root)
        {
            SpaceRoot sr = spaces[current].root.GetComponent<SpaceRoot>();
            if (sr && sr.CharacterPoint)
                return sr.CharacterPoint;
        }
        return defaultCharacterPoint;
    }

    // 명세 09 s7: 기준점 위치 + 조정 위치(기준점 로컬), 회전 = 기준점 회전 × Y축 조정 각도
    public static bool TryGetCharacterPose(out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = Quaternion.identity;
        if (!instance)
            return false;
        instance.Init();
        Transform point = instance.CurrentPoint();
        if (!point)
            return false;
        Pose p = instance.currentPose;
        position = point.position + point.rotation * new Vector3(p.x, p.y, p.z);
        rotation = point.rotation * Quaternion.Euler(0f, p.yaw, 0f);
        return true;
    }

    private bool TrySwitch(string id, out bool changed)
    {
        changed = false;
        Init();
        int index = IndexOf(id);
        if (index < 0)
            return false;
        if (index == current)
            return true;
        Activate(index);
        FileIOManager.SetLastSpace(id);
        CharacterSwitcher.PlaceCurrent();
        changed = true;
        return true;
    }

    private bool TrySetPose(JToken value)
    {
        Init();
        if (current < 0 || !TryParsePose(value, out Pose pose))
            return false;
        currentPose = pose;
        FileIOManager.SetSpacePose(spaces[current].id, pose.ToJson());
        CharacterSwitcher.PlaceCurrent();
        return true;
    }

    private JObject BuildSpaceList()
    {
        var list = new JArray();
        for (int i = 0; i < spaces.Length; i++)
            if (IsValid(i))
                list.Add(new JObject { ["id"] = spaces[i].id });
        return new JObject { ["spaces"] = list };
    }

    // 명세 01 §3.6u: 41의 spaces.get에만 같은 type으로 답한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterMessageHandlers()
    {
        SocketManager.RegisterMessageHandler("spaces.get", 41, _ =>
        {
            if (instance)
            {
                instance.Init();
                SocketManager.SendToController("spaces.get", instance.BuildSpaceList());
            }
            return true;
        });
    }

    // 명세 09 s9: character → game → 목록 → space → space_pose 순서(SocketManager 처리 순서 번호)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("space", value =>
        {
            if (!instance)
                return CharacterSwitcher.NoManager(nameof(SpaceManager), "space");
            string id = SocketManager.AsString(value);
            if (id == null || !instance.TrySwitch(id, out bool changed))
                return SocketManager.EConfigResult.Invalid;
            return changed ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Handled;
        }, () =>
        {
            if (!instance)
                return null;
            instance.Init();
            return instance.current >= 0 ? (JToken)instance.spaces[instance.current].id : null;
        }, order: SocketManager.SpaceConfigOrder);
        SocketManager.RegisterConfigKey("space_pose", value =>
        {
            if (!instance)
                return CharacterSwitcher.NoManager(nameof(SpaceManager), "space_pose");
            if (!instance.TrySetPose(value))
                return SocketManager.EConfigResult.Invalid;
            return SocketManager.EConfigResult.Applied;
        }, () =>
        {
            if (!instance)
                return null;
            instance.Init();
            return instance.current >= 0 ? instance.currentPose.ToJson() : null;
        }, order: SocketManager.SpacePoseConfigOrder);
    }
}
