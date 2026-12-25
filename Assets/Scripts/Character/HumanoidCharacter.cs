using Newtonsoft.Json.Linq;
using UnityEngine;

// Body 프레임(BodyReceiveManager)과 Face 머리 회전을 휴머노이드 뼈에 적용하는 본체. MainCharacter와 독립.
// 역할별 컴포넌트(HumanoidBody·HumanoidHead·HumanoidRoot·HumanoidAway)를 같은 오브젝트에서 찾아 적용 순서대로 부른다(명세 02 m26).
// Animator 자세 위에 트래킹을 가중치로 덮는다(명세 06 a1·a7).
// 배치: Humanoid 모델 루트에 붙이고 y 180° 돌린다. Animator Controller는 명세 06 a3·a4(m18).
[RequireComponent(typeof(Animator))]
public class HumanoidCharacter : MonoBehaviour
{
    // 보정·모션 키(명세 01 §3.6i·3.6o)의 대상. 켜질 때 정하고 꺼질 때 비운다(3.6k)
    public static HumanoidCharacter Current { get; private set; }

    [Header("보간")]
    // Body는 초당 약 60번 오지만 도착 간격이 고르지 않고 점이 떨린다(명세 02 m19).
    // 매 화면 프레임 뼈 회전을 목표 쪽으로 이 시간 상수(초)로 따라가게 한다. 0이면 끔. 지연이 대략 이만큼 늘어난다
    [SerializeField] [Range(0f, 0.2f)] private float poseSmoothTime = 0.05f;

    // 매니저가 켜기 전에 넣는다. 실행 중에 바꾸지 않는다(명세 06 a5, 08 c11)
    private MotionProfile motion;
    private ECharacterMode characterMode = ECharacterMode.tracking;

    private HumanoidBody body;
    private HumanoidHead head;
    private HumanoidRoot root;
    private HumanoidAway away;

    // 상한 0∼1. 최종 가중치에 곱한다. 상체는 ApplyMode가 정한다(명세 06 a6·a16)
    private float upperWeightLimit = 1f;
    private float faceWeightLimit = 1f;

    private int lastRestart;
    private Animator animator;
    private bool started; // 기본 자세를 잡은 뒤

    // 자세 고정(명세 09 i6b). 고정한 쪽이 캐릭터 위치도 정한다
    private object poseOwner;
    private int poseState;
    private int poseReturnState;
    private RuntimeAnimatorController poseController;

    private float poseLerp = 1f; // 이번 프레임의 보간 비율 (LateUpdate에서 계산)

    public ECharacterMode Mode => characterMode;
    public MotionProfile Motion => motion;

    public void SetMotion(MotionProfile profile)
    {
        motion = profile;
        characterMode = profile.Mode;
    }

    public float UpperWeightLimit => upperWeightLimit;
    public float PoseLerp => poseLerp;
    public bool HasController => animator.runtimeAnimatorController != null;
    public float AwayBlend => away ? away.Blend : 0f;

    public float FaceWeightLimit
    {
        get => faceWeightLimit;
        set => faceWeightLimit = Mathf.Clamp01(value);
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        root = FindPart<HumanoidRoot>("루트 위치");
        body = FindPart<HumanoidBody>(root ? "몸(팔·척추·손), 루트 필터, 몸 정면 보정" : "몸(팔·척추·손)");
        head = FindPart<HumanoidHead>("머리(Face)");
        away = FindPart<HumanoidAway>("자리비움");
    }

    private void Start()
    {
        if (!animator.isHuman)
        {
            Debug.LogError("[Humanoid] Animator 아바타가 Humanoid가 아닙니다. FBX 임포트 설정에서 Rig를 Humanoid로 바꾸세요.");
            enabled = false;
            return;
        }

        if (!motion) // 매니저 없이 씬에 직접 놓은 경우 기본값으로
            motion = ScriptableObject.CreateInstance<MotionProfile>();

        // 기본 자세를 이 오브젝트 기준으로 저장한다. 오브젝트를 옮기거나 돌려도 그대로 맞는다.
        // Start는 첫 Animator 평가 전에 불리므로 Controller가 있어도 기준은 모델 기본 자세(T자세)다(명세 06 a19).
        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        if (body)
            body.Init(this, animator, toLocal);
        if (head)
            head.Init(this, animator, toLocal);
        if (root)
            root.Init(body, motion);
        if (away)
            away.Init(animator, characterMode);
        started = true;
        if (IsPoseHeld)
        {
            EnterPose(0f);
            animator.Update(0f); // 이번 프레임의 Animator 계산이 이미 지났을 수 있다
        }

        if (!BodyReceiveManager.Instance)
        {
            Debug.LogError("[Humanoid] 씬에 BodyReceiver가 없습니다.");
            enabled = false;
            return;
        }
        BodyReceiveManager.Instance.OnChangeFrameID += OnBodyFrame;
    }

    public bool IsPoseHeld => poseOwner != null;
    public bool IsPoseHeldBy(object owner) => owner != null && ReferenceEquals(poseOwner, owner);

    // Base 레이어를 state로 바꾸고 owner가 풀 때까지 유지한다. 이미 고정 중이면 owner와 자세만 바꾼다. 쓸 수 없으면 아무것도 바꾸지 않고 false
    public bool HoldPose(object owner, string state, float fade)
    {
        int hash = Animator.StringToHash(state);
        if (characterMode != ECharacterMode.tracking || !HasBaseState(hash))
            return false;
        bool wasHeld = IsPoseHeld;
        poseOwner = owner;
        poseState = hash;
        poseController = animator.runtimeAnimatorController;
        if (!started)
            return true; // 기본 자세(명세 06 a19)를 잡기 전에 자세를 바꾸지 않게 Start에서 들어간다
        if (wasHeld)
            PlayBase(hash, fade);
        else
            EnterPose(fade);
        return true;
    }

    public void ReleasePose(object owner, float fade)
    {
        if (!IsPoseHeldBy(owner))
            return;
        poseOwner = null;
        poseController = null;
        if (!started)
            return;
        if (root)
            root.SetHeld(false);
        PlayBase(away ? away.EndHold(poseReturnState) : poseReturnState, fade);
    }

    private void EnterPose(float fade)
    {
        poseReturnState = away ? away.BeginHold() : GetBaseState(animator);
        if (root)
            root.SetHeld(true);
        PlayBase(poseState, fade);
    }

    // 명세 09 i14: 고정 중에 Controller가 바뀌면 새 Controller에서 다시 들어가고, 상태가 없으면 푼다
    private void CheckPoseController()
    {
        if (!IsPoseHeld || !started || animator.runtimeAnimatorController == poseController)
            return;
        poseController = animator.runtimeAnimatorController;
        poseReturnState = poseController ? GetBaseState(animator) : 0;
        if (HasBaseState(poseState))
            PlayBase(poseState, 0f);
        else
            ReleasePose(poseOwner, 0f);
    }

    private bool HasBaseState(int hash) => animator.runtimeAnimatorController && animator.HasState(0, hash);

    private void PlayBase(int state, float fade)
    {
        if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController)
            return;
        if (fade > 0f)
            animator.CrossFadeInFixedTime(state, fade, 0);
        else
            animator.Play(state, 0, 0f);
    }

    // Base 레이어의 지금 상태(전환 중이면 가는 쪽). 같은 프레임에 넣은 전환이 아직 반영되지 않았을 수 있어 먼저 계산한다
    public static int GetBaseState(Animator animator)
    {
        animator.Update(0f);
        return (animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0)).fullPathHash;
    }

    private T FindPart<T>(string feature) where T : Component
    {
        T part = GetComponent<T>();
        if (!part)
            Debug.LogWarning($"[Humanoid] {typeof(T).Name}가 없어 {feature} 기능을 끕니다. 쓰려면 HumanoidCharacter와 같은 오브젝트에 붙이세요.");
        return part;
    }

    // 체크를 끈 부위는 없는 것으로 본다(명세 02 m26a). 플레이 중에도 바로 반영
    private static bool IsOn(Behaviour part) => part && part.enabled;

    private void OnDestroy()
    {
        if (BodyReceiveManager.Instance)
            BodyReceiveManager.Instance.OnChangeFrameID -= OnBodyFrame;
    }

    // 명세 06 a8·a14: 수신이 Receiving이 아니거나 몸·얼굴을 놓친 프레임이면 놓침. 수신이 끊기면 bodyVisible이 갱신되지 않으므로 여기서 거른다
    public static bool IsBodyLost()
    {
        BodyReceiveManager body = BodyReceiveManager.Instance;
        return !body || body.State != EReceiveState.Receiving || !body.Frame.BodyDetected;
    }

    public static bool IsFaceLost()
    {
        FaceReceiveManager face = FaceReceiveManager.Instance;
        return !face || face.State != EReceiveState.Receiving || !face.Frame.Tracking;
    }

    // 모션 가중치를 한 곳에서 정한다. game은 Body 트래킹을 쓰지 않고(명세 06 a6), 자리비움(a16)은 여기에서 곱한다.
    private void ApplyMode()
    {
        float awayBlend = away ? away.Tick() : 0f;
        upperWeightLimit = characterMode == ECharacterMode.tracking ? 1f - awayBlend : 0f;
    }

    // 프레임을 받을 때마다 필터만 갱신한다. 뼈·위치 적용은 LateUpdate.
    private void OnBodyFrame(int frameId)
    {
        BodyReceiveManager receiver = BodyReceiveManager.Instance;
        BodyFrame frame = receiver.Frame;

        bool restarted = receiver.RestartCount != lastRestart; // 트래커 재시작
        lastRestart = receiver.RestartCount;

        if (body)
            body.OnBodyFrame(frame, restarted);
        if (root)
            root.OnBodyFrame(frame, restarted);
    }

    public void Recenter()
    {
        if (!IsOn(root))
        {
            ReportUnused("루트 위치 기준 저장을");
            return;
        }
        root.Recenter();
    }

    public void RecenterHead()
    {
        if (!IsOn(head))
        {
            ReportUnused("머리 정면 보정을");
            return;
        }
        head.RecenterHead();
    }

    public void RecenterBody()
    {
        if (!IsOn(body))
        {
            ReportUnused("몸 정면 보정을");
            return;
        }
        body.RecenterBody();
    }

    private static void ReportUnused(string feature) =>
        SocketManager.Report("warn", $"[설정] 이 캐릭터는 {feature} 쓰지 않음");

    // 명세 01 §3.6k: 캐릭터가 없으면 적용하지 않고 알린다
    public static bool HasCurrent(string key)
    {
        if (Current)
            return true;
        SocketManager.Report("warn", $"[설정] 캐릭터가 없어 {key}를 처리하지 못함");
        return false;
    }

    // 명세 01 §3.6i·3.6r. root_locked만 전역 값으로 저장한다(3.6l, 08 c14)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("root_locked", value =>
        {
            if (value.Type != JTokenType.Boolean)
                return SocketManager.EConfigResult.Invalid;
            bool locked = (bool)value;
            if (!CharacterManager.SetRootLocked(locked))
                return CharacterManager.NoManager(nameof(CharacterManager), "root_locked");
            if (Current)
                Current.ApplyRootLocked(locked);
            return SocketManager.EConfigResult.Applied;
        }, () => CharacterManager.RootLocked is bool locked ? (JToken)locked : null);
        SocketManager.RegisterConfigKey("recenter", value =>
        {
            string target = SocketManager.AsString(value);
            if (target != "body" && target != "head" && target != "root")
                return SocketManager.EConfigResult.Invalid;
            if (!HasCurrent("recenter"))
                return SocketManager.EConfigResult.Handled;
            if (target == "body")
                Current.RecenterBody();
            else if (target == "head")
                Current.RecenterHead();
            else
                Current.Recenter();
            return SocketManager.EConfigResult.Handled;
        });
    }

    // 명세 08 c14: 전역 값은 호출한 쪽이 이미 바꿨다. 지금 캐릭터에 루트가 있으면 반영한다
    private void ApplyRootLocked(bool value)
    {
        if (root)
            root.Locked = value;
        if (!IsOn(root))
            ReportUnused("루트 고정을");
    }

    private void OnEnable()
    {
        Current = this;
    }

    private void OnDisable()
    {
        ReleasePose(poseOwner, 0f);
        if (Current == this)
            Current = null;
    }

    private void Update()
    {
        CheckPoseController();
        ApplyMode();
    }

    // Animator가 자세를 계산한 뒤에 덮어쓰도록 LateUpdate에서 적용한다.
    private void LateUpdate()
    {
        // 프레임 시간과 무관하게 같은 속도로 따라가는 지수 보간 비율
        poseLerp = poseSmoothTime > 0f ? 1f - Mathf.Exp(-Time.deltaTime / poseSmoothTime) : 1f;

        Quaternion space = transform.rotation;
        bool bodyLost = IsBodyLost();

        if (IsOn(root))
            root.Apply(space);

        if (characterMode == ECharacterMode.tracking) // game은 Body 트래킹 계산을 하지 않는다(명세 06 a6)
        {
            // 상체를 팔보다 먼저 돌린다. 팔은 상체의 자식이라, 팔을 먼저 놓고 상체를 돌리면 팔이 한 번 더 돌아간다.
            if (IsOn(body))
                body.ApplySpine(space, bodyLost);
            if (IsOn(head))
                head.Apply(space, IsOn(body) ? body : null, bodyLost);
            if (IsOn(body))
                body.ApplyArms(space, bodyLost); // 손·손가락 포함
        }
        else
        {
            if (IsOn(head))
                head.Apply(space, null, bodyLost);
            if (IsOn(body))
                body.EndTakenGestures();
        }

        // 받치는 손은 game만, 에임(GameInputMotion, 순서 -10) 뒤·트위스트 앞(명세 10 w23·w25)
        if (IsOn(body) && characterMode == ECharacterMode.game)
            body.ApplySupportHand();

        // 손 자세가 정해진 뒤, 모드와 관계없이(명세 02 m17)
        if (IsOn(body))
            body.ApplyTwist();
    }

}
