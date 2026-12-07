using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 character·motion으로 화면의 캐릭터와 움직임을 바꾸고, 캐릭터 설정을 저장한다. 명세 08 c1·c3∼c5·c7·c10∼c20, 01 §3.6n·3.6t·3.6u·3.6v·3.6x.
// 배치: 씬에 하나. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class CharacterSwitcher : MonoBehaviour
{
    private delegate bool TryParse<T>(JToken value, out T result);

    [Tooltip("컨트롤러가 고를 수 있는 캐릭터. id·model이 비었거나 움직임이 하나도 없는 프리셋은 목록에서 빠진다(characters.get에도 안 나옴)")]
    [SerializeField] private CharacterPreset[] presets = new CharacterPreset[0];
    [Tooltip("처음 띄울 캐릭터의 프리셋 id(컨트롤러 character 값과 같은 문자열). 저장된 마지막 캐릭터가 있으면 그것이 먼저. 비면 목록 첫 항목")]
    [SerializeField] private string startCharacter;
    [SerializeField] private Transform spawnPoint; // 캐릭터를 만들 부모이자 위치·회전. 비우면 이 오브젝트

    private static CharacterSwitcher instance;

    private GameObject holder; // 꺼 둔 임시 부모. 여기서 값을 넣은 뒤 spawnPoint로 옮겨야 컴포넌트가 값을 받은 채 초기화된다(c11)
    private GameObject currentObject;
    private CharacterPreset currentPreset;
    private ECharacterMode currentMode; // 지금 움직임(c20)
    private bool rootLocked = true; // 전역 값(c14)
    private string game; // 전역 값(c17). null이면 게임 지정 없음
    private int currentWeapon; // 지금 캐릭터의 주무기 번호(명세 10 w5). 캐릭터를 만들 때 0(w12). 구성 키·weapon 키 모두 SetWeapon을 거친다
    private int currentSub; // 보조무기 번호. 0 = 없음. allowSub가 꺼진 주무기에서는 항상 0(w28a)
    private GameInputMotion currentMotion;
    private WeaponSockets currentSockets;
    private bool socketWarned;

    public static int CurrentWeapon => instance ? instance.currentWeapon : 0;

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
        rootLocked = FileIOManager.SavedRootLocked ?? true;
        game = FileIOManager.LastGame;
        if (currentObject)
            return; // Start 전에 config.set character로 이미 만들었다
        WarnDuplicateIds();
        foreach (CharacterPreset preset in presets)
            if (preset)
                preset.WarnMotionMode();

        int index = -1;
        string saved = FileIOManager.LastCharacter;
        if (!string.IsNullOrEmpty(saved))
        {
            index = IndexOf(saved);
            if (index < 0)
                Debug.LogWarning($"[캐릭터] 저장된 캐릭터 {saved}가 목록에 없음");
        }
        if (index < 0 && !string.IsNullOrEmpty(startCharacter))
        {
            index = IndexOf(startCharacter);
            if (index < 0)
                Debug.LogWarning("[캐릭터] startCharacter가 목록에 없어 첫 항목을 씁니다.");
        }
        if (index < 0)
            index = FirstValid();
        if (index < 0)
        {
            Debug.LogWarning("[캐릭터] 사용할 수 있는 CharacterPreset(id·모델·움직임 하나 이상)이 목록에 없습니다.");
            return;
        }
        Spawn(presets[index], PickMode(presets[index], SavedMode()));
    }

    private static string MotionName(ECharacterMode mode) => mode == ECharacterMode.game ? "animator" : "tracking";

    private static bool TryParseMotion(string value, out ECharacterMode mode)
    {
        mode = value == "animator" ? ECharacterMode.game : ECharacterMode.tracking;
        return value == MotionName(mode);
    }

    private static ECharacterMode SavedMode()
    {
        return TryParseMotion(FileIOManager.LastMotion, out ECharacterMode mode) ? mode : ECharacterMode.tracking;
    }

    // 지원하지 않는 움직임이면 지원하는 쪽(c20)
    private static ECharacterMode PickMode(CharacterPreset preset, ECharacterMode wanted)
    {
        if (preset.Supports(wanted))
            return wanted;
        return wanted == ECharacterMode.game ? ECharacterMode.tracking : ECharacterMode.game;
    }

    private void WarnDuplicateIds()
    {
        var seen = new HashSet<string>();
        var duplicates = new HashSet<string>();
        foreach (CharacterPreset preset in presets)
            if (preset && preset.IsValid && !seen.Add(preset.Id))
                duplicates.Add(preset.Id);
        if (duplicates.Count > 0)
            Debug.LogWarning($"[캐릭터] 같은 id의 프리셋이 둘 이상이라 첫 항목만 씁니다: {string.Join(", ", duplicates)}. 인스펙터 presets의 id를 고치세요.");
    }

    private int IndexOf(string id)
    {
        for (int i = 0; i < presets.Length; i++)
            if (presets[i] && presets[i].IsValid && presets[i].Id == id)
                return i;
        return -1;
    }

    private int FirstValid()
    {
        for (int i = 0; i < presets.Length; i++)
            if (presets[i] && presets[i].IsValid)
                return i;
        return -1;
    }

    // 컴포넌트가 초기화되기 전(꺼 둔 부모 아래)에 에셋·저장값을 넣고 spawnPoint 아래로 옮겨 켠다(c3·c11)
    private void Spawn(CharacterPreset preset, ECharacterMode mode)
    {
        if (!holder)
        {
            holder = new GameObject("CharacterHolder");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
        }

        GameObject obj = Instantiate(preset.Model, holder.transform);
        Configure(obj, preset, mode);

        Transform t = obj.transform;
        Transform parent = spawnPoint ? spawnPoint : transform;
        if (SpaceManager.TryGetCharacterPose(out Vector3 position, out Quaternion rotation))
        {
            // 공간 기준점(명세 09 s7). 꺼 둔 부모 아래에서 월드 위치를 정한 뒤 옮긴다
            t.SetPositionAndRotation(position, rotation * preset.Model.transform.rotation);
            t.SetParent(parent, true);
        }
        else
        {
            t.localPosition = Vector3.zero;
            t.localRotation = preset.Model.transform.rotation; // 프리팹 자신의 방향(예: y 180°)은 spawnPoint 기준으로 유지
            t.SetParent(parent, false);
        }

        currentObject = obj;
        currentPreset = preset;
        currentMode = mode;
        currentWeapon = 0;
        currentSub = 0;
        currentMotion = obj.GetComponent<GameInputMotion>();
        currentSockets = obj.GetComponent<WeaponSockets>();
        socketWarned = false;
    }

    // 명세 10 w5·w7a·w9·w14: 주무기·보조무기 번호로 바꾼다(구성 키·컨트롤러 weapon·sub_weapon 키 공용). 쓸 수 없으면 false, 둘 다 같으면 아무것도 하지 않는다.
    // Controller는 game 캐릭터만 주무기가 바뀔 때 바꾸고, 손의 오브젝트는 모든 캐릭터가 달라진 손만 바꾼다
    public static bool SetCurrentWeapon(int weapon, int sub)
    {
        return instance && instance.SetWeapon(weapon, sub);
    }

    private bool SetWeapon(int weapon, int sub)
    {
        if (!currentObject || !currentPreset)
            return false;
        if (!currentPreset.IsMainUsable(weapon) || !currentPreset.IsSubUsable(sub))
            return false;
        WeaponData mainData = weapon == 0 ? null : currentPreset.Weapons[weapon - 1];
        if (mainData && !mainData.AllowSub)
            sub = 0; // w28a: 경고 없이 보조무기 없음
        if (weapon == currentWeapon && sub == currentSub)
            return true;

        Debug.Log($"[모션] 구성 {Describe(currentWeapon, currentSub)} → {Describe(weapon, sub)}"); // 명세 06 a20: 컨트롤러 log로는 보내지 않음
        bool mainChanged = weapon != currentWeapon;
        currentWeapon = weapon;
        currentSub = sub;
        if (mainChanged && currentMode == ECharacterMode.game && currentMotion)
            currentMotion.ApplyController(weapon);

        // w28a: 보조무기는 주무기의 반대 손. 맨손은 오른손
        WeaponData.EWeaponHand mainHand = mainData ? mainData.MainHand : WeaponData.EWeaponHand.right;
        WeaponData.EWeaponHand subHand = mainHand == WeaponData.EWeaponHand.left ? WeaponData.EWeaponHand.right : WeaponData.EWeaponHand.left;
        WeaponData subData = sub == 0 ? null : currentPreset.Weapons[sub - 1];
        bool attached;
        if (currentSockets)
        {
            currentSockets.SetRoles(mainHand, subData);
            attached = currentSockets.SetHand(mainHand, mainData);
            attached &= currentSockets.SetHand(subHand, subData);
        }
        else
        {
            attached = (!mainData || !mainData.Prefab) && (!subData || !subData.Prefab);
        }
        if (!attached && !socketWarned)
        {
            socketWarned = true;
            Debug.LogWarning($"[캐릭터] {currentPreset.Id}: 모델에 WeaponSockets 또는 그 손의 소켓이 없어 무기를 손에 붙이지 않습니다. 모델 프리팹 루트에 WeaponSockets를 두고 소켓을 연결하세요.");
        }
        return true;
    }

    private static string Describe(int weapon, int sub)
    {
        return sub == 0 ? weapon.ToString() : $"{weapon}+{sub}";
    }

    // 명세 10 w11a: weapon·sub_weapon 값(id 문자열 또는 null)을 번호로. 그 캐릭터 목록에 없거나 쓸 수 없으면 false
    private bool TryParseWeapon(JToken value, bool isSub, out int number)
    {
        number = 0;
        if (value.Type == JTokenType.Null)
            return true;
        if (value.Type != JTokenType.String)
            return false;
        number = currentPreset.FindWeapon((string)value);
        return number >= 1 && (isSub ? currentPreset.IsSubUsable(number) : currentPreset.IsMainUsable(number));
    }

    // 명세 08 c11·c13: 값은 저장값, 없으면 에셋 기본값
    private void Configure(GameObject obj, CharacterPreset preset, ECharacterMode mode)
    {
        MotionProfile profile = preset.GetMotion(mode);

        Animator animator = obj.GetComponent<Animator>();
        if (animator && profile.Controller)
            animator.runtimeAnimatorController = profile.Controller;

        preset.WarnDuplicateWeapons();

        HumanoidCharacter character = obj.GetComponent<HumanoidCharacter>();
        if (character)
            character.SetMode(mode);

        HumanoidBody body = obj.GetComponent<HumanoidBody>();
        if (body)
            body.SetMotionProfile(profile);

        HumanoidRoot root = obj.GetComponent<HumanoidRoot>();
        if (root)
            root.Configure(rootLocked);

        GameInputMotion motion = obj.GetComponent<GameInputMotion>();
        if (!motion)
        {
            Debug.LogWarning($"[캐릭터] {preset.Id}: 모델 루트에 GameInputMotion이 없어 게임 입력(이동·동작·구성 키)을 받지 않습니다.");
            return;
        }
        LoadKeys(preset, profile, game, out var actions, out var setKeys, out var moveKeys);
        motion.Configure(preset, mode, actions, setKeys, moveKeys);
    }

    // (프리셋, 게임)의 키 목록 3종. 게임이 있는데 저장값이 없으면 빈 목록, 게임이 없으면 profile 기본(c17)
    private void LoadKeys(CharacterPreset preset, MotionProfile profile, string game, out GameInputMotion.ActionEntry[] actions,
        out GameInputMotion.SetKeyEntry[] setKeys, out GameInputMotion.MoveKeyMap moveKeys)
    {
        bool hasGame = game != null;
        actions = LoadSaved<GameInputMotion.ActionEntry[]>(preset.Id, game, "action_keys", GameInputMotion.TryParseActions,
            hasGame ? new GameInputMotion.ActionEntry[0] : profile.Actions);
        setKeys = LoadSaved<GameInputMotion.SetKeyEntry[]>(preset.Id, game, "set_keys", GameInputMotion.TryParseSetKeys,
            hasGame ? new GameInputMotion.SetKeyEntry[0] : profile.SetKeys);
        moveKeys = LoadSaved<GameInputMotion.MoveKeyMap>(preset.Id, game, "move_keys", GameInputMotion.TryParseMoveKeys,
            hasGame ? new GameInputMotion.MoveKeyMap { forward = new int[0], back = new int[0], left = new int[0], right = new int[0] } : profile.MoveKeys);
    }

    // 저장값이 없으면 기본값, 형식이 틀리면 그 키만 기본값(c16·c17). 시작 때는 컨트롤러가 연결 전이라 Unity 로그만 쓴다
    private T LoadSaved<T>(string presetId, string game, string key, TryParse<T> parse, T fallback)
    {
        JToken saved = FileIOManager.GetPresetKey(presetId, game, key);
        if (saved == null)
            return fallback;
        if (parse(saved, out T result))
            return result;
        Debug.LogWarning($"[캐릭터] {presetId} 저장된 {key}를 읽지 못함");
        return fallback;
    }

    // 같은 id면 아무것도 하지 않는다. 없는 id면 false. motion은 같은 config.set에 온 값으로, 여기서 함께 적용해 한 번만 만든다(c20)
    private bool TrySwitch(string id, string motion, out bool changed)
    {
        changed = false;
        int index = IndexOf(id);
        if (index < 0)
            return false;
        if (currentPreset && currentPreset.Id == id)
            return true;

        CharacterPreset preset = presets[index];
        if (!TryParseMotion(motion, out ECharacterMode mode) || !preset.Supports(mode))
            mode = PickMode(preset, currentPreset ? currentMode : SavedMode());
        Switch(preset, mode);
        changed = true;
        return true;
    }

    // 지금 캐릭터를 없애고 새로 만든다(c3)
    private void Switch(CharacterPreset preset, ECharacterMode mode)
    {
        string oldLabel = currentPreset ? $"{currentPreset.Id}({MotionName(currentMode)})" : null;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        if (currentObject)
        {
            // 비활성화로 OnDisable(Current 해제)을 지금 일으킨 뒤 없앤다. Destroy는 프레임 끝이라 새 캐릭터와 겹치지 않게 한다
            currentObject.SetActive(false);
            Destroy(currentObject);
        }
        Spawn(preset, mode);
        float spawnMs = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000f / System.Diagnostics.Stopwatch.Frequency;
        FileIOManager.SetLastCharacter(preset.Id);
        FileIOManager.SetLastMotion(MotionName(mode));
        StartCoroutine(LogSwitch(oldLabel, $"{preset.Id}({MotionName(mode)})", spawnMs));
    }

    // 교체 프레임(Destroy 포함)과 다음 프레임(새 캐릭터 Start 포함)의 길이를 함께 남긴다(c7)
    private IEnumerator LogSwitch(string oldLabel, string newLabel, float spawnMs)
    {
        yield return null;
        float switchFrame = Time.unscaledDeltaTime * 1000f;
        yield return null;
        float nextFrame = Time.unscaledDeltaTime * 1000f;
        Debug.Log($"[캐릭터] {oldLabel} → {newLabel} (생성 {spawnMs:F1}ms, 프레임 {switchFrame:F1}·{nextFrame:F1}ms)");
    }

    // 명세 09 s7: 공간·조정 값이 바뀌면 지금 캐릭터를 다시 놓는다
    public static void PlaceCurrent()
    {
        if (!instance || !instance.currentObject || !instance.currentPreset)
            return;
        if (SpaceManager.TryGetCharacterPose(out Vector3 position, out Quaternion rotation))
            instance.currentObject.transform.SetPositionAndRotation(position, rotation * instance.currentPreset.Model.transform.rotation);
    }

    // 명세 08 c13·c14. 값만 바꾸고 파일은 config.set 처리 뒤 SocketManager가 쓴다. save는 F10처럼 config.set 밖에서 바뀔 때
    public static bool SetRootLocked(bool locked, bool save = false)
    {
        if (!instance)
            return false;
        instance.rootLocked = locked;
        FileIOManager.SetRootLocked(locked);
        if (save)
            FileIOManager.SaveConfig();
        return true;
    }

    public static bool? RootLocked => instance ? instance.rootLocked : null;

    // 컨트롤러로 가는 log는 SocketManager의 고정 문구를 쓰고, Unity 로그에만 원인을 남긴다
    public static SocketManager.EConfigResult NoManager(string manager, string key)
    {
        Debug.LogWarning($"[설정] 씬에 {manager}가 없어 {key}를 처리하지 못합니다. MainScene에 {manager} 오브젝트를 두세요.");
        return SocketManager.EConfigResult.Invalid;
    }

    // 지금 프리셋의 받은 목록을 받은 형식 그대로 저장한다(c13). 파일은 config.set 처리 뒤 SocketManager가 쓴다
    public static void SavePresetKey(string key, JToken value)
    {
        if (instance && instance.currentPreset)
            FileIOManager.SetPresetKey(instance.currentPreset.Id, instance.game, key, value);
    }

    // 명세 08 c18·c18-1: 유효한 프리셋만, presets 순서. 동작 이름은 CharacterPreset에 모아 둔 것(c19)
    private JObject BuildCharacterList()
    {
        var characters = new JArray();
        foreach (CharacterPreset preset in presets)
        {
            if (!preset || !preset.IsValid)
                continue;
            var motions = new JArray();
            if (preset.Supports(ECharacterMode.tracking))
                motions.Add(MotionName(ECharacterMode.tracking));
            bool hasAnimator = preset.Supports(ECharacterMode.game);
            if (hasAnimator)
                motions.Add(MotionName(ECharacterMode.game));
            var sets = new JArray();
            int count = preset.WeaponCount;
            CharacterPreset.SetActionNames[] collected = preset.CollectedSets;
            if (hasAnimator && collected.Length != count)
                Debug.LogWarning($"[캐릭터] {preset.Id} 동작 이름 목록이 구성과 맞지 않음");
            for (int i = 0; i < count; i++)
            {
                // 명세 10 w13: 0번과 빈 칸은 weapon null·name "". slot이 sub인 무기는 name이 id, actions []
                string weaponId = preset.GetWeaponId(i);
                WeaponData data = i == 0 ? null : preset.Weapons[i - 1];
                var actions = new JArray();
                if (hasAnimator && preset.IsMainUsable(i) && collected.Length == count)
                {
                    foreach (CharacterPreset.ActionName n in collected[i].names)
                        actions.Add(new JObject { ["layer"] = n.layer, ["state"] = n.state });
                }
                sets.Add(new JObject
                {
                    ["set"] = i,
                    ["weapon"] = weaponId != null ? (JToken)weaponId : JValue.CreateNull(),
                    ["name"] = i == 0 ? "맨손" : weaponId ?? "",
                    ["slot"] = data ? data.Slot.ToString() : "main",
                    ["allow_sub"] = i == 0 || (data && data.AllowSub),
                    ["actions"] = actions,
                });
            }
            characters.Add(new JObject
            {
                ["id"] = preset.Id,
                ["motions"] = motions,
                ["outfits"] = new JArray(),
                ["sets"] = sets,
            });
        }
        return new JObject { ["characters"] = characters };
    }

    // 게임이 바뀌면 지금 캐릭터에 (프리셋, 새 게임)의 저장값을 넣는다(c17)
    private void SetGame(string id)
    {
        game = id;
        FileIOManager.SetLastGame(id);
        if (!currentMotion)
            return;
        LoadKeys(currentPreset, currentPreset.GetMotion(currentMode), game, out var actions, out var setKeys, out var moveKeys);
        currentMotion.SetSetKeys(setKeys);
        if (currentMode != ECharacterMode.game)
            return;
        currentMotion.SetActions(actions);
        currentMotion.SetMoveKeys(moveKeys);
    }

    // 명세 01 §3.6v: 지정한 (캐릭터, 게임) 쌍의 목록을 읽고 저장한다. 지금 캐릭터·게임·마지막 값은 바꾸지 않는다(08 c17-1·c17-2)
    private void ProcessKeys(string type, JObject data)
    {
        string id = SocketManager.AsString(data["character"]);
        int index = string.IsNullOrEmpty(id) ? -1 : IndexOf(id);
        if (index < 0)
        {
            SocketManager.Report("warn", $"[설정] {type} character 값이 잘못됨");
            return;
        }
        JToken gameToken = data["game"];
        string pairGame = SocketManager.AsString(gameToken);
        if (gameToken == null || (gameToken.Type != JTokenType.Null && string.IsNullOrEmpty(pairGame)))
        {
            SocketManager.Report("warn", $"[설정] {type} game 값이 잘못됨");
            return;
        }
        CharacterPreset preset = presets[index];
        if (!preset.Supports(ECharacterMode.game))
        {
            SocketManager.Report("warn", $"[설정] 게임 캐릭터가 아니라 {type}을 처리하지 못함");
            return;
        }

        if (type == "keys.set")
        {
            bool isCurrent = currentObject && currentPreset && currentPreset.Id == id && game == pairGame;
            GameInputMotion setTarget = isCurrent ? currentMotion : null;
            GameInputMotion motion = currentMode == ECharacterMode.game ? setTarget : null; // tracking은 set_keys만 적용(c17-2)
            bool saved = SaveKey<GameInputMotion.ActionEntry[]>(data, "action_keys", id, pairGame,
                GameInputMotion.TryParseActions, motion ? motion.SetActions : null);
            saved |= SaveKey<GameInputMotion.SetKeyEntry[]>(data, "set_keys", id, pairGame,
                GameInputMotion.TryParseSetKeys, setTarget ? setTarget.SetSetKeys : null);
            saved |= SaveKey<GameInputMotion.MoveKeyMap>(data, "move_keys", id, pairGame,
                GameInputMotion.TryParseMoveKeys, motion ? motion.SetMoveKeys : null);
            if (saved)
                FileIOManager.SaveConfig();
        }

        LoadKeys(preset, preset.GetMotion(ECharacterMode.game), pairGame, out var actions, out var setKeys, out var moveKeys);
        SocketManager.SendToController("keys.get", new JObject
        {
            ["character"] = id,
            ["game"] = pairGame != null ? (JToken)pairGame : JValue.CreateNull(),
            ["action_keys"] = GameInputMotion.ActionsToJson(actions),
            ["set_keys"] = GameInputMotion.SetKeysToJson(setKeys),
            ["move_keys"] = GameInputMotion.MoveKeysToJson(moveKeys),
        });
    }

    // 없는 키는 그대로 두고, 형식이 틀리면 그 키만 저장하지 않는다(01 3.6v-2). apply는 그 쌍이 지금 쓰는 쌍일 때만 있다
    private static bool SaveKey<T>(JObject data, string key, string presetId, string pairGame, TryParse<T> parse, System.Action<T> apply)
    {
        JToken value = data[key];
        if (value == null)
            return false;
        if (!parse(value, out T parsed))
        {
            SocketManager.Report("warn", $"[설정] {key} 값이 잘못됨");
            return false;
        }
        FileIOManager.SetPresetKey(presetId, pairGame, key, value);
        apply?.Invoke(parsed);
        return true;
    }

    private static bool HandleKeys(string type, JObject data)
    {
        if (data == null)
            SocketManager.Report("warn", $"[설정] {type}의 data가 객체가 아니라 처리하지 않음");
        else if (!instance)
            SocketManager.Report("warn", $"[설정] 씬에 {nameof(CharacterSwitcher)}가 없어 {type}을 처리하지 못합니다. MainScene에 {nameof(CharacterSwitcher)} 오브젝트를 두세요.");
        else
            instance.ProcessKeys(type, data);
        return true; // 모든 요청은 답이나 warn을 받는다(3.6v-3)
    }

    // 명세 01 §3.6u: 41의 characters.get에만 같은 type으로 답한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterMessageHandlers()
    {
        SocketManager.RegisterMessageHandler("characters.get", 41, _ =>
        {
            if (instance)
                SocketManager.SendToController("characters.get", instance.BuildCharacterList());
            return true;
        });
        SocketManager.RegisterMessageHandler("keys.get", 41, data => HandleKeys("keys.get", data));
        SocketManager.RegisterMessageHandler("keys.set", 41, data => HandleKeys("keys.set", data));
    }

    // 명세 01 §3.6n·3.6r. 바뀐 id는 저장한다(c13). 같은 config.set 안에서 먼저 처리한다(08 c5)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("character", value =>
        {
            if (!instance)
                return NoManager(nameof(CharacterSwitcher), "character");
            string id = SocketManager.AsString(value);
            if (id == null || !instance.TrySwitch(id, SocketManager.AsString(SocketManager.CurrentConfigSet?["motion"]), out bool changed))
                return SocketManager.EConfigResult.Invalid;
            return changed ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Handled;
        }, () => instance && instance.currentPreset ? (JToken)instance.currentPreset.Id : null, order: 0);
        SocketManager.RegisterConfigKey("motion", value =>
        {
            if (!instance)
                return NoManager(nameof(CharacterSwitcher), "motion");
            if (!instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 motion을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            if (!TryParseMotion(SocketManager.AsString(value), out ECharacterMode mode) || !instance.currentPreset.Supports(mode))
                return SocketManager.EConfigResult.Invalid;
            if (mode == instance.currentMode)
                return SocketManager.EConfigResult.Handled;
            instance.Switch(instance.currentPreset, mode);
            return SocketManager.EConfigResult.Applied;
        }, () => instance && instance.currentObject ? (JToken)MotionName(instance.currentMode) : null, order: 1);
        SocketManager.RegisterConfigKey("game", value =>
        {
            bool isNull = value.Type == JTokenType.Null;
            string id = isNull ? null : SocketManager.AsString(value);
            if (!instance)
                return NoManager(nameof(CharacterSwitcher), "game");
            if (!isNull && string.IsNullOrEmpty(id))
                return SocketManager.EConfigResult.Invalid;
            if (instance.game == id)
                return SocketManager.EConfigResult.Handled;
            instance.SetGame(id);
            return SocketManager.EConfigResult.Applied;
        }, () => instance && instance.game != null ? (JToken)instance.game : JValue.CreateNull(), order: 2);
        // 명세 10 w11a·w12a: id 문자열 또는 null(맨손). config.json에는 저장하지 않는다(Handled).
        // 같은 config.set의 sub_weapon이 맞으면 함께 적용하고, 없으면 보조무기 없음
        SocketManager.RegisterConfigKey("weapon", value =>
        {
            if (!instance)
                return NoManager(nameof(CharacterSwitcher), "weapon");
            if (!instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 weapon을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            if (!instance.TryParseWeapon(value, false, out int weapon))
                return SocketManager.EConfigResult.Invalid;
            int sub = 0;
            JToken subToken = SocketManager.CurrentConfigSet?["sub_weapon"];
            if (subToken != null && !instance.TryParseWeapon(subToken, true, out sub))
                sub = 0; // 틀린 sub_weapon은 sub_weapon 처리기가 알린다
            return instance.SetWeapon(weapon, sub) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!instance || !instance.currentObject)
                return null;
            string id = instance.currentPreset.GetWeaponId(instance.currentWeapon);
            return id != null ? (JToken)id : JValue.CreateNull();
        }, order: SocketManager.WeaponConfigOrder);
        SocketManager.RegisterConfigKey("sub_weapon", value =>
        {
            if (!instance)
                return NoManager(nameof(CharacterSwitcher), "sub_weapon");
            if (!instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 sub_weapon을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            JToken weaponToken = SocketManager.CurrentConfigSet?["weapon"];
            if (weaponToken != null && !instance.TryParseWeapon(weaponToken, false, out _))
                return SocketManager.EConfigResult.Handled; // weapon이 틀리면 sub_weapon도 적용하지 않는다
            if (!instance.TryParseWeapon(value, true, out int sub))
                return SocketManager.EConfigResult.Invalid;
            if (weaponToken != null)
                return SocketManager.EConfigResult.Handled; // weapon 처리기가 함께 적용했다
            return instance.SetWeapon(instance.currentWeapon, sub) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!instance || !instance.currentObject)
                return null;
            string id = instance.currentPreset.GetWeaponId(instance.currentSub);
            return id != null ? (JToken)id : JValue.CreateNull();
        }, order: SocketManager.SubWeaponConfigOrder);
    }
}
