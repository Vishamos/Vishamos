using UnityEngine;
using UnityEngine.InputSystem;

// Body 프레임(BodyReceiver)과 Face 머리 회전을 휴머노이드 뼈에 적용하는 본체. MainCharacter와 독립.
// 역할별 컴포넌트(HumanoidBody·HumanoidHead·HumanoidRoot·HumanoidAway)를 같은 오브젝트에서 찾아 적용 순서대로 부른다(명세 02 m26).
// Animator 자세 위에 트래킹을 가중치로 덮는다(명세 06 a1·a7).
// 배치: Humanoid 모델 루트에 붙이고 y 180° 돌린다. Animator Controller는 명세 06 a3·a4(m18).
[RequireComponent(typeof(Animator))]
public class HumanoidCharacter : MonoBehaviour, ICalibration
{
    [Header("보간")]
    // 데이터는 초당 약 30번이라 그대로 넣으면 화면이 60fps여도 30Hz 계단으로 보인다.
    // 매 화면 프레임 뼈 회전을 목표 쪽으로 이 시간 상수(초)로 따라가게 한다. 0이면 끔. 지연이 대략 이만큼 늘어난다
    [SerializeField] [Range(0f, 0.2f)] private float poseSmoothTime = 0.05f;

    [Header("캐릭터 모드 (명세 06 a5·a6)")]
    [SerializeField] private ECharacterMode characterMode = ECharacterMode.tracking; // 대화 캐릭터 tracking, 게임 캐릭터 game. 실행 중에 바꾸지 않는다

    private HumanoidBody body;
    private HumanoidHead head;
    private HumanoidRoot root;
    private HumanoidAway away;

    // 상한 0∼1. 최종 가중치에 곱한다. 상체는 ApplyMode가 정한다(명세 06 a6·a16)
    private float upperWeightLimit = 1f;
    private float faceWeightLimit = 1f;

    private int lastRestart;
    private Animator animator;
    private float poseLerp = 1f; // 이번 프레임의 보간 비율 (LateUpdate에서 계산)

    public ECharacterMode Mode => characterMode;
    public float UpperWeightLimit => upperWeightLimit;
    public float AwayBlend => away ? away.Blend : 0f;

    public float FaceWeightLimit
    {
        get => faceWeightLimit;
        set => faceWeightLimit = Mathf.Clamp01(value);
    }

    private void Start()
    {
        animator = GetComponent<Animator>();
        if (!animator.isHuman)
        {
            Debug.LogError("[Humanoid] Animator 아바타가 Humanoid가 아닙니다. FBX 임포트 설정에서 Rig를 Humanoid로 바꾸세요.");
            enabled = false;
            return;
        }

        body = FindPart<HumanoidBody>("몸(팔·척추·손)");
        head = FindPart<HumanoidHead>("머리(Face)");
        root = FindPart<HumanoidRoot>("루트 위치");
        away = FindPart<HumanoidAway>("자리비움");

        // 기본 자세를 이 오브젝트 기준으로 저장한다. 오브젝트를 옮기거나 돌려도 그대로 맞는다.
        // Start는 첫 Animator 평가 전에 불리므로 Controller가 있어도 기준은 모델 기본 자세(T자세)다(명세 06 a19).
        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        if (body)
            body.Init(this, animator, toLocal);
        if (head)
            head.Init(this, animator, toLocal);
        if (root)
            root.Init(body);
        if (away)
            away.Init(animator, characterMode);

        if (!BodyReceiver.Instance)
        {
            Debug.LogError("[Humanoid] 씬에 BodyReceiver가 없습니다.");
            enabled = false;
            return;
        }
        BodyReceiver.Instance.OnChangeFrameID += OnBodyFrame;
    }

    private T FindPart<T>(string feature) where T : Component
    {
        T part = GetComponent<T>();
        if (!part)
            Debug.LogWarning($"[Humanoid] {typeof(T).Name}가 없어 {feature} 기능을 끕니다. 쓰려면 HumanoidCharacter와 같은 오브젝트에 붙이세요.");
        return part;
    }

    private void OnDestroy()
    {
        if (BodyReceiver.Instance)
            BodyReceiver.Instance.OnChangeFrameID -= OnBodyFrame;
    }

    // 명세 06 a8·a14: 수신이 Receiving이 아니거나 몸·얼굴을 놓친 프레임이면 놓침. 수신이 끊기면 bodyVisible이 갱신되지 않으므로 여기서 거른다
    public static bool IsBodyLost()
    {
        BodyReceiver body = BodyReceiver.Instance;
        return !body || body.State != EReceiveState.Receiving || !body.Frame.BodyDetected;
    }

    public static bool IsFaceLost()
    {
        FaceReceiver face = FaceReceiver.Instance;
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
        BodyReceiver receiver = BodyReceiver.Instance;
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
        if (root)
            root.Recenter();
    }

    public void RecenterHead()
    {
        if (head)
            head.RecenterHead();
    }

    public void RecenterBody()
    {
        if (body)
            body.RecenterBody();
    }

    bool ICalibration.RootLocked
    {
        get => !root || root.Locked;
        set
        {
            if (root)
                root.Locked = value;
        }
    }

    bool ICalibration.Away
    {
        get => away && away.Manual;
        set
        {
            if (characterMode != ECharacterMode.tracking || !away)
            {
                SocketManager.Report("warn", "[설정] 이 캐릭터는 away를 쓰지 않음"); // 명세 06 a38
                return;
            }
            away.Manual = value;
        }
    }

    private void OnEnable()
    {
        SocketManager.Calibration = this;
    }

    private void OnDisable()
    {
        if (SocketManager.Calibration == (ICalibration)this)
            SocketManager.Calibration = null;
    }

    private void Update()
    {
        ApplyMode();

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (body)
            body.HandleKeys(keyboard);
        if (root)
            root.HandleKeys(keyboard);
        if (head)
            head.HandleKeys(keyboard);
    }

    // Animator가 자세를 계산한 뒤에 덮어쓰도록 LateUpdate에서 적용한다.
    private void LateUpdate()
    {
        // 프레임 시간과 무관하게 같은 속도로 따라가는 지수 보간 비율
        poseLerp = poseSmoothTime > 0f ? 1f - Mathf.Exp(-Time.deltaTime / poseSmoothTime) : 1f;

        Quaternion space = transform.rotation;
        bool bodyLost = IsBodyLost();

        if (root)
            root.Apply(space);

        if (characterMode == ECharacterMode.tracking) // game은 Body 트래킹 계산을 하지 않는다(명세 06 a6)
        {
            // 상체를 팔보다 먼저 돌린다. 팔은 상체의 자식이라, 팔을 먼저 놓고 상체를 돌리면 팔이 한 번 더 돌아간다.
            if (body)
                body.ApplySpine(space, bodyLost);
            if (head)
                head.Apply(space);
            if (body)
            {
                body.ApplyArms(space, bodyLost);
                // 손은 아래팔의 자식이라 팔 다음에 적용한다.
                body.ApplyHands(space, bodyLost);
            }
        }
        else if (head)
            head.Apply(space);
    }

    // 트래킹 자세(부모 기준)를 스무딩해 따로 보관하고, 이번 프레임 Animator 자세와 w로 섞어 넣는다(명세 06 a7·a18).
    // 뼈를 쓰기 전의 localRotation이 Animator 자세다. Controller가 비어 있으면 Animator가 뼈를 안 쓰므로 기본 자세를 쓴다(명세 02 m5).
    public void BlendBone(ref TrackedBone b, bool hasTarget, Quaternion targetWorld, float weight)
    {
        Transform bone = b.Transform;
        if (hasTarget)
        {
            Quaternion targetLocal = Quaternion.Inverse(bone.parent.rotation) * targetWorld;
            b.TrackLocal = poseLerp >= 1f ? targetLocal : Quaternion.Slerp(b.TrackLocal, targetLocal, poseLerp);
        }
        Quaternion anim = animator.runtimeAnimatorController != null ? bone.localRotation : b.RestLocal;
        bone.localRotation = weight >= 1f ? b.TrackLocal : Quaternion.Slerp(anim, b.TrackLocal, weight);
    }
}
