using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 게임 입력(GameInputReceiveManager)을 Animator 파라미터 Direction·Speed로 넣고, 에임은 뼈를 직접 돌린다. 명세 06 a9∼a13·a30.
// tracking에서는 구성 키(set_keys)로 무기만 바꾸고 Animator를 건드리지 않는다(06 a6). HumanoidCharacter와 독립.
// 배치: Animator가 있는 캐릭터 루트에 붙인다. 키 코드·속도 값은 로그·화면에 내보내지 않는다(명세 07 4.5l).
// HumanoidCharacter(0)의 머리 Face보다 먼저 에임을 걸기 위해 앞선 순서로 둔다(명세 06 a30)
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(Animator))]
public class GameInputMotion : MonoBehaviour
{
    private const float DirectionEpsilon = 0.001f; // 이동 벡터 크기가 이보다 작으면 Direction 유지(명세 06 a9)

    private static readonly int DirectionHash = Animator.StringToHash("Direction");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    [Header("이동 (a9)")]
    [SerializeField] [Min(0f)] private float moveSmoothTime = 0.15f; // 목표까지 따라가는 시간 상수(초). 0이면 즉시
    [SerializeField] private int[] runKeys = { 16 }; // 달리기 키 rawcode(a27). 16 = 좌우 Shift(07 4.5o). 비우면 달리지 않음
    [SerializeField] [Min(1f)] private float runSpeed = 2f; // 달릴 때 Speed. 블렌드 트리의 달리기 점과 같게(a27)

    [Header("에임 (a10·a11)")]
    [SerializeField] [Min(0f)] private float aimSensitivity = 0.002f; // 마우스 1px당 변화량
    [SerializeField] private bool aimInvertX = false;
    [SerializeField] private bool aimInvertY = false;
    [SerializeField] [Min(0f)] private float aimReturnTime = 1f; // 0 쪽으로 줄어드는 시간 상수(초). 0이면 복귀하지 않음

    [Header("에임 적용 (a30·a31)")]
    [SerializeField] [Min(0f)] private float aimMaxYaw = 60f;   // x가 1일 때 좌우 각도(°)
    [SerializeField] [Min(0f)] private float aimMaxPitch = 30f; // y가 1일 때 상하 각도(°)
    [SerializeField] private AimBone[] aimBones =
    {
        new AimBone { bone = HumanBodyBones.Spine, ratio = 0.2f },
        new AimBone { bone = HumanBodyBones.Chest, ratio = 0.2f },
        new AimBone { bone = HumanBodyBones.UpperChest, ratio = 0.2f },
        new AimBone { bone = HumanBodyBones.Neck, ratio = 0.4f },
    };

    [Header("동작 (a32∼a34)")]
    [SerializeField] [Min(0f)] private float actionFade = 0.15f; // 전환·레이어 가중치 변화 시간(초)

    [Header("모드 자세 (a48-2·a48-3)")]
    [SerializeField] private string poseLayer = "UpperPose";

    // 아래 값은 저장값을 매니저가 켜기 전에 넣는다(명세 08 c11). 인스펙터 항목이 아니다
    private MoveKeyMap moveKeys;
    private ActionEntry[] actions = new ActionEntry[0];
    private ECharacterMode mode;
    private CharacterPreset preset; // 구성 번호 = 무기 번호(명세 10 w5). Controller·사용 가능 여부를 여기서 찾는다
    private SetKeyEntry[] setKeys = new SetKeyEntry[0];
    private StateEntry[] states = new StateEntry[0]; // 명세 06 a51

    public enum EActionInput { key, mouse, detect }
    public enum EActionType { once, hold }

    // 명세 06 a42. valueIsNull·fromIsNull = 감지 없음(null)
    public struct DetectInput
    {
        public string group;
        public string value;
        public bool valueIsNull;
        public bool useFrom;
        public string from;
        public bool fromIsNull;

        public string Value => valueIsNull ? null : value;
        public string From => fromIsNull ? null : from;
    }

    public struct MoveKeyMap
    {
        public int[] forward;
        public int[] back;
        public int[] left;
        public int[] right;
    }

    public struct ActionEntry
    {
        public EActionInput input;
        public int code;
        public DetectInput detect;
        public string layer;
        public string state;
        public EActionType type;
        public bool hasWeapon; // weapon 조건이 있음(명세 06 a48-4)
        public string weapon;  // null = 맨손
    }

    public struct SetKeyEntry
    {
        public EActionInput input;
        public int code;
        public DetectInput detect;
        public int set;

        // 컨트롤러가 "weapon" 형식(무기 id 또는 null = 맨손)으로 보낸 항목. 받은 형식 그대로 답하려고 둔다(명세 10 w11c).
        public bool byName;
        public string weapon;
        public bool hasSubKey; // sub_weapon 키가 있었음
        public string subWeapon; // null = 보조무기 없음
        public bool hasPose; // pose 키가 있었음(명세 06 a48-5). 없으면 주무기의 기본 자세
        public string pose;  // null = 자세 없음
    }

    // 명세 01 §3.6ad
    public class StateEntry
    {
        public string id;
        public (EActionInput input, int code)[] enter;
        public bool hasWeapon; // 없으면 든 무기 유지(06 a51-5)
        public string weapon;  // null = 맨손
        public bool hasSubKey;
        public string subWeapon; // null = 보조무기 없음
        public bool hasPose;
        public string pose; // null = 자세 없음
        public bool lookLock;
        public bool moveLock;
        public ActionEntry[] actions = new ActionEntry[0];
        public WeaponFunctionInput.Entry[] funcs = new WeaponFunctionInput.Entry[0];

        // 06 a51-7: 이 상태의 항목이 쓰는 입력이면 공통 목록의 항목을 쓰지 않는다
        public bool Uses(EActionInput input, int code, DetectInput detect)
        {
            foreach (ActionEntry e in actions)
                if (SameInput(e.input, e.code, e.detect, input, code, detect)) return true;
            foreach (WeaponFunctionInput.Entry e in funcs)
                if (e.input == WeaponFunctionInput.EInput.key && input == EActionInput.key && e.code == code
                    || e.input == WeaponFunctionInput.EInput.mouse && input == EActionInput.mouse && e.code == code) return true;
            return false;
        }

        public bool Uses(WeaponFunctionInput.Entry func)
        {
            if (func.input != WeaponFunctionInput.EInput.gesture)
                return Uses(func.input == WeaponFunctionInput.EInput.key ? EActionInput.key : EActionInput.mouse, func.code, default);
            foreach (WeaponFunctionInput.Entry e in funcs)
                if (e.input == func.input && e.shape == func.shape) return true;
            return false;
        }

        public bool SameEquip(StateEntry other)
        {
            return hasWeapon == other.hasWeapon && weapon == other.weapon && subWeapon == other.subWeapon
                && hasPose == other.hasPose && pose == other.pose;
        }
    }

    [System.Serializable]
    private struct AimBone
    {
        public HumanBodyBones bone;
        [Range(0f, 1f)] public float ratio;
    }

    private Animator animator;
    private Transform[] aimTransforms;
    private bool hasDirection;
    private bool hasSpeed;
    private Vector2 moveVector;
    private float direction;
    private float aimX;
    private float aimY;

    private ActionEntry[] actionList; // 지금 쓰는 동작 = 공통(actions) + 지금 상태(명세 06 a51-7)
    private int[] actionLayer; // 항목별 레이어 번호. -1이면 이름이 없어 쓰지 않는 항목
    private int[] actionHash;
    private int[] activeEntry; // 레이어별 진행 중인 항목. -1이면 없음
    private int[] returnHash;  // 레이어별 되돌아갈 상태
    private int[] startFrame;  // 레이어별 동작 시작 프레임(전환이 시작되기 전 프레임은 끝남 판정에서 제외)
    private float[] weightTarget;
    private bool[] weightDriven;
    private int poseIndex = -1; // 자세 레이어 번호. -1이면 없거나 0번이라 쓰지 않음
    private int poseHash;       // 지금 유지하는 자세 상태. 0이면 자세 없음
    private readonly HashSet<string> poseWarned = new HashSet<string>();

    private SetKeyEntry[] setKeyList;
    private bool setKeysReady; // Start 전에 받은 목록은 Start에서 한 번만 확인한다
    private bool[] setKeyValid;
    private int[] setKeyNumber; // 항목별 주무기 번호. 이름 형식은 지금 weapons에서 찾은 번호, 없으면 -1
    private int[] setKeySub; // 항목별 보조무기 번호. 0 = 없음
    private RuntimeAnimatorController defaultController; // 구성 0. 캐릭터를 만들 때 Animator에 들어간 Controller(a35)
    private readonly HashSet<int> nameWarnedSets = new HashSet<int>(); // 없는 동작 이름 로그를 이미 남긴 구성(a28)
    private int pendingSet = -1; // 이번 프레임에 눌린 구성 키의 주무기 번호
    private int pendingSub;
    private bool pendingHasPose;
    private string pendingPose;
    private bool[] setKeyBlocked; // 지금 상태가 같은 입력을 써서 쓰지 않는 구성 키(a51-7)

    private int stateIndex = -1; // 지금 상태. -1 = 상태 없음
    private bool stateEntered; // 시작 상태에 들어간 뒤 진입 입력으로 상태를 바꾼 적이 있음(a51-4)
    private WeaponFunctionInput funcInput;

    private MoveKeyMap? moveKeyList; // 받은 move_keys. null이면 인스펙터 값
    private readonly List<DetectState.Change> detectBuffer = new List<DetectState.Change>();

    public void Configure(CharacterPreset preset, ECharacterMode mode, ActionEntry[] actions, SetKeyEntry[] setKeys, MoveKeyMap moveKeys, StateEntry[] states)
    {
        this.preset = preset;
        this.mode = mode;
        this.actions = actions;
        this.setKeys = setKeys;
        this.moveKeys = moveKeys;
        this.states = states;
        stateIndex = states.Length > 0 ? 0 : -1;
        funcInput = GetComponent<WeaponFunctionInput>();
        ApplyStateFuncs();
    }

    public ActionEntry[] Actions => actions;
    private StateEntry CurrentState => stateIndex >= 0 ? states[stateIndex] : null;
    public string StateId => CurrentState?.id;
    public bool StateEntered => stateEntered;
    public SetKeyEntry[] SetKeyEntries => setKeyList ?? setKeys;
    public MoveKeyMap MoveKeyEntries => moveKeyList ?? moveKeys;

    private int enabledFrame;

    private static GameInputMotion current; // 명세 01 §3.6p
    private static GameInputMotion CurrentGame => current && current.mode == ECharacterMode.game ? current : null;

    private void OnEnable()
    {
        current = this;
        enabledFrame = Time.frameCount;
        DetectState.Clear(); // 명세 06 a42-2, 08 c5
        if (GameInputReceiveManager.Instance)
            GameInputReceiveManager.Instance.RestartPresses();
    }

    private void OnDisable()
    {
        if (current == this)
            current = null;
    }

    // 명세 01 §3.6p·3.6r. 받은 목록은 프리셋별로 저장한다(08 c13)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("action_keys", value =>
        {
            if (!TryParseActions(value, out ActionEntry[] list))
                return SocketManager.EConfigResult.Invalid;
            if (!HasCurrent("action_keys", CurrentGame))
                return SocketManager.EConfigResult.Handled;
            current.SetActions(list);
            CharacterManager.SavePresetKey("action_keys", value);
            return SocketManager.EConfigResult.Applied;
        }, () => CurrentGame ? ActionsToJson(current.Actions) : null);
        SocketManager.RegisterConfigKey("set_keys", value =>
        {
            if (!TryParseSetKeys(value, out SetKeyEntry[] list))
                return SocketManager.EConfigResult.Invalid;
            if (!HasCurrent("set_keys", current))
                return SocketManager.EConfigResult.Handled;
            current.SetSetKeys(list);
            CharacterManager.SavePresetKey("set_keys", value);
            return SocketManager.EConfigResult.Applied;
        }, () => current ? SetKeysToJson(current.SetKeyEntries) : null);
        SocketManager.RegisterConfigKey("move_keys", value =>
        {
            if (!TryParseMoveKeys(value, out MoveKeyMap map))
                return SocketManager.EConfigResult.Invalid;
            if (!HasCurrent("move_keys", CurrentGame))
                return SocketManager.EConfigResult.Handled;
            current.moveKeyList = map;
            CharacterManager.SavePresetKey("move_keys", value);
            return SocketManager.EConfigResult.Applied;
        }, () => CurrentGame ? MoveKeysToJson(current.MoveKeyEntries) : null);
        SocketManager.RegisterConfigKey("states", value =>
        {
            if (!TryParseStates(value, out StateEntry[] list))
                return SocketManager.EConfigResult.Invalid;
            if (!HasCurrent("states", CurrentGame))
                return SocketManager.EConfigResult.Handled;
            current.SetStates(list, false);
            CharacterManager.SavePresetKey("states", value);
            return SocketManager.EConfigResult.Applied;
        }, () => CurrentGame ? StatesToJson(current.states) : null, order: SocketManager.StatesConfigOrder);
    }

    private const int MaxStates = 32;
    private const int MaxStateIdLength = 64;
    private const int MaxStateEnters = 8;
    private const int MaxStateKeys = 64;

    // 명세 01 §3.6ad: 하나라도 틀리면 목록 전체를 적용하지 않는다
    public static bool TryParseStates(JToken value, out StateEntry[] result)
    {
        result = null;
        if (value is not JArray array || array.Count > MaxStates)
            return false;

        var ids = new HashSet<string>();
        var list = new StateEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            var s = new StateEntry { id = SocketManager.AsString(item["id"]) };
            if (string.IsNullOrEmpty(s.id) || s.id.Length > MaxStateIdLength || !ids.Add(s.id))
                return false;

            if (item["enter"] is not JArray enter || enter.Count < 1 || enter.Count > MaxStateEnters)
                return false;
            s.enter = new (EActionInput, int)[enter.Count];
            for (int n = 0; n < s.enter.Length; n++)
            {
                if (enter[n] is not JObject enterItem || !TryParseInput(enterItem, out EActionInput kind, out int code, out _)
                    || kind == EActionInput.detect)
                    return false;
                s.enter[n] = (kind, code);
            }

            s.hasWeapon = item.TryGetValue("weapon", out JToken weapon);
            s.hasSubKey = item.TryGetValue("sub_weapon", out JToken sub);
            s.hasPose = item.TryGetValue("pose", out JToken pose);
            if (s.hasWeapon && !TryParseNullableString(weapon, out s.weapon)
                || s.hasSubKey && (!s.hasWeapon || !TryParseNullableString(sub, out s.subWeapon))
                || s.hasPose && !TryParseNullableString(pose, out s.pose))
                return false;
            if (!TryParseOptionalBool(item["look_lock"], out s.lookLock) || !TryParseOptionalBool(item["move_lock"], out s.moveLock))
                return false;
            if (item.TryGetValue("action_keys", out JToken actionKeys)
                && (!TryParseActions(actionKeys, out s.actions) || s.actions.Length > MaxStateKeys))
                return false;
            if (item.TryGetValue("weapon_func_keys", out JToken funcKeys)
                && (!WeaponFunctionInput.TryParse(funcKeys, out s.funcs) || s.funcs.Length > MaxStateKeys))
                return false;
            list[i] = s;
        }
        result = list;
        return true;
    }

    private static bool TryParseOptionalBool(JToken token, out bool value)
    {
        value = false;
        if (token == null)
            return true;
        if (token.Type != JTokenType.Boolean)
            return false;
        value = (bool)token;
        return true;
    }

    private static JArray StatesToJson(StateEntry[] entries)
    {
        var array = new JArray();
        foreach (StateEntry s in entries)
        {
            var enter = new JArray();
            foreach ((EActionInput input, int code) in s.enter)
            {
                var item = new JObject();
                WriteInput(item, input, code, default);
                enter.Add(item);
            }
            var obj = new JObject { ["id"] = s.id, ["enter"] = enter };
            if (s.hasWeapon)
                obj["weapon"] = s.weapon != null ? (JToken)s.weapon : JValue.CreateNull();
            if (s.hasSubKey)
                obj["sub_weapon"] = s.subWeapon != null ? (JToken)s.subWeapon : JValue.CreateNull();
            if (s.hasPose)
                obj["pose"] = s.pose != null ? (JToken)s.pose : JValue.CreateNull();
            obj["look_lock"] = s.lookLock;
            obj["move_lock"] = s.moveLock;
            obj["action_keys"] = ActionsToJson(s.actions);
            obj["weapon_func_keys"] = WeaponFunctionInput.ToJson(s.funcs);
            array.Add(obj);
        }
        return array;
    }

    // 3.6p: 네 방향 모두 있어야 하고 rawcode 0∼255. 빈 배열은 허용
    public static bool TryParseMoveKeys(JToken value, out MoveKeyMap map)
    {
        map = default;
        if (value is not JObject obj)
            return false;
        if (!TryParseKeyArray(obj["forward"], out map.forward) || !TryParseKeyArray(obj["back"], out map.back)
            || !TryParseKeyArray(obj["left"], out map.left) || !TryParseKeyArray(obj["right"], out map.right))
            return false;
        return true;
    }

    private static bool TryParseKeyArray(JToken token, out int[] keys)
    {
        keys = null;
        if (token is not JArray array)
            return false;
        var list = new int[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (!SocketManager.TryGetLong(array[i], out long raw) || raw < 0 || raw > 255)
                return false;
            list[i] = (int)raw;
        }
        keys = list;
        return true;
    }

    private static JObject MoveKeysToJson(MoveKeyMap map)
    {
        return new JObject
        {
            ["forward"] = new JArray(map.forward ?? new int[0]),
            ["back"] = new JArray(map.back ?? new int[0]),
            ["left"] = new JArray(map.left ?? new int[0]),
            ["right"] = new JArray(map.right ?? new int[0]),
        };
    }

    // 캐릭터가 아예 없으면 규약 문장, 그 키를 쓸 GameInputMotion이 없으면 게임 캐릭터 문장
    private static bool HasCurrent(string key, GameInputMotion target)
    {
        if (!HumanoidCharacter.HasCurrent(key))
            return false;
        if (target)
            return true;
        SocketManager.Report("warn", $"[설정] 게임 캐릭터가 없어 {key}를 처리하지 못함");
        return false;
    }

    // 3.6p: 항목 하나라도 틀리면 목록 전체를 적용하지 않는다
    public static bool TryParseActions(JToken value, out ActionEntry[] actions)
    {
        actions = null;
        if (value is not JArray array)
            return false;

        var list = new ActionEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!TryParseInput(item, out EActionInput inputKind, out int c, out DetectInput detect))
                return false;
            string type = SocketManager.AsString(item["type"]);
            string layer = SocketManager.AsString(item["layer"]);
            string state = SocketManager.AsString(item["state"]);
            if (layer == null || state == null)
                return false;

            ActionEntry e = default;
            e.input = inputKind;
            e.detect = detect;
            if (type == "once") e.type = EActionType.once;
            else if (type == "hold") e.type = EActionType.hold;
            else return false;
            e.code = c;
            e.layer = layer;
            e.state = state;
            if (item.TryGetValue("weapon", out JToken weaponToken))
            {
                if (!TryParseNullableString(weaponToken, out e.weapon))
                    return false;
                e.hasWeapon = true;
            }
            list[i] = e;
        }
        actions = list;
        return true;
    }

    // 3.6p: set_keys. 항목 하나라도 틀리면 목록 전체를 적용하지 않는다. 항목마다 "set"과 "weapon" 중 하나만(명세 10 w11c)
    public static bool TryParseSetKeys(JToken value, out SetKeyEntry[] setKeys)
    {
        setKeys = null;
        if (value is not JArray array)
            return false;

        var list = new SetKeyEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!TryParseInput(item, out EActionInput inputKind, out int c, out DetectInput detect))
                return false;
            var entry = new SetKeyEntry { input = inputKind, code = c, detect = detect };
            bool hasSet = item.ContainsKey("set");
            bool hasWeapon = item.TryGetValue("weapon", out JToken weaponToken);
            bool hasSub = item.TryGetValue("sub_weapon", out JToken subToken);
            if (hasSet == hasWeapon || (hasSet && hasSub))
                return false;
            if (hasSet)
            {
                if (!SocketManager.TryGetLong(item["set"], out long set) || set < 0 || set > int.MaxValue)
                    return false;
                entry.set = (int)set;
            }
            else
            {
                if (!TryParseNullableString(weaponToken, out string weapon))
                    return false;
                entry.byName = true;
                entry.weapon = weapon;
                if (hasSub)
                {
                    if (!TryParseNullableString(subToken, out string subWeapon))
                        return false;
                    entry.hasSubKey = true;
                    entry.subWeapon = subWeapon;
                }
            }
            if (item.TryGetValue("pose", out JToken poseToken))
            {
                if (!TryParseNullableString(poseToken, out entry.pose))
                    return false;
                entry.hasPose = true;
            }
            list[i] = entry;
        }
        setKeys = list;
        return true;
    }

    // 3.6p: input 검사. key는 code 0∼255, mouse는 1∼5, detect는 group·value(·from)
    private static bool TryParseInput(JObject item, out EActionInput input, out int code, out DetectInput detect)
    {
        input = default;
        code = 0;
        detect = default;
        string kind = SocketManager.AsString(item["input"]);
        if (kind == "detect")
        {
            input = EActionInput.detect;
            return TryParseDetect(item, out detect);
        }
        if (!SocketManager.TryGetLong(item["code"], out long raw) || raw < 0 || raw > 255)
            return false;
        code = (int)raw;
        if (kind == "key")
            input = EActionInput.key;
        else if (kind == "mouse" && code >= 1 && code <= 5)
            input = EActionInput.mouse;
        else
            return false;
        return true;
    }

    // from이 없으면 직전 값을 보지 않고, from: null이면 직전 값이 null일 때만 눌림(명세 06 a42)
    private static bool TryParseDetect(JObject item, out DetectInput detect)
    {
        detect = default;
        string group = SocketManager.AsString(item["group"]);
        if (string.IsNullOrEmpty(group))
            return false;
        if (!TryParseNullableString(item["value"], out string value))
            return false;
        detect.group = group;
        detect.value = value ?? "";
        detect.valueIsNull = value == null;
        if (item.TryGetValue("from", out JToken fromToken))
        {
            if (!TryParseNullableString(fromToken, out string from))
                return false;
            detect.useFrom = true;
            detect.from = from ?? "";
            detect.fromIsNull = from == null;
        }
        return true;
    }

    // 문자열 또는 JSON null만 허용. 필드가 없으면(token null) 거부
    private static bool TryParseNullableString(JToken token, out string value)
    {
        value = null;
        if (token == null)
            return false;
        if (token.Type == JTokenType.Null)
            return true;
        if (token.Type != JTokenType.String)
            return false;
        value = (string)token;
        return true;
    }

    private static void WriteInput(JObject obj, EActionInput input, int code, DetectInput detect)
    {
        obj["input"] = input.ToString();
        if (input != EActionInput.detect)
        {
            obj["code"] = code;
            return;
        }
        obj["group"] = detect.group;
        obj["value"] = detect.Value;
        if (detect.useFrom)
            obj["from"] = detect.From;
    }

    private static JArray ActionsToJson(ActionEntry[] entries)
    {
        var array = new JArray();
        foreach (ActionEntry e in entries)
        {
            var obj = new JObject();
            WriteInput(obj, e.input, e.code, e.detect);
            obj["layer"] = e.layer;
            obj["state"] = e.state;
            obj["type"] = e.type.ToString();
            if (e.hasWeapon)
                obj["weapon"] = e.weapon != null ? (JToken)e.weapon : JValue.CreateNull();
            array.Add(obj);
        }
        return array;
    }

    private static JArray SetKeysToJson(SetKeyEntry[] entries)
    {
        var array = new JArray();
        foreach (SetKeyEntry e in entries)
        {
            var obj = new JObject();
            WriteInput(obj, e.input, e.code, e.detect);
            if (e.byName)
            {
                obj["weapon"] = e.weapon != null ? (JToken)e.weapon : JValue.CreateNull();
                if (e.hasSubKey)
                    obj["sub_weapon"] = e.subWeapon != null ? (JToken)e.subWeapon : JValue.CreateNull();
            }
            else
                obj["set"] = e.set;
            if (e.hasPose)
                obj["pose"] = e.pose != null ? (JToken)e.pose : JValue.CreateNull();
            array.Add(obj);
        }
        return array;
    }

    private void Start()
    {
        if (mode == ECharacterMode.tracking)
        {
            InitSetKeys();
            return;
        }

        animator = GetComponent<Animator>();
        aimTransforms = new Transform[aimBones.Length];
        for (int i = 0; i < aimBones.Length; i++)
            aimTransforms[i] = animator.GetBoneTransform(aimBones[i].bone); // 모델에 없으면 null이라 건너뜀
        if (!animator.runtimeAnimatorController)
        {
            Debug.LogWarning("[모션] Animator Controller가 비어 있어 게임 입력 파라미터를 넣지 않습니다.");
            return;
        }

        defaultController = animator.runtimeAnimatorController;
        InitControllerState();
        ApplyActionList(false);
        ClearActionLayerWeights(); // 명세 06 a33: 동작 레이어는 평소 0
        InitSetKeys();
        ApplyController(CharacterManager.CurrentWeapon); // Start 전에 고른 무기(명세 10 w12a)
    }

    private void InitSetKeys()
    {
        setKeyList ??= setKeys;
        setKeysReady = true;
        ResolveSetKeys();
        WarnStates();
    }

    // 명세 06 a51-2∼a51-4. restart면(게임을 바꿈) 지금 상태를 유지하지 않고 첫 상태로 간다
    public void SetStates(StateEntry[] list, bool restart)
    {
        StateEntry old = CurrentState;
        states = list;
        nameWarnedSets.Clear();
        WarnStates();
        int kept = old != null && stateEntered && !restart ? System.Array.FindIndex(list, s => s.id == old.id) : -1;
        if (kept >= 0)
        {
            ChangeState(kept, old, !list[kept].SameEquip(old));
            return;
        }
        stateEntered = false;
        ChangeState(list.Length > 0 ? 0 : -1, old, true);
    }

    // 캐릭터를 새로 만들 때 시작 상태의 무기·자세를 적용한다(명세 06 a51-2). 키와 잠금은 Configure에서 이미 시작 상태다
    public void EnterStartState()
    {
        Equip(CurrentState);
    }

    // 의상만 바꿀 때 지금 상태를 잇는다(명세 06 a51-2). 무기·자세는 CharacterManager가 잇는다
    public void RestoreState(string id, bool entered)
    {
        int index = System.Array.FindIndex(states, s => s.id == id);
        if (index < 0) return;
        stateIndex = index;
        stateEntered = entered;
        ApplyStateFuncs();
    }

    private void ChangeState(int index, StateEntry old, bool equip)
    {
        stateIndex = index;
        StateEntry next = CurrentState;
        if (old?.id != next?.id)
            Debug.Log($"[모션] 상태 {old?.id ?? "없음"} → {next?.id ?? "없음"}"); // 명세 06 a51-11
        ApplyStateFuncs(); // 무기를 바꾸기 전에 해야 들고 있던 무기의 기능이 뗌을 받는다
        if (equip) Equip(next);
        ApplyActionList(true);
        UpdateSetKeyBlocked();
    }

    private void ApplyStateFuncs()
    {
        if (funcInput) funcInput.SetState(CurrentState);
    }

    // 명세 06 a51-5
    private void Equip(StateEntry s)
    {
        if (s == null) return;
        if (s.hasWeapon)
        {
            if (TryFindWeapons(s, out int weapon, out int sub))
                CharacterManager.SetCurrentWeapon(weapon, Mathf.Max(sub, 0), s.hasPose, s.pose);
        }
        else if (s.hasPose)
        {
            CharacterManager.SetCurrentPose(s.pose);
        }
    }

    // sub: 0 = 보조무기 없음, -1 = 쓸 수 없는 보조무기
    private bool TryFindWeapons(StateEntry s, out int weapon, out int sub)
    {
        weapon = s.weapon == null ? 0 : preset.FindWeapon(s.weapon);
        sub = 0;
        if (s.subWeapon != null)
        {
            sub = preset.FindWeapon(s.subWeapon);
            if (sub < 1 || !preset.IsSubUsable(sub)) sub = -1;
        }
        return preset.IsMainUsable(weapon);
    }

    private void WarnStates()
    {
        if (!setKeysReady) return;
        foreach (StateEntry s in states)
        {
            if (!s.hasWeapon) continue;
            if (!TryFindWeapons(s, out _, out int sub))
                SocketManager.Report("warn", $"[모션] 상태 {s.id}: 쓸 수 없는 무기 {s.weapon}라 이 상태의 무기·자세는 적용하지 않습니다.");
            else if (sub < 0)
                SocketManager.Report("warn", $"[모션] 상태 {s.id}: 쓸 수 없는 보조무기 {s.subWeapon}라 주무기만 듭니다.");
        }
    }

    // 명세 06 a51-1. 목록 뒤쪽 상태가 이기고 한 프레임에 한 번만 바뀐다
    private void CheckStateEnter(GameInputReceiveManager input)
    {
        int target = -1;
        for (int i = 0; i < states.Length; i++)
        {
            if (i == stateIndex) continue;
            (EActionInput input, int code)[] enter = states[i].enter;
            for (int n = 0; n < enter.Length; n++)
                if (IsDown(enter[n].input, enter[n].code, input)) target = i;
        }
        if (target < 0) return;

        foreach ((EActionInput kind, int code) in states[target].enter)
        {
            if (kind == EActionInput.key) input.ConsumeKeyDown(code);
            else input.ConsumeButtonDown(code);
        }
        stateEntered = true;
        RuntimeAnimatorController before = animator.runtimeAnimatorController;
        ChangeState(target, CurrentState, true);
        if (animator.runtimeAnimatorController != before)
            animator.Update(0f); // 같은 프레임의 다른 입력이 동작을 시작할 때 되돌아갈 상태를 읽을 수 있게 한다
    }

    // 지금 Controller 기준으로 파라미터와 레이어별 동작 상태를 새로 잡는다. 진행 중이던 동작은 되돌림 없이 버린다(명세 06 a36-1)
    private void InitControllerState()
    {
        hasDirection = false;
        hasSpeed = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type != AnimatorControllerParameterType.Float) continue;
            if (p.nameHash == DirectionHash) hasDirection = true;
            else if (p.nameHash == SpeedHash) hasSpeed = true;
        }
        WarnMissing(hasDirection, "Direction");
        WarnMissing(hasSpeed, "Speed");

        int layers = animator.layerCount;
        activeEntry = new int[layers];
        returnHash = new int[layers];
        startFrame = new int[layers];
        weightTarget = new float[layers];
        weightDriven = new bool[layers];
        for (int i = 0; i < layers; i++)
            activeEntry[i] = -1;

        poseIndex = animator.GetLayerIndex(poseLayer);
        if (poseIndex == 0) poseIndex = -1;
        poseHash = 0;
        if (poseIndex > 0) animator.SetLayerWeight(poseIndex, 0f);
    }

    // 명세 06 a36: 받은 목록으로 바꾼다
    public void SetSetKeys(SetKeyEntry[] list)
    {
        setKeyList = list;
        ResolveSetKeys();
    }

    // 명세 06 a36, 10 w6·w11c: 목록에 없거나 쓸 수 없는 무기는 경고하고 그 항목만 쓰지 않는다
    private void ResolveSetKeys()
    {
        if (!setKeysReady) return;

        setKeyValid = new bool[setKeyList.Length];
        setKeyNumber = new int[setKeyList.Length];
        setKeySub = new int[setKeyList.Length];
        for (int i = 0; i < setKeyList.Length; i++)
        {
            SetKeyEntry e = setKeyList[i];
            int number = e.byName ? (e.weapon == null ? 0 : preset.FindWeapon(e.weapon)) : e.set;
            setKeyNumber[i] = number;
            setKeyValid[i] = preset.IsMainUsable(number);
            if (!setKeyValid[i])
            {
                SocketManager.Report("warn", $"[모션] 구성 {(e.byName ? e.weapon : e.set.ToString())}: 쓸 수 없는 무기라 이 구성 키는 쓰지 않습니다.");
                continue;
            }
            if (e.byName && e.subWeapon != null)
            {
                int sub = preset.FindWeapon(e.subWeapon);
                if (sub >= 1 && preset.IsSubUsable(sub))
                    setKeySub[i] = sub;
                else
                    SocketManager.Report("warn", $"[모션] 구성 {e.weapon}: 쓸 수 없는 보조무기 {e.subWeapon}라 주무기만 듭니다.");
            }
        }
        UpdateSetKeyBlocked();
    }

    private void UpdateSetKeyBlocked()
    {
        if (!setKeysReady) return;
        StateEntry state = CurrentState;
        setKeyBlocked = new bool[setKeyList.Length];
        for (int i = 0; i < setKeyList.Length; i++)
            setKeyBlocked[i] = state != null && state.Uses(setKeyList[i].input, setKeyList[i].code, setKeyList[i].detect);
    }

    // 명세 06 a36·a36-1, 10 w14: 무기 번호(CharacterManager가 관리)에 맞는 Controller로 바꾼다.
    // Controller가 달라질 때만 대입하고 진행 중 동작은 되돌림 없이 취소·동작 레이어 가중치는 0. 같으면 이동과 조건이 맞는 동작이 이어진다(a48-4).
    // Start 전이면 아무것도 하지 않는다(Start가 지금 무기로 맞춘다)
    public void ApplyController(int weapon)
    {
        if (!animator || activeEntry == null || !preset.TryGetController(weapon, defaultController, out RuntimeAnimatorController controller))
            return;
        if (animator.runtimeAnimatorController != controller)
        {
            animator.runtimeAnimatorController = controller;
            InitControllerState();
            ApplyActionList(false);
            ClearActionLayerWeights();
        }
        else
        {
            for (int layer = 0; layer < activeEntry.Length; layer++)
                if (activeEntry[layer] >= 0 && !MatchesWeapon(actionList[activeEntry[layer]]))
                    ReturnAction(layer);
        }
        ApplyPose();
    }

    // 명세 06 a48-2·a48-5. 가중치는 UpdateActions가 weightTarget까지 옮긴다. Start 전이면 아무것도 하지 않는다(Start가 지금 자세로 맞춘다)
    public void ApplyPose()
    {
        if (!animator || activeEntry == null) return;
        string state = CharacterManager.CurrentPoseState;
        int hash = 0;
        if (!string.IsNullOrEmpty(state))
        {
            if (poseIndex > 0) hash = FindState(poseIndex, poseLayer, state);
            if (hash == 0 && poseWarned.Add(state))
                Debug.LogWarning($"[모션] 자세 {poseLayer}.{state}가 Controller에 없어 자세 없이 진행합니다. 레이어(0번 제외)와 상태를 추가하세요.");
        }
        if (hash == poseHash) return;

        if (hash != 0)
        {
            if (animator.GetLayerWeight(poseIndex) > 0f)
                animator.CrossFadeInFixedTime(hash, actionFade, poseIndex);
            else
                animator.Play(hash, poseIndex, 0f);
        }
        poseHash = hash;
        weightTarget[poseIndex] = hash != 0 ? 1f : 0f;
        weightDriven[poseIndex] = true;
    }

    // 짧은 이름과 "레이어.상태" 모두 받는다. 없으면 0
    private int FindState(int layer, string layerName, string state)
    {
        int hash = Animator.StringToHash(state);
        if (animator.HasState(layer, hash)) return hash;
        hash = Animator.StringToHash(layerName + "." + state);
        return animator.HasState(layer, hash) ? hash : 0;
    }

    private bool MatchesWeapon(ActionEntry e)
    {
        return !e.hasWeapon || preset.GetWeaponId(CharacterManager.CurrentWeapon) == e.weapon;
    }

    private void ClearActionLayerWeights()
    {
        for (int i = 0; i < actionLayer.Length; i++)
            if (actionLayer[i] > 0) animator.SetLayerWeight(actionLayer[i], 0f);
    }

    public void SetMoveKeys(MoveKeyMap map)
    {
        moveKeyList = map;
    }

    // 명세 06 a34: 받은 목록으로 바꾼다. 진행 중인 동작은 되돌린다
    public void SetActions(ActionEntry[] list)
    {
        actions = list;
        nameWarnedSets.Clear(); // 새 목록이면 구성마다 다시 한 번 알린다
        ApplyActionList(false);
    }

    private static bool SameInput(EActionInput inputA, int codeA, DetectInput a, EActionInput inputB, int codeB, DetectInput b)
    {
        if (inputA != inputB) return false;
        if (inputA != EActionInput.detect) return codeA == codeB;
        return a.group == b.group && a.Value == b.Value && a.useFrom == b.useFrom && a.From == b.From;
    }

    private static bool SameAction(ActionEntry a, ActionEntry b)
    {
        return SameInput(a.input, a.code, a.detect, b.input, b.code, b.detect) && a.layer == b.layer && a.state == b.state
            && a.type == b.type && a.hasWeapon == b.hasWeapon && a.weapon == b.weapon;
    }

    // 명세 06 a51-7
    private ActionEntry[] MergeActions()
    {
        StateEntry state = CurrentState;
        if (state == null) return actions;
        var merged = new List<ActionEntry>();
        foreach (ActionEntry e in actions)
            if (!state.Uses(e.input, e.code, e.detect)) merged.Add(e);
        merged.AddRange(state.actions);
        return merged.ToArray();
    }

    // 명세 06 a28: 지금 Controller에 없는 레이어·상태 이름은 그 항목만 조용히 쓰지 않는다
    // 진행 중 동작은 되돌리고, keepSame이면 새 목록에도 있는 같은 항목은 잇는다(a51-8)
    private void ApplyActionList(bool keepSame)
    {
        if (activeEntry == null) return;

        ActionEntry[] old = actionList;
        actionList = MergeActions();
        for (int layer = 0; layer < activeEntry.Length; layer++)
        {
            int idx = activeEntry[layer];
            if (idx < 0) continue;
            int same = keepSame ? System.Array.FindIndex(actionList, e => SameAction(e, old[idx])) : -1;
            if (same >= 0) activeEntry[layer] = same;
            else ReturnAction(layer);
        }

        actionLayer = new int[actionList.Length];
        actionHash = new int[actionList.Length];
        var missing = new List<string>();
        for (int i = 0; i < actionList.Length; i++)
        {
            ActionEntry e = actionList[i];
            int layer = string.IsNullOrEmpty(e.layer) ? -1 : animator.GetLayerIndex(e.layer);
            int hash = 0;
            if (layer >= 0 && layer != poseIndex && !string.IsNullOrEmpty(e.state)) // 자세 레이어는 동작에 쓰지 않는다(a48-3)
                hash = FindState(layer, e.layer, e.state);
            if (hash == 0)
                layer = -1;
            if (layer < 0)
                missing.Add($"{e.layer}.{e.state}");
            actionLayer[i] = layer;
            actionHash[i] = hash;
        }
        // 일부 구성에만 있는 이름은 정상이라 Unity 로그 한 줄만, 구성마다 처음 한 번(컨트롤러 log로 보내지 않음)
        int currentSet = CharacterManager.CurrentWeapon;
        if (missing.Count > 0 && nameWarnedSets.Add(currentSet))
            Debug.LogWarning($"[모션] 구성 {currentSet}에 없는 동작 {missing.Count}개: {string.Join(", ", missing)}");
    }

    private static void WarnMissing(bool exists, string name)
    {
        if (!exists) Debug.LogWarning($"[모션] Controller에 float 파라미터 {name}이 없어 넣지 않습니다.");
    }

    // 수신값은 SocketManager.Update에서 갱신되므로 LateUpdate에서 읽는다(명세 07 4.5k)
    private void LateUpdate()
    {
        // 만든 프레임에는 Animator가 아직 평가되지 않아 동작의 되돌아갈 상태를 알 수 없다. 그 프레임의 입력은 다음 프레임에 처리한다(07 4.5p)
        if (Time.frameCount == enabledFrame) return;

        // 감지 변화는 이 컴포넌트가 매 프레임 모두 꺼낸다. Animator가 없어 쓰지 못해도 버린다(명세 06 a42-3)
        detectBuffer.Clear();
        while (DetectState.TryDequeueChange(out DetectState.Change change))
            detectBuffer.Add(change);

        GameInputReceiveManager input = GameInputReceiveManager.Instance;
        if (mode == ECharacterMode.tracking)
        {
            if (input) CheckSetKeys(input);
            for (int i = 0; i < detectBuffer.Count; i++)
                CheckSetKeys(detectBuffer[i]);
            ApplyPendingSet();
            return;
        }

        if (!animator || !animator.runtimeAnimatorController) return;

        if (input && activeEntry != null) CheckStateEnter(input);
        StateEntry state = CurrentState;
        bool lookLock = state != null && state.lookLock;
        bool moveLock = state != null && state.moveLock;

        float dt = Time.deltaTime;

        Vector2 target = Vector2.zero;
        Vector2 velocity = Vector2.zero;
        if (input)
        {
            if (!moveLock) // a51-10
            {
                MoveKeyMap keys = MoveKeyEntries;
                target.x = (AnyKey(keys.right, input) ? 1f : 0f) - (AnyKey(keys.left, input) ? 1f : 0f);
                target.y = (AnyKey(keys.forward, input) ? 1f : 0f) - (AnyKey(keys.back, input) ? 1f : 0f);
                target = Vector2.ClampMagnitude(target, 1f);
                if (AnyKey(runKeys, input)) target *= runSpeed;
            }
            if (!lookLock) velocity = input.MouseVelocity; // a51-9
        }

        float moveBlend = moveSmoothTime > 0f ? 1f - Mathf.Exp(-dt / moveSmoothTime) : 1f;
        moveVector = Vector2.Lerp(moveVector, target, moveBlend);
        float speed = moveVector.magnitude;
        if (speed > DirectionEpsilon) direction = Mathf.Atan2(moveVector.x, moveVector.y) / Mathf.PI;

        // 속도 y는 아래가 +라서 부호를 뒤집는다(a10)
        float dx = velocity.x * dt * aimSensitivity;
        float dy = -velocity.y * dt * aimSensitivity;
        aimX += aimInvertX ? -dx : dx;
        aimY += aimInvertY ? -dy : dy;
        if (aimReturnTime > 0f)
        {
            float keep = Mathf.Exp(-dt / aimReturnTime);
            aimX *= keep;
            aimY *= keep;
        }
        else if (lookLock)
        {
            aimX = 0f;
            aimY = 0f;
        }
        aimX = Mathf.Clamp(aimX, -1f, 1f);
        aimY = Mathf.Clamp(aimY, -1f, 1f);

        if (hasDirection) animator.SetFloat(DirectionHash, direction);
        if (hasSpeed) animator.SetFloat(SpeedHash, speed);
        UpdateActions(dt, input);
        ApplyAim();
    }

    private static bool AnyKey(int[] keys, GameInputReceiveManager input)
    {
        if (keys == null) return false;
        for (int i = 0; i < keys.Length; i++)
            if (input.GetKey(keys[i])) return true;
        return false;
    }

    private static bool IsDown(EActionInput kind, int code, GameInputReceiveManager input)
    {
        if (kind == EActionInput.detect) return false;
        return kind == EActionInput.key ? input.GetKeyDown(code) : input.GetButtonDown(code);
    }

    // 명세 06 a42: 묶음 값이 value로 바뀐 순간(from이 있으면 직전 값도 일치)
    private static bool DetectPressed(DetectInput d, DetectState.Change c)
    {
        return c.Group == d.group && c.Value == d.Value && (!d.useFrom || c.Previous == d.From);
    }

    private static bool DetectReleased(DetectInput d, DetectState.Change c)
    {
        return c.Group == d.group && c.Previous == d.Value;
    }

    // 받은 순서대로 처리. 눌림을 먼저 보므로 같은 변화로 hold가 끝나고 다른 동작이 시작돼도 되돌아갈 상태는 처음 것이 유지된다(a33)
    private void ApplyDetectChanges()
    {
        for (int n = 0; n < detectBuffer.Count; n++)
        {
            DetectState.Change c = detectBuffer[n];
            for (int i = 0; i < actionList.Length; i++)
            {
                ActionEntry e = actionList[i];
                if (actionLayer[i] >= 0 && e.input == EActionInput.detect && DetectPressed(e.detect, c) && MatchesWeapon(e))
                    StartAction(i);
            }
            CheckSetKeys(c);
            for (int layer = 0; layer < activeEntry.Length; layer++)
            {
                int idx = activeEntry[layer];
                if (idx < 0) continue;
                ActionEntry e = actionList[idx];
                if (e.type == EActionType.hold && e.input == EActionInput.detect && DetectReleased(e.detect, c))
                    ReturnAction(layer);
            }
        }
        detectBuffer.Clear();
    }

    // 명세 06 a32·a33. 목록 순서로 보므로 한 프레임에 여럿이면 뒤쪽 항목이 이긴다
    private void UpdateActions(float dt, GameInputReceiveManager input)
    {
        if (activeEntry == null) return;

        if (input)
        {
            for (int i = 0; i < actionList.Length; i++)
            {
                if (actionLayer[i] < 0) continue;
                ActionEntry e = actionList[i];
                if (IsDown(e.input, e.code, input) && MatchesWeapon(e)) StartAction(i);
            }
            CheckSetKeys(input);
        }
        ApplyDetectChanges();

        for (int layer = 0; layer < activeEntry.Length; layer++)
        {
            int idx = activeEntry[layer];
            if (idx >= 0)
            {
                ActionEntry e = actionList[idx];
                bool finished;
                if (e.type == EActionType.hold)
                {
                    // detect hold의 끝은 ApplyDetectChanges가 정한다
                    bool held = e.input == EActionInput.detect
                        || input && (e.input == EActionInput.key ? input.GetKey(e.code) : input.GetButton(e.code));
                    finished = !held;
                }
                else
                {
                    finished = !animator.IsInTransition(layer) && IsStateEnded(layer, actionHash[idx]);
                }
                if (finished) ReturnAction(layer);
            }

            if (weightDriven[layer])
            {
                float step = actionFade > 0f ? dt / actionFade : 1f;
                float w = Mathf.MoveTowards(animator.GetLayerWeight(layer), weightTarget[layer], step);
                animator.SetLayerWeight(layer, w);
                if (w == weightTarget[layer]) weightDriven[layer] = false;
            }
        }

        ApplyPendingSet();
    }

    private void CheckSetKeys(GameInputReceiveManager input)
    {
        for (int i = 0; i < setKeyList.Length; i++)
            if (setKeyValid[i] && !setKeyBlocked[i] && IsDown(setKeyList[i].input, setKeyList[i].code, input))
                SelectSet(i);
    }

    private void CheckSetKeys(DetectState.Change c)
    {
        for (int i = 0; i < setKeyList.Length; i++)
            if (setKeyValid[i] && !setKeyBlocked[i] && setKeyList[i].input == EActionInput.detect && DetectPressed(setKeyList[i].detect, c))
                SelectSet(i);
    }

    private void SelectSet(int i)
    {
        pendingSet = setKeyNumber[i];
        pendingSub = setKeySub[i];
        pendingHasPose = setKeyList[i].hasPose;
        pendingPose = setKeyList[i].pose;
    }

    private void ApplyPendingSet()
    {
        if (pendingSet < 0) return;
        int set = pendingSet;
        pendingSet = -1;
        CharacterManager.SetCurrentWeapon(set, pendingSub, pendingHasPose, pendingPose);
    }

    private bool IsStateEnded(int layer, int hash)
    {
        if (animator.IsInTransition(layer) || Time.frameCount <= startFrame[layer])
            return false;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(layer);
        bool inAction = info.shortNameHash == hash || info.fullPathHash == hash;
        return !inAction || info.normalizedTime >= 1f; // 동작 상태에서 나갔어도 끝남(명세 06 a33)
    }

    private void StartAction(int idx)
    {
        int layer = actionLayer[idx];
        if (activeEntry[layer] < 0)
        {
            AnimatorStateInfo info = animator.IsInTransition(layer)
                ? animator.GetNextAnimatorStateInfo(layer) : animator.GetCurrentAnimatorStateInfo(layer);
            returnHash[layer] = info.fullPathHash;
        }
        activeEntry[layer] = idx;
        startFrame[layer] = Time.frameCount;
        animator.CrossFadeInFixedTime(actionHash[idx], actionFade, layer);
        if (layer != 0)
        {
            weightTarget[layer] = 1f;
            weightDriven[layer] = true;
        }
    }

    private void ReturnAction(int layer)
    {
        animator.CrossFadeInFixedTime(returnHash[layer], actionFade, layer);
        activeEntry[layer] = -1;
        if (layer != 0)
        {
            weightTarget[layer] = 0f;
            weightDriven[layer] = true;
        }
    }

    // Animator 결과 위에 얹는다. 위쪽 뼈부터 차례로 돌려 아래 뼈가 위 뼈의 회전을 이어받는다.
    private void ApplyAim()
    {
        Vector3 up = transform.up;
        Vector3 right = transform.right;
        for (int i = 0; i < aimTransforms.Length; i++)
        {
            Transform t = aimTransforms[i];
            if (!t) continue;
            float ratio = aimBones[i].ratio;
            Quaternion yaw = Quaternion.AngleAxis(aimX * aimMaxYaw * ratio, up);
            Quaternion pitch = Quaternion.AngleAxis(-aimY * aimMaxPitch * ratio, right); // y +가 위를 봄
            t.rotation = yaw * pitch * t.rotation;
        }
    }
}
