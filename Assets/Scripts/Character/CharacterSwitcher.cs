using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 character로 화면의 캐릭터를 다른 프리셋으로 바꾸고, 캐릭터 설정을 저장한다. 명세 08 c1·c3∼c5·c7·c10∼c16, 01 §3.6n.
// 배치: 씬에 하나. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class CharacterSwitcher : MonoBehaviour
{
    private delegate bool TryParse<T>(JToken value, out T result);

    [SerializeField] private CharacterPreset[] presets = new CharacterPreset[0];
    [SerializeField] private string startCharacter; // 저장된 마지막 id가 없거나 목록에 없을 때 쓴다. 비면 목록 첫 항목
    [SerializeField] private Transform spawnPoint; // 캐릭터를 만들 부모이자 위치·회전. 비우면 이 오브젝트

    private static CharacterSwitcher instance;

    private GameObject holder; // 꺼 둔 임시 부모. 여기서 값을 넣은 뒤 spawnPoint로 옮겨야 컴포넌트가 값을 받은 채 초기화된다(c11)
    private GameObject currentObject;
    private CharacterPreset currentPreset;
    private bool rootLocked = true; // 전역 값(c14)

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
            Debug.LogWarning("[캐릭터] 사용할 수 있는 CharacterPreset(id·모델·모션 구성)이 목록에 없습니다.");
            return;
        }
        Spawn(presets[index]);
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
    private void Spawn(CharacterPreset preset)
    {
        if (!holder)
        {
            holder = new GameObject("CharacterHolder");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
        }

        GameObject obj = Instantiate(preset.Model, holder.transform);
        Configure(obj, preset);

        Transform t = obj.transform;
        t.localPosition = Vector3.zero;
        t.localRotation = preset.Model.transform.rotation; // 프리팹 자신의 방향(예: y 180°)은 spawnPoint 기준으로 유지
        t.SetParent(spawnPoint ? spawnPoint : transform, false);

        currentObject = obj;
        currentPreset = preset;
    }

    // 명세 08 c11·c13: 값은 저장값, 없으면 에셋 기본값
    private void Configure(GameObject obj, CharacterPreset preset)
    {
        MotionProfile profile = preset.Motion;

        Animator animator = obj.GetComponent<Animator>();
        if (animator && profile.Controller)
            animator.runtimeAnimatorController = profile.Controller;

        HumanoidCharacter character = obj.GetComponent<HumanoidCharacter>();
        if (character)
            character.SetMode(profile.Mode);

        HumanoidRoot root = obj.GetComponent<HumanoidRoot>();
        if (root)
            root.Configure(rootLocked);

        GameInputMotion motion = obj.GetComponent<GameInputMotion>();
        if (!motion)
        {
            if (profile.Mode == ECharacterMode.game)
                Debug.LogWarning($"[캐릭터] {preset.Id}: 게임 모션 구성인데 모델 루트에 GameInputMotion이 없어 이동·동작·구성 입력을 받지 않습니다.");
            return;
        }
        if (profile.Mode != ECharacterMode.game)
        {
            motion.enabled = false; // 대화 캐릭터는 게임 입력을 쓰지 않는다(명세 06 a6)
            return;
        }
        motion.Configure(
            profile.AnimSets,
            LoadSaved<GameInputMotion.ActionEntry[]>(preset.Id, "action_keys", GameInputMotion.TryParseActions, profile.Actions),
            LoadSaved<GameInputMotion.SetKeyEntry[]>(preset.Id, "set_keys", GameInputMotion.TryParseSetKeys, profile.SetKeys),
            LoadSaved<GameInputMotion.MoveKeyMap>(preset.Id, "move_keys", GameInputMotion.TryParseMoveKeys, profile.MoveKeys));
    }

    // 저장값이 없으면 기본값, 형식이 틀리면 그 키만 기본값(c16). 시작 때는 컨트롤러가 연결 전이라 Unity 로그만 쓴다
    private static T LoadSaved<T>(string presetId, string key, TryParse<T> parse, T fallback)
    {
        JToken saved = FileIOManager.GetPresetKey(presetId, key);
        if (saved == null)
            return fallback;
        if (parse(saved, out T result))
            return result;
        Debug.LogWarning($"[캐릭터] {presetId} 저장된 {key}를 읽지 못함");
        return fallback;
    }

    // 지금 캐릭터를 없애고 새로 만든다(c3). 같은 id면 아무것도 하지 않는다. 없는 id면 false
    private bool TrySwitch(string id, out bool changed)
    {
        changed = false;
        int index = IndexOf(id);
        if (index < 0)
            return false;
        if (currentPreset && currentPreset.Id == id)
            return true;

        string oldId = currentPreset ? currentPreset.Id : null;
        if (currentObject)
        {
            // 비활성화로 OnDisable(Current 해제)을 지금 일으킨 뒤 없앤다. Destroy는 프레임 끝이라 새 캐릭터와 겹치지 않게 한다
            currentObject.SetActive(false);
            Destroy(currentObject);
        }
        Spawn(presets[index]);
        FileIOManager.SetLastCharacter(id);
        changed = true;
        Debug.Log($"[캐릭터] {oldId} → {id}");
        return true;
    }

    // 명세 08 c13·c14. 값만 바꾸고 파일은 config.set 처리 뒤 SocketManager가 쓴다. save는 F10처럼 config.set 밖에서 바뀔 때
    public static void SetRootLocked(bool locked, bool save = false)
    {
        if (!instance)
            return;
        instance.rootLocked = locked;
        FileIOManager.SetRootLocked(locked);
        if (save)
            FileIOManager.SaveConfig();
    }

    // 지금 프리셋의 받은 목록을 받은 형식 그대로 저장한다(c13). 파일은 config.set 처리 뒤 SocketManager가 쓴다
    public static void SavePresetKey(string key, JToken value)
    {
        if (instance && instance.currentPreset)
            FileIOManager.SetPresetKey(instance.currentPreset.Id, key, value);
    }

    // 명세 01 §3.6n·3.6r. 바뀐 id는 저장한다(c13). 같은 config.set 안에서 먼저 처리한다(08 c5)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("character", value =>
        {
            string id = SocketManager.AsString(value);
            if (id == null || !instance || !instance.TrySwitch(id, out bool changed))
                return SocketManager.EConfigResult.Invalid;
            return changed ? SocketManager.EConfigResult.Applied : SocketManager.EConfigResult.Handled;
        }, () => instance && instance.currentPreset ? (JToken)instance.currentPreset.Id : null, first: true);
    }
}
