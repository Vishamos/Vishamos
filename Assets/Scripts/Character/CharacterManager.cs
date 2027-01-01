using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 character·motion·outfit으로 화면의 캐릭터·움직임·의상을 바꾸고, 캐릭터 설정을 저장한다. 명세 08 c1·c3∼c7·c10∼c20, 01 §3.6n·3.6q·3.6t·3.6u·3.6x.
// 배치: 씬에 하나. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class CharacterManager : SingletonMonoBehaviour<CharacterManager>
{
    private delegate bool TryParse<T>(JToken value, out T result);

    [Tooltip("컨트롤러가 고를 수 있는 캐릭터. id·기본 모델이 비었거나 쓸 수 있는 의상·움직임이 하나도 없는 프리셋은 목록에서 빠진다(characters.get에도 안 나옴)")]
    [SerializeField] private CharacterPreset[] presets = new CharacterPreset[0];
    [Tooltip("처음 띄울 캐릭터의 프리셋 id(컨트롤러 character 값과 같은 문자열). 저장된 마지막 캐릭터가 있으면 그것이 먼저. 비면 목록 첫 항목")]
    [SerializeField] private string startCharacter;
    [SerializeField] private Transform spawnPoint; // 캐릭터를 만들 부모이자 위치·회전. 비우면 이 오브젝트
    [Tooltip("옷 뼈대의 Hips·Head 위치가 기본 모델과 이만큼(m) 넘게 다르면 Unity 로그 warn(명세 08 c6d)")]
    [SerializeField] private float restPoseTolerance = 0.001f;

    private GameObject holder; // 꺼 둔 임시 부모. 여기서 값을 넣은 뒤 spawnPoint로 옮겨야 컴포넌트가 값을 받은 채 초기화된다(c11)
    private GameObject currentObject;
    private float? headHeight;
    private CharacterPreset currentPreset;
    private CharacterPreset.Outfit currentOutfit;
    private ECharacterMode currentMode; // 지금 움직임(c20)
    private bool rootLocked = true; // 전역 값(c14)
    private string game; // 전역 값(c17). null이면 게임 지정 없음
    private int currentWeapon; // 지금 캐릭터의 주무기 번호(명세 10 w5). 캐릭터를 만들 때 0(w12). 구성 키·weapon 키 모두 SetWeapon을 거친다
    private int currentSub; // 보조무기 번호. 0 = 없음. allowSub가 꺼진 주무기에서는 항상 0(w28a)
    private bool hasPose; // 구성 키가 자세를 정함(명세 06 a48-5). false면 주무기의 기본 자세
    private string currentPose; // null = 자세 없음
    private GameInputMotion currentMotion;
    private WeaponSockets currentSockets;
    private WeaponFunctionInput currentFuncInput;
    private CharacterColor currentColor;
    private EyeTextureSet currentEye;
    private bool socketWarned;
    private CharacterPhoto photo;

    public static int CurrentWeapon => Instance ? Instance.currentWeapon : 0;
    public static string CurrentPoseState => Instance ? Instance.PoseState : null;
    private string PoseState => hasPose ? currentPose : currentPreset ? currentPreset.GetPoseState(currentWeapon) : null;
    public static CharacterColor CurrentColor => Instance ? Instance.currentColor : null;
    public static EyeTextureSet CurrentEye => Instance ? Instance.currentEye : null;
    public static bool HasCharacter => Instance && Instance.currentObject;
    public static GameObject CurrentObject => Instance ? Instance.currentObject : null;
    public static float? HeadHeight => Instance ? Instance.headHeight : null; // 캐릭터 루트에서 머리 뼈까지(m). Humanoid가 아니면 null
    public static CharacterPreset CurrentPreset => Instance ? Instance.currentPreset : null;
    public static CharacterPreset.Outfit CurrentOutfit => Instance ? Instance.currentOutfit : null;

    // 명세 16. 인스펙터 값을 바꿔 두려고 미리 붙였으면 그것을 쓴다
    public static CharacterPhoto Photo
    {
        get
        {
            if (Instance && !Instance.photo && !Instance.TryGetComponent(out Instance.photo))
                Instance.photo = Instance.gameObject.AddComponent<CharacterPhoto>();
            return Instance ? Instance.photo : null;
        }
    }

    protected override void OnStart()
    {
        _ = Photo; // 명세 16 ph20: 컨텍스트 메뉴를 쓸 수 있게 시작할 때 붙인다
        rootLocked = FileIOManager.SavedRootLocked ?? true;
        game = FileIOManager.LastGame;
        if (currentObject)
            return; // Start 전에 config.set character로 이미 만들었다
        WarnDuplicateIds();
        foreach (CharacterPreset preset in presets)
            if (preset)
            {
                preset.WarnMotionMode();
                preset.WarnDuplicateOutfits();
                preset.WarnDuplicateEyes();
            }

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
            Debug.LogWarning("[캐릭터] 사용할 수 있는 CharacterPreset(id, 기본 모델, 의상·움직임 하나 이상)이 목록에 없습니다.");
            return;
        }
        Spawn(presets[index], PickOutfit(presets[index], null), PickMode(presets[index], SavedMode()));
        EnterStartState();
    }

    private void EnterStartState()
    {
        if (currentMotion)
            currentMotion.EnterStartState();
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

    // 요청한 의상 → 지금 의상과 같은 id → 저장값 → 첫 항목(c6b)
    private CharacterPreset.Outfit PickOutfit(CharacterPreset preset, string wanted)
    {
        return preset.FindOutfit(wanted)
            ?? preset.FindOutfit(currentOutfit?.Id)
            ?? preset.FindOutfit(FileIOManager.GetOutfit(preset.Id))
            ?? preset.FirstOutfit();
    }

    private static string RequestedOutfit() => SocketManager.AsString(SocketManager.CurrentConfigSet?["outfit"]);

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

    // 명세 17 k6: 애니메이터·트래킹이 움직이기 전의 기본 자세에서 한 번 잰다
    private static float? MeasureHeadHeight(GameObject obj)
    {
        Animator animator = obj.GetComponentInChildren<Animator>();
        Transform head = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        return head ? head.position.y - obj.transform.position.y : null;
    }

    // 컴포넌트가 초기화되기 전(꺼 둔 부모 아래)에 옷을 붙이고(c6c∼c6e) 에셋·저장값을 넣은 뒤 spawnPoint 아래로 옮겨 켠다(c3·c11)
    private void Spawn(CharacterPreset preset, CharacterPreset.Outfit outfit, ECharacterMode mode)
    {
        if (!holder)
        {
            holder = new GameObject("CharacterHolder");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
        }

        GameObject obj = Instantiate(preset.Model, holder.transform);
        Dictionary<Material, Material> maskInstances = OutfitAttacher.Attach(obj, preset.Id, outfit, restPoseTolerance);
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
        currentOutfit = outfit;
        currentMode = mode;
        currentWeapon = 0;
        currentSub = 0;
        hasPose = false;
        currentPose = null;
        currentMotion = obj.GetComponent<GameInputMotion>();
        currentSockets = obj.GetComponent<WeaponSockets>();
        currentFuncInput = obj.GetComponent<WeaponFunctionInput>();
        currentColor = CharacterColor.Attach(obj, preset.Id, outfit, maskInstances); // 명세 11 k10: 무기가 붙기 전에 툰 머티리얼 슬롯을 모은다
        currentEye = EyeTextureSet.Attach(obj, preset);
        socketWarned = false;
        headHeight = MeasureHeadHeight(obj);
        BroadcastCamera.OnCharacterPlaced();
    }

    // 명세 10 w5·w7a·w9·w14: 주무기·보조무기 번호로 바꾼다(구성 키·컨트롤러 weapon·sub_weapon 키 공용). 쓸 수 없으면 false, 둘 다 같으면 아무것도 하지 않는다.
    // Controller는 game 캐릭터만 주무기가 바뀔 때 바꾸고, 손의 오브젝트는 모든 캐릭터가 달라진 손만 바꾼다
    public static bool SetCurrentWeapon(int weapon, int sub, bool withPose, string pose)
    {
        return Instance && Instance.SetWeapon(weapon, sub, withPose, pose);
    }

    // 무기는 그대로 두고 자세만 바꾼다(명세 06 a51-5)
    public static void SetCurrentPose(string pose)
    {
        if (Instance)
            Instance.SetWeapon(Instance.currentWeapon, Instance.currentSub, true, pose);
    }

    // withPose가 false면 주무기의 기본 자세를 쓴다(명세 06 a48-5)
    private bool SetWeapon(int weapon, int sub, bool withPose = false, string pose = null)
    {
        if (!currentObject || !currentPreset)
            return false;
        if (!currentPreset.IsMainUsable(weapon) || !currentPreset.IsSubUsable(sub))
            return false;
        WeaponData mainData = weapon == 0 ? null : currentPreset.Weapons[weapon - 1];
        if (mainData && !mainData.AllowSub)
            sub = 0; // w28a: 경고 없이 보조무기 없음
        string oldPose = PoseState;
        hasPose = withPose;
        currentPose = pose;
        if (weapon == currentWeapon && sub == currentSub)
        {
            if (PoseState != oldPose && currentMode == ECharacterMode.game && currentMotion)
                currentMotion.ApplyPose();
            return true;
        }

        Debug.Log($"[모션] 구성 {Describe(currentWeapon, currentSub)} → {Describe(weapon, sub)}"); // 명세 06 a20: 컨트롤러 log로는 보내지 않음
        bool mainChanged = weapon != currentWeapon;
        // 명세 15 x10: 자세가 끊기는 때는 손이 아니라 몸 전체에 연출을 건다
        bool wholeBody = mainChanged && currentMode == ECharacterMode.game && currentMotion && currentMotion.ChangesController(weapon);
        if (wholeBody)
            TransitionManager.Begin(ETransitionPart.character, currentObject, ETransitionKind.weapon);
        currentWeapon = weapon;
        currentSub = sub;
        if (currentMode == ECharacterMode.game && currentMotion)
        {
            if (mainChanged) currentMotion.ApplyController(weapon);
            else currentMotion.ApplyPose();
        }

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
        if (wholeBody)
            TransitionManager.End(ETransitionPart.character, currentObject);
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

    // 명세 08 c11·c13: 키 목록은 저장값, 없으면 빈 목록
    private void Configure(GameObject obj, CharacterPreset preset, ECharacterMode mode)
    {
        MotionProfile profile = preset.GetMotion(mode);

        Animator animator = obj.GetComponent<Animator>();
        if (animator && profile.Controller)
            animator.runtimeAnimatorController = profile.Controller;

        preset.WarnDuplicateWeapons();

        // 명세 10 w44·w45: 무기 기능 키는 두 움직임 모두에서 쓰고 (프리셋, 게임)별 저장값(없으면 빈 목록)으로 시작한다
        obj.AddComponent<WeaponFunctionInput>().Configure(obj.GetComponent<WeaponSockets>(), LoadFuncKeys(preset, game));

        HumanoidCharacter character = obj.GetComponent<HumanoidCharacter>();
        if (character)
            character.SetMotion(profile);

        HumanoidRoot root = obj.GetComponent<HumanoidRoot>();
        if (root)
            root.Configure(rootLocked);

        GameInputMotion motion = obj.GetComponent<GameInputMotion>();
        if (!motion)
        {
            Debug.LogWarning($"[캐릭터] {preset.Id}: 모델 루트에 GameInputMotion이 없어 게임 입력(이동·동작·구성 키)을 받지 않습니다.");
            return;
        }
        LoadKeys(preset, game, out var actions, out var setKeys, out var moveKeys);
        // 상태는 animator에서만 쓴다(명세 06 a51)
        motion.Configure(preset, mode, actions, setKeys, moveKeys,
            mode == ECharacterMode.game ? LoadStates(preset, game) : new GameInputKeys.StateEntry[0]);
    }

    private WeaponFunctionInput.Entry[] LoadFuncKeys(CharacterPreset preset, string game)
    {
        return LoadSaved<WeaponFunctionInput.Entry[]>(preset.Id, game, "weapon_func_keys", WeaponFunctionInput.TryParse, new WeaponFunctionInput.Entry[0]);
    }

    private GameInputKeys.StateEntry[] LoadStates(CharacterPreset preset, string game)
    {
        return LoadSaved<GameInputKeys.StateEntry[]>(preset.Id, game, "states", GameInputKeys.TryParseStates, new GameInputKeys.StateEntry[0]);
    }

    // (프리셋, 게임)의 키 목록 3종. 저장값이 없으면 빈 목록(c17)
    private void LoadKeys(CharacterPreset preset, string game, out GameInputKeys.ActionEntry[] actions,
        out GameInputKeys.SetKeyEntry[] setKeys, out GameInputKeys.MoveKeyMap moveKeys)
    {
        actions = LoadSaved<GameInputKeys.ActionEntry[]>(preset.Id, game, "action_keys", GameInputKeys.TryParseActions, new GameInputKeys.ActionEntry[0]);
        setKeys = LoadSaved<GameInputKeys.SetKeyEntry[]>(preset.Id, game, "set_keys", GameInputKeys.TryParseSetKeys, new GameInputKeys.SetKeyEntry[0]);
        moveKeys = LoadSaved<GameInputKeys.MoveKeyMap>(preset.Id, game, "move_keys", GameInputKeys.TryParseMoveKeys,
            new GameInputKeys.MoveKeyMap { forward = new int[0], back = new int[0], left = new int[0], right = new int[0] });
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
        Switch(preset, PickOutfit(preset, RequestedOutfit()), mode);
        EnterStartState();
        changed = true;
        return true;
    }

    // 지금 캐릭터를 없애고 새로 만든다(c3)
    private void Switch(CharacterPreset preset, CharacterPreset.Outfit outfit, ECharacterMode mode)
    {
        string oldLabel = currentPreset ? CurrentLabel() : null;
        TransitionManager.Begin(ETransitionPart.character, currentObject);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        if (currentObject)
        {
            SpaceManager.ReleaseInteraction("캐릭터가 바뀌어"); // 명세 09 i14
            // 비활성화로 OnDisable(Current 해제)을 지금 일으킨 뒤 없앤다. Destroy는 프레임 끝이라 새 캐릭터와 겹치지 않게 한다
            currentObject.SetActive(false);
            Destroy(currentObject);
        }
        Spawn(preset, outfit, mode);
        float spawnMs = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000f / System.Diagnostics.Stopwatch.Frequency;
        TransitionManager.End(ETransitionPart.character, currentObject);
        FileIOManager.SetLastCharacter(preset.Id);
        FileIOManager.SetLastMotion(MotionName(mode));
        FileIOManager.SetOutfit(preset.Id, outfit.Id);
        StartCoroutine(LogSwitch(oldLabel, CurrentLabel(), spawnMs));
    }

    private string CurrentLabel() => $"{currentPreset.Id}/{currentOutfit.Id}({MotionName(currentMode)})";

    // 의상만 바꾸면 무기와 상태를 유지한다(c6a, 명세 06 a51-2)
    private void SwitchOutfit(CharacterPreset.Outfit outfit)
    {
        int weapon = currentWeapon;
        int sub = currentSub;
        bool withPose = hasPose;
        string pose = currentPose;
        string stateId = currentMotion ? currentMotion.StateId : null;
        bool stateEntered = currentMotion && currentMotion.StateEntered;
        TransitionManager.Begin(ETransitionPart.character, currentObject); // 다시 붙이는 무기까지 한 번에
        Switch(currentPreset, outfit, currentMode);
        if (currentMotion && stateId != null)
            currentMotion.RestoreState(stateId, stateEntered);
        SetWeapon(weapon, sub, withPose, pose);
        TransitionManager.End(ETransitionPart.character, currentObject);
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

    // 명세 09 s7: 공간·조정 값이 바뀌면 지금 캐릭터를 다시 놓는다. 자세를 고정한 쪽이 위치도 정하는 동안은 두고 해제할 때 놓는다(i12)
    public static void PlaceCurrent()
    {
        if (!Instance || !Instance.currentObject || !Instance.currentPreset)
            return;
        if (HumanoidCharacter.Current && HumanoidCharacter.Current.IsPoseHeld)
            return;
        if (SpaceManager.TryGetCharacterPose(out Vector3 position, out Quaternion rotation))
        {
            Instance.currentObject.transform.SetPositionAndRotation(position, rotation * Instance.currentPreset.Model.transform.rotation);
            BroadcastCamera.OnCharacterPlaced();
        }
    }

    // 명세 08 c13·c14. 값만 바꾸고 파일은 config.set 처리 뒤 SocketManager가 쓴다. save는 F10처럼 config.set 밖에서 바뀔 때
    public static bool SetRootLocked(bool locked, bool save = false)
    {
        if (!Instance)
            return false;
        Instance.rootLocked = locked;
        FileIOManager.SetRootLocked(locked);
        if (save)
            FileIOManager.SaveConfig();
        return true;
    }

    public static bool? RootLocked => Instance ? Instance.rootLocked : null;

    // 컨트롤러로 가는 log는 SocketManager의 고정 문구를 쓰고, Unity 로그에만 원인을 남긴다
    public static SocketManager.EConfigResult NoManager(string manager, string key)
    {
        Debug.LogWarning($"[설정] 씬에 {manager}가 없어 {key}를 처리하지 못합니다. MainScene에 {manager} 오브젝트를 두세요.");
        return SocketManager.EConfigResult.Invalid;
    }

    // 지금 프리셋의 받은 목록을 받은 형식 그대로 저장한다(c13). 파일은 config.set 처리 뒤 SocketManager가 쓴다
    public static void SavePresetKey(string key, JToken value)
    {
        if (Instance && Instance.currentPreset)
            FileIOManager.SetPresetKey(Instance.currentPreset.Id, Instance.game, key, value);
    }

    // 명세 08 c18·c18-1: 유효한 프리셋만, presets 순서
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
            if (preset.Supports(ECharacterMode.game))
                motions.Add(MotionName(ECharacterMode.game));
            var sets = new JArray();
            int count = preset.WeaponCount;
            for (int i = 0; i < count; i++)
            {
                // 명세 10 w13: 0번과 빈 칸은 weapon null·name "". slot이 sub인 무기는 name이 id
                string weaponId = preset.GetWeaponId(i);
                WeaponData data = i == 0 ? null : preset.Weapons[i - 1];
                sets.Add(new JObject
                {
                    ["set"] = i,
                    ["weapon"] = weaponId != null ? (JToken)weaponId : JValue.CreateNull(),
                    ["name"] = i == 0 ? "맨손" : weaponId ?? "",
                    ["slot"] = data ? data.Slot.ToString() : "main",
                    ["allow_sub"] = i == 0 || (data && data.AllowSub),
                });
            }
            var outfits = new JArray();
            var colors = new JObject();
            foreach (CharacterPreset.Outfit outfit in preset.Outfits)
                if (preset.FindOutfit(outfit.Id) == outfit)
                {
                    outfits.Add(outfit.Id);
                    var colorNames = new JArray();
                    foreach (string colorName in outfit.ColorNames())
                        colorNames.Add(colorName);
                    colors[outfit.Id] = colorNames;
                }
            var eyes = new JArray();
            foreach (string eyeId in preset.EyeIds())
                eyes.Add(eyeId);
            characters.Add(new JObject
            {
                ["id"] = preset.Id,
                ["motions"] = motions,
                ["outfits"] = outfits,
                ["colors"] = colors,
                ["eyes"] = eyes,
                ["sets"] = sets,
            });
        }
        return new JObject { ["characters"] = characters };
    }

    // 명세 08 c18-1·c18-2. 동작 이름은 CharacterPreset에 모아 둔 것(c19)
    private JObject BuildActionList(string id, int set)
    {
        int index = IndexOf(id);
        CharacterPreset preset = index >= 0 ? presets[index] : null;
        var actions = new JArray();
        if (!preset || set < 0 || set >= preset.WeaponCount)
        {
            SocketManager.Report("warn", "[캐릭터] actions.get의 캐릭터나 구성 번호가 없음");
        }
        else if (preset.Supports(ECharacterMode.game))
        {
            CharacterPreset.SetActionNames[] collected = preset.CollectedSets;
            if (collected.Length != preset.WeaponCount)
                Debug.LogWarning($"[캐릭터] {preset.Id} 동작 이름 목록이 구성과 맞지 않음");
            else if (preset.IsMainUsable(set))
            {
                foreach (CharacterPreset.ActionName n in collected[set].names)
                    actions.Add(new JObject { ["layer"] = n.layer, ["state"] = n.state });
            }
        }
        return new JObject { ["character"] = id, ["set"] = set, ["actions"] = actions };
    }

    // 게임이 바뀌면 지금 캐릭터에 (프리셋, 새 게임)의 저장값을 넣는다(c17)
    private void SetGame(string id)
    {
        game = id;
        FileIOManager.SetLastGame(id);
        if (currentFuncInput)
            currentFuncInput.SetEntries(LoadFuncKeys(currentPreset, game));
        if (!currentMotion)
            return;
        LoadKeys(currentPreset, game, out var actions, out var setKeys, out var moveKeys);
        currentMotion.SetSetKeys(setKeys);
        if (currentMode != ECharacterMode.game)
            return;
        currentMotion.SetActions(actions);
        currentMotion.SetMoveKeys(moveKeys);
        currentMotion.SetStates(LoadStates(currentPreset, game), true); // 명세 06 a51-2
    }

    // 명세 01 §3.6u: 41의 characters.get에만 같은 type으로 답한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterMessageHandlers()
    {
        SocketManager.RegisterMessageHandler("characters.get", 41, _ =>
        {
            if (Instance)
                SocketManager.SendToController("characters.get", Instance.BuildCharacterList());
            return true;
        });
        // 명세 01 §3.6u-1
        SocketManager.RegisterMessageHandler("actions.get", 41, data =>
        {
            string id = SocketManager.AsString(data?["character"]);
            if (id == null || !SocketManager.TryGetInt(data, "set", out int set))
                return false;
            if (Instance)
                SocketManager.SendToController("actions.get", Instance.BuildActionList(id, set));
            return true;
        });
    }

    // 명세 01 §3.6n·3.6r. 바뀐 id는 저장한다(c13). 같은 config.set 안에서 먼저 처리한다(08 c5)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("character", value =>
        {
            if (!Instance)
                return NoManager(nameof(CharacterManager), "character");
            string id = SocketManager.AsString(value);
            if (id == null || !Instance.TrySwitch(id, SocketManager.AsString(SocketManager.CurrentConfigSet?["motion"]), out bool changed))
                return SocketManager.EConfigResult.Invalid;
            return changed ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Handled;
        }, () => Instance && Instance.currentPreset ? (JToken)Instance.currentPreset.Id : null, order: 0);
        SocketManager.RegisterConfigKey("motion", value =>
        {
            if (!Instance)
                return NoManager(nameof(CharacterManager), "motion");
            if (!Instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 motion을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            if (!TryParseMotion(SocketManager.AsString(value), out ECharacterMode mode) || !Instance.currentPreset.Supports(mode))
                return SocketManager.EConfigResult.Invalid;
            if (mode == Instance.currentMode)
                return SocketManager.EConfigResult.Handled;
            Instance.Switch(Instance.currentPreset, Instance.PickOutfit(Instance.currentPreset, RequestedOutfit()), mode);
            Instance.EnterStartState();
            return SocketManager.EConfigResult.Applied;
        }, () => Instance && Instance.currentObject ? (JToken)MotionName(Instance.currentMode) : null, order: 1);
        SocketManager.RegisterConfigKey("game", value =>
        {
            bool isNull = value.Type == JTokenType.Null;
            string id = isNull ? null : SocketManager.AsString(value);
            if (!Instance)
                return NoManager(nameof(CharacterManager), "game");
            if (!isNull && string.IsNullOrEmpty(id))
                return SocketManager.EConfigResult.Invalid;
            if (Instance.game == id)
                return SocketManager.EConfigResult.Handled;
            Instance.SetGame(id);
            return SocketManager.EConfigResult.Applied;
        }, () => Instance && Instance.game != null ? (JToken)Instance.game : JValue.CreateNull(), order: 2);
        // character·motion이 같은 config.set의 outfit을 이미 적용했으면 여기서는 같은 의상이라 아무것도 하지 않는다(c6b)
        SocketManager.RegisterConfigKey("outfit", value =>
        {
            if (!Instance)
                return NoManager(nameof(CharacterManager), "outfit");
            if (!Instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 outfit을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            CharacterPreset.Outfit outfit = Instance.currentPreset.FindOutfit(SocketManager.AsString(value));
            if (outfit == null)
                return SocketManager.EConfigResult.Invalid;
            if (outfit == Instance.currentOutfit)
                return SocketManager.EConfigResult.Handled;
            Instance.SwitchOutfit(outfit);
            return SocketManager.EConfigResult.Applied;
        }, () => Instance && Instance.currentObject ? (JToken)Instance.currentOutfit.Id : null, order: 2);
        // 명세 10 w11a·w12a: id 문자열 또는 null(맨손). config.json에는 저장하지 않는다(Handled).
        // 같은 config.set의 sub_weapon이 맞으면 함께 적용하고, 없으면 보조무기 없음
        SocketManager.RegisterConfigKey("weapon", value =>
        {
            if (!Instance)
                return NoManager(nameof(CharacterManager), "weapon");
            if (!Instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 weapon을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            if (!Instance.TryParseWeapon(value, false, out int weapon))
                return SocketManager.EConfigResult.Invalid;
            int sub = 0;
            JToken subToken = SocketManager.CurrentConfigSet?["sub_weapon"];
            if (subToken != null && !Instance.TryParseWeapon(subToken, true, out sub))
                sub = 0; // 틀린 sub_weapon은 sub_weapon 처리기가 알린다
            return Instance.SetWeapon(weapon, sub) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!Instance || !Instance.currentObject)
                return null;
            string id = Instance.currentPreset.GetWeaponId(Instance.currentWeapon);
            return id != null ? (JToken)id : JValue.CreateNull();
        }, order: SocketManager.WeaponConfigOrder);
        SocketManager.RegisterConfigKey("sub_weapon", value =>
        {
            if (!Instance)
                return NoManager(nameof(CharacterManager), "sub_weapon");
            if (!Instance.currentObject)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 sub_weapon을 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            JToken weaponToken = SocketManager.CurrentConfigSet?["weapon"];
            if (weaponToken != null && !Instance.TryParseWeapon(weaponToken, false, out _))
                return SocketManager.EConfigResult.Handled; // weapon이 틀리면 sub_weapon도 적용하지 않는다
            if (!Instance.TryParseWeapon(value, true, out int sub))
                return SocketManager.EConfigResult.Invalid;
            if (weaponToken != null)
                return SocketManager.EConfigResult.Handled; // weapon 처리기가 함께 적용했다
            return Instance.SetWeapon(Instance.currentWeapon, sub, Instance.hasPose, Instance.currentPose) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!Instance || !Instance.currentObject)
                return null;
            string id = Instance.currentPreset.GetWeaponId(Instance.currentSub);
            return id != null ? (JToken)id : JValue.CreateNull();
        }, order: SocketManager.SubWeaponConfigOrder);
    }
}
