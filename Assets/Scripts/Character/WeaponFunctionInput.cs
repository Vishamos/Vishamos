using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 weapon_func_keys: 키·마우스·제스처의 눌림·뗌을 손에 든 무기의 기능에 보낸다. 명세 10 w36∼w46, 01 3.6z, 08 c13.
// 배치: CharacterManager가 캐릭터를 만들 때 붙인다(모델 프리팹에 붙이지 않음). 키 코드는 로그·화면에 내보내지 않는다
public class WeaponFunctionInput : MonoBehaviour
{
    public enum EInput { key, mouse, gesture }

    public enum EShape { fist, open, point, victory }

    public struct Entry
    {
        public int func;
        public EInput input;
        public int code;
        public EShape shape;
    }

    private static WeaponFunctionInput current;

    private Entry[] commonEntries = new Entry[0]; // 받은 weapon_func_keys
    private Entry[] entries = new Entry[0]; // 지금 쓰는 목록 = 공통 + 지금 상태(명세 06 a51-7)
    private GameInputKeys.StateEntry state;
    private WeaponSockets sockets;
    private int enabledFrame;

    public void Configure(WeaponSockets sockets, Entry[] entries)
    {
        this.sockets = sockets;
        commonEntries = entries;
        this.entries = entries;
    }

    private void OnEnable()
    {
        current = this;
        enabledFrame = Time.frameCount;
    }

    private void OnDisable()
    {
        if (current == this)
            current = null;
    }

    // 손 모양 인식(HandGesture, 명세 13)이 보내는 눌림·뗌. 그 손에 든 무기의 기능만 발동한다(w38·w43a)
    public static void OnGesture(WeaponData.EWeaponHand hand, EShape shape, bool pressed)
    {
        if (!current || !current.sockets)
            return;
        for (int i = 0; i < current.entries.Length; i++)
        {
            Entry e = current.entries[i];
            if (e.input == EInput.gesture && e.shape == shape)
                current.Fire(hand, e.func, pressed);
        }
    }

    // 누르고 있던 기능은 뗀 것으로 처리하고 새 목록을 쓴다(w46)
    public void SetEntries(Entry[] list)
    {
        commonEntries = list;
        Merge();
    }

    // 명세 06 a51-7·a51-8. null = 상태 없음
    public void SetState(GameInputKeys.StateEntry state)
    {
        this.state = state;
        Merge();
    }

    private void Merge()
    {
        entries = commonEntries;
        if (state != null)
        {
            var merged = new List<Entry>();
            foreach (Entry e in commonEntries)
                if (!state.Uses(e)) merged.Add(e);
            merged.AddRange(state.funcs);
            entries = merged.ToArray();
        }
        ExitAll();
    }

    private void ExitAll()
    {
        if (!sockets)
            return;
        // 에디터의 GetComponent는 없는 컴포넌트를 가짜 null로 돌려주므로 ?.를 쓰지 않는다
        WeaponFunctions left = sockets.GetFunctions(WeaponData.EWeaponHand.left);
        WeaponFunctions right = sockets.GetFunctions(WeaponData.EWeaponHand.right);
        if (left)
            left.ExitAll();
        if (right)
            right.ExitAll();
    }

    // 수신값은 SocketManager.Update에서 갱신되므로 LateUpdate에서 읽는다(명세 07 4.5k)
    private void LateUpdate()
    {
        if (!sockets || Time.frameCount == enabledFrame)
            return;
        GameInputReceiveManager input = GameInputReceiveManager.Instance;
        if (!input)
            return;
        for (int i = 0; i < entries.Length; i++)
        {
            Entry e = entries[i];
            if (e.input == EInput.gesture)
                continue;
            bool isKey = e.input == EInput.key;
            if (isKey ? input.GetKeyDown(e.code) : input.GetButtonDown(e.code))
                FireBoth(e.func, true);
            if (isKey ? input.GetKeyUp(e.code) : input.GetButtonUp(e.code))
                FireBoth(e.func, false);
        }
    }

    // 키·마우스에는 손 구분이 없어 두 손 모두 발동한다(w43a)
    private void FireBoth(int func, bool pressed)
    {
        Fire(WeaponData.EWeaponHand.left, func, pressed);
        Fire(WeaponData.EWeaponHand.right, func, pressed);
    }

    private void Fire(WeaponData.EWeaponHand hand, int func, bool pressed)
    {
        WeaponFunctions functions = sockets.GetFunctions(hand);
        if (functions)
            functions.SetPressed(func, pressed);
    }

    // 명세 01 3.6z. 목록은 지금 프리셋·게임 아래에 저장한다(08 c13)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("weapon_func_keys", value =>
        {
            if (!TryParse(value, out Entry[] list))
                return SocketManager.EConfigResult.Invalid;
            if (!HumanoidCharacter.HasCurrent("weapon_func_keys"))
                return SocketManager.EConfigResult.Handled;
            if (!current)
                return SocketManager.EConfigResult.Handled;
            current.SetEntries(list);
            CharacterManager.SavePresetKey("weapon_func_keys", value);
            return SocketManager.EConfigResult.Applied;
        }, () => current ? ToJson(current.commonEntries) : null);
    }

    // 명세 10 w42: 항목 하나라도 틀리면 목록 전체를 적용하지 않는다. detect 입력은 받지 않는다
    public static bool TryParse(JToken value, out Entry[] result)
    {
        result = null;
        if (value is not JArray array)
            return false;
        var list = new Entry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!SocketManager.TryGetLong(item["func"], out long func) || func < 1 || func > WeaponFunctions.FuncCount)
                return false;
            var e = new Entry { func = (int)func };
            switch (SocketManager.AsString(item["input"]))
            {
                case "key":
                case "mouse":
                    bool isKey = SocketManager.AsString(item["input"]) == "key";
                    if (!SocketManager.TryGetLong(item["code"], out long code) || code < (isKey ? 0 : 1) || code > (isKey ? 255 : 5))
                        return false;
                    e.input = isKey ? EInput.key : EInput.mouse;
                    e.code = (int)code;
                    break;
                case "gesture":
                    string shape = SocketManager.AsString(item["shape"]);
                    if (shape == "fist")
                        e.shape = EShape.fist;
                    else if (shape == "open")
                        e.shape = EShape.open;
                    else if (shape == "point")
                        e.shape = EShape.point;
                    else if (shape == "victory")
                        e.shape = EShape.victory;
                    else
                        return false;
                    e.input = EInput.gesture;
                    break;
                default:
                    return false;
            }
            list[i] = e;
        }
        result = list;
        return true;
    }

    public static JArray ToJson(Entry[] list)
    {
        var array = new JArray();
        foreach (Entry e in list)
        {
            var obj = new JObject
            {
                ["func"] = e.func,
                ["input"] = e.input.ToString(),
            };
            if (e.input == EInput.gesture)
                obj["shape"] = e.shape.ToString();
            else
                obj["code"] = e.code;
            array.Add(obj);
        }
        return array;
    }
}
