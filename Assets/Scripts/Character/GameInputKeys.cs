using System.Collections.Generic;
using Newtonsoft.Json.Linq;

// 게임 입력 목록(action_keys·set_keys·move_keys·states)의 형식과 JSON 해석. 명세 01 §3.6p·§3.6ad, 06 a34∼a36·a42·a51. 적용은 GameInputMotion이 한다
public static class GameInputKeys
{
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

    public static JArray StatesToJson(StateEntry[] entries)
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

    public static JObject MoveKeysToJson(MoveKeyMap map)
    {
        return new JObject
        {
            ["forward"] = new JArray(map.forward ?? new int[0]),
            ["back"] = new JArray(map.back ?? new int[0]),
            ["left"] = new JArray(map.left ?? new int[0]),
            ["right"] = new JArray(map.right ?? new int[0]),
        };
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

    public static JArray ActionsToJson(ActionEntry[] entries)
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

    public static JArray SetKeysToJson(SetKeyEntry[] entries)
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

    public static bool SameInput(EActionInput inputA, int codeA, DetectInput a, EActionInput inputB, int codeB, DetectInput b)
    {
        if (inputA != inputB) return false;
        if (inputA != EActionInput.detect) return codeA == codeB;
        return a.group == b.group && a.Value == b.Value && a.useFrom == b.useFrom && a.From == b.From;
    }

    public static bool SameAction(ActionEntry a, ActionEntry b)
    {
        return SameInput(a.input, a.code, a.detect, b.input, b.code, b.detect) && a.layer == b.layer && a.state == b.state
            && a.type == b.type && a.hasWeapon == b.hasWeapon && a.weapon == b.weapon;
    }
}
