using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 게임 입력(GameInputReceiver)을 Animator 파라미터 Direction·Speed로 넣고, 에임은 뼈를 직접 돌린다. 명세 06 a9∼a13·a30.
// 모드와 관계없이 매 프레임 넣고, 효과는 레이어 가중치가 정한다. HumanoidCharacter와 독립.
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
    [SerializeField] private int keyForward = 87;  // W
    [SerializeField] private int keyLeft = 65;     // A
    [SerializeField] private int keyBack = 83;     // S
    [SerializeField] private int keyRight = 68;    // D
    [SerializeField] [Min(0f)] private float moveSmoothTime = 0.15f; // 목표까지 따라가는 시간 상수(초). 0이면 즉시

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
    [SerializeField] private ActionEntry[] actions = new ActionEntry[0]; // 컨트롤러가 action_keys를 보내면 그것으로 바뀐다

    [Header("구성 교체 (a35·a36)")]
    [SerializeField] private AnimatorOverrideController[] animSets = new AnimatorOverrideController[0]; // 구성 번호 1 이상 = 목록 순서. 0은 기본 Controller
    [SerializeField] private SetKeyEntry[] setKeys = new SetKeyEntry[0]; // 컨트롤러가 set_keys를 보내면 그것으로 바뀐다

    public enum EActionInput { key, mouse }
    public enum EActionType { once, hold }

    [System.Serializable]
    public struct ActionEntry
    {
        public EActionInput input;
        public int code; // key 0∼255, mouse 1∼5
        public string layer;
        public string state;
        public EActionType type;
    }

    [System.Serializable]
    public struct SetKeyEntry
    {
        public EActionInput input;
        public int code; // key 0∼255, mouse 1∼5
        public int set;  // 0 이상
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

    private ActionEntry[] actionList;
    private int[] actionLayer; // 항목별 레이어 번호. -1이면 이름이 없어 쓰지 않는 항목
    private int[] actionHash;
    private int[] activeEntry; // 레이어별 진행 중인 항목. -1이면 없음
    private int[] returnHash;  // 레이어별 되돌아갈 상태
    private int[] startFrame;  // 레이어별 동작 시작 프레임(전환이 시작되기 전 프레임은 끝남 판정에서 제외)
    private float[] weightTarget;
    private bool[] weightDriven;

    private SetKeyEntry[] setKeyList;
    private bool[] setKeyValid;
    private AnimatorOverrideController runtimeController; // Animator에 계속 붙여 두고 클립 대응만 바꾼다(a36)
    private readonly List<KeyValuePair<AnimationClip, AnimationClip>> overrideBuffer = new List<KeyValuePair<AnimationClip, AnimationClip>>();
    private int currentSet;
    private int pendingSet = -1; // 동작이 끝나기를 기다리는 교체

    public ActionEntry[] Actions => actionList ?? actions;
    public SetKeyEntry[] SetKeyEntries => setKeyList ?? setKeys;

    private static GameInputMotion current; // game 캐릭터가 있을 때만. 명세 01 §3.6p

    private void OnEnable()
    {
        current = this;
    }

    private void OnDisable()
    {
        if (current == this)
            current = null;
    }

    // 명세 01 §3.6p·3.6r. 저장하지 않는다(3.6l)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("action_keys", value =>
        {
            if (!TryParseActions(value, out ActionEntry[] list))
                return SocketManager.EConfigResult.Invalid;
            if (HasCurrent("action_keys"))
                current.SetActions(list);
            return SocketManager.EConfigResult.Handled;
        }, () => current ? ActionsToJson(current.Actions) : null);
        SocketManager.RegisterConfigKey("set_keys", value =>
        {
            if (!TryParseSetKeys(value, out SetKeyEntry[] list))
                return SocketManager.EConfigResult.Invalid;
            if (HasCurrent("set_keys"))
                current.SetSetKeys(list);
            return SocketManager.EConfigResult.Handled;
        }, () => current ? SetKeysToJson(current.SetKeyEntries) : null);
    }

    // 캐릭터가 아예 없으면 규약 문장, 대화 캐릭터라 GameInputMotion이 없으면 게임 캐릭터 문장
    private static bool HasCurrent(string key)
    {
        if (!HumanoidCharacter.HasCurrent(key))
            return false;
        if (current)
            return true;
        SocketManager.Report("warn", $"[설정] 게임 캐릭터가 없어 {key}를 처리하지 못함");
        return false;
    }

    // 3.6p: 항목 하나라도 틀리면 목록 전체를 적용하지 않는다
    private static bool TryParseActions(JToken value, out ActionEntry[] actions)
    {
        actions = null;
        if (value is not JArray array)
            return false;

        var list = new ActionEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!TryParseInput(item, out EActionInput inputKind, out int c))
                return false;
            string type = SocketManager.AsString(item["type"]);
            string layer = SocketManager.AsString(item["layer"]);
            string state = SocketManager.AsString(item["state"]);
            if (layer == null || state == null)
                return false;

            ActionEntry e = default;
            e.input = inputKind;
            if (type == "once") e.type = EActionType.once;
            else if (type == "hold") e.type = EActionType.hold;
            else return false;
            e.code = c;
            e.layer = layer;
            e.state = state;
            list[i] = e;
        }
        actions = list;
        return true;
    }

    // 3.6p: set_keys. 항목 하나라도 틀리면 목록 전체를 적용하지 않는다
    private static bool TryParseSetKeys(JToken value, out SetKeyEntry[] setKeys)
    {
        setKeys = null;
        if (value is not JArray array)
            return false;

        var list = new SetKeyEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!TryParseInput(item, out EActionInput inputKind, out int c))
                return false;
            if (!SocketManager.TryGetLong(item["set"], out long set) || set < 0 || set > int.MaxValue)
                return false;
            list[i] = new SetKeyEntry { input = inputKind, code = c, set = (int)set };
        }
        setKeys = list;
        return true;
    }

    // 3.6p: input·code 검사(key 0∼255, mouse 1∼5)
    private static bool TryParseInput(JObject item, out EActionInput input, out int code)
    {
        input = default;
        code = 0;
        if (!SocketManager.TryGetLong(item["code"], out long raw) || raw < 0 || raw > 255)
            return false;
        code = (int)raw;
        string kind = SocketManager.AsString(item["input"]);
        if (kind == "key")
            input = EActionInput.key;
        else if (kind == "mouse" && code >= 1 && code <= 5)
            input = EActionInput.mouse;
        else
            return false;
        return true;
    }

    private static JArray ActionsToJson(ActionEntry[] entries)
    {
        var array = new JArray();
        foreach (ActionEntry e in entries)
        {
            array.Add(new JObject
            {
                ["input"] = e.input.ToString(),
                ["code"] = e.code,
                ["layer"] = e.layer,
                ["state"] = e.state,
                ["type"] = e.type.ToString(),
            });
        }
        return array;
    }

    private static JArray SetKeysToJson(SetKeyEntry[] entries)
    {
        var array = new JArray();
        foreach (SetKeyEntry e in entries)
        {
            array.Add(new JObject
            {
                ["input"] = e.input.ToString(),
                ["code"] = e.code,
                ["set"] = e.set,
            });
        }
        return array;
    }

    private void Start()
    {
        animator = GetComponent<Animator>();
        aimTransforms = new Transform[aimBones.Length];
        for (int i = 0; i < aimBones.Length; i++)
            aimTransforms[i] = animator.GetBoneTransform(aimBones[i].bone); // 모델에 없으면 null이라 건너뜀
        if (!animator.runtimeAnimatorController)
        {
            Debug.LogWarning("[모션] Animator Controller가 비어 있어 게임 입력 파라미터를 넣지 않습니다.");
            return;
        }

        if (animSets.Length > 0)
        {
            runtimeController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            animator.runtimeAnimatorController = runtimeController;
        }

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
        actionList ??= actions;
        ResolveActions();
        setKeyList ??= setKeys;
        ResolveSetKeys();
    }

    // 명세 06 a36: 받은 목록으로 바꾼다
    public void SetSetKeys(SetKeyEntry[] list)
    {
        setKeyList = list;
        ResolveSetKeys();
    }

    // 명세 06 a36: animSets에 없는 번호는 경고하고 그 항목만 쓰지 않는다
    private void ResolveSetKeys()
    {
        if (activeEntry == null) return;

        setKeyValid = new bool[setKeyList.Length];
        for (int i = 0; i < setKeyList.Length; i++)
        {
            int set = setKeyList[i].set;
            setKeyValid[i] = set == 0 || (set <= animSets.Length && animSets[set - 1]);
            if (!setKeyValid[i])
                SocketManager.Report("warn", $"[모션] 구성 {set}: animSets에 없는 번호라 이 구성 키는 쓰지 않습니다. 번호를 확인하세요.");
        }
    }

    private void ApplySet(int set)
    {
        if (set == currentSet) return;
        if (set == 0)
        {
            runtimeController.GetOverrides(overrideBuffer);
            for (int i = 0; i < overrideBuffer.Count; i++)
                overrideBuffer[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrideBuffer[i].Key, null);
        }
        else
        {
            animSets[set - 1].GetOverrides(overrideBuffer);
        }
        runtimeController.ApplyOverrides(overrideBuffer);
        Debug.Log($"[모션] 구성 {currentSet} → {set}"); // 명세 06 a20: 컨트롤러 log로는 보내지 않음
        currentSet = set;
    }

    // 명세 06 a34: 받은 목록으로 바꾼다. 진행 중인 동작은 되돌린다
    public void SetActions(ActionEntry[] list)
    {
        actionList = list;
        ResolveActions();
    }

    // 명세 06 a28: Controller에 없는 레이어·상태 이름은 항목마다 경고하고 그 항목만 쓰지 않는다
    private void ResolveActions()
    {
        if (activeEntry == null) return;

        for (int layer = 0; layer < activeEntry.Length; layer++)
            if (activeEntry[layer] >= 0) ReturnAction(layer);

        actionLayer = new int[actionList.Length];
        actionHash = new int[actionList.Length];
        for (int i = 0; i < actionList.Length; i++)
        {
            ActionEntry e = actionList[i];
            int layer = string.IsNullOrEmpty(e.layer) ? -1 : animator.GetLayerIndex(e.layer);
            int hash = 0;
            if (layer >= 0 && !string.IsNullOrEmpty(e.state))
            {
                hash = Animator.StringToHash(e.state);
                if (!animator.HasState(layer, hash))
                {
                    hash = Animator.StringToHash(e.layer + "." + e.state);
                    if (!animator.HasState(layer, hash)) layer = -1;
                }
            }
            else
            {
                layer = -1;
            }
            if (layer < 0)
                SocketManager.Report("warn", $"[모션] 동작 '{e.layer}/{e.state}': Controller에 없는 레이어·상태 이름이라 이 항목은 쓰지 않습니다. 이름을 확인하세요.");
            actionLayer[i] = layer;
            actionHash[i] = hash;
        }
    }

    private static void WarnMissing(bool exists, string name)
    {
        if (!exists) Debug.LogWarning($"[모션] Controller에 float 파라미터 {name}이 없어 넣지 않습니다.");
    }

    // 수신값은 SocketManager.Update에서 갱신되므로 LateUpdate에서 읽는다(명세 07 4.5k)
    private void LateUpdate()
    {
        if (!animator || !animator.runtimeAnimatorController) return;

        float dt = Time.deltaTime;
        GameInputReceiver input = GameInputReceiver.Instance;

        Vector2 target = Vector2.zero;
        Vector2 velocity = Vector2.zero;
        if (input)
        {
            target.x = (input.GetKey(keyRight) ? 1f : 0f) - (input.GetKey(keyLeft) ? 1f : 0f);
            target.y = (input.GetKey(keyForward) ? 1f : 0f) - (input.GetKey(keyBack) ? 1f : 0f);
            target = Vector2.ClampMagnitude(target, 1f);
            velocity = input.MouseVelocity;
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
        aimX = Mathf.Clamp(aimX, -1f, 1f);
        aimY = Mathf.Clamp(aimY, -1f, 1f);

        if (hasDirection) animator.SetFloat(DirectionHash, direction);
        if (hasSpeed) animator.SetFloat(SpeedHash, speed);
        UpdateActions(dt, input);
        ApplyAim();
    }

    // 명세 06 a32·a33. 목록 순서로 보므로 한 프레임에 여럿이면 뒤쪽 항목이 이긴다
    private void UpdateActions(float dt, GameInputReceiver input)
    {
        if (activeEntry == null) return;

        if (input)
        {
            for (int i = 0; i < actionList.Length; i++)
            {
                if (actionLayer[i] < 0) continue;
                ActionEntry e = actionList[i];
                bool down = e.input == EActionInput.key ? input.GetKeyDown(e.code) : input.GetButtonDown(e.code);
                if (down) StartAction(i);
            }
            for (int i = 0; i < setKeyList.Length; i++)
            {
                if (!setKeyValid[i]) continue;
                SetKeyEntry e = setKeyList[i];
                bool down = e.input == EActionInput.key ? input.GetKeyDown(e.code) : input.GetButtonDown(e.code);
                if (down) pendingSet = e.set;
            }
        }

        for (int layer = 0; layer < activeEntry.Length; layer++)
        {
            int idx = activeEntry[layer];
            if (idx >= 0)
            {
                ActionEntry e = actionList[idx];
                bool finished;
                if (e.type == EActionType.hold)
                {
                    bool held = input && (e.input == EActionInput.key ? input.GetKey(e.code) : input.GetButton(e.code));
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

    private void ApplyPendingSet()
    {
        if (pendingSet < 0 || !runtimeController && pendingSet > 0) { pendingSet = -1; return; }
        for (int layer = 0; layer < activeEntry.Length; layer++)
            if (activeEntry[layer] >= 0) return; // 동작이 끝나고 되돌아간 뒤 바꾼다(a36)
        ApplySet(pendingSet);
        pendingSet = -1;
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
