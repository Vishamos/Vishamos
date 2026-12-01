using MyMath;
using UnityEngine;
using UnityEngine.InputSystem;

// Body 프레임(BodyReceiver)과 Face 머리 회전을 휴머노이드 뼈에 적용한다. MainCharacter와 독립.
// 동작은 명세 02: 팔 m20, 손 m3·m21, Animator 자세 복귀 m5, 상체 m22, 루트 m7, 머리 m11·m12·m23, 정면 보정 m9·m10.
// Animator 자세 위에 트래킹을 가중치로 덮는다(명세 06 a1·a7).
// 배치: Humanoid 모델 루트에 붙이고 y 180° 돌린다. Animator Controller는 명세 06 a3·a4(m18).
[RequireComponent(typeof(Animator))]
public class HumanoidCharacter : MonoBehaviour, ICalibration
{
    private const int BodyPointCount = (int)EBodyParts.max;

    [Header("필터 (One Euro, 이슈 #4)")]
    [SerializeField] private bool useFilter = false;     // 몸 점·루트·손. 끄면 받은 값 그대로
    [SerializeField] private bool useRootFilter = false; // useFilter가 꺼져 있어도 루트만 거른다
    [SerializeField] [Range(0.01f, 5f)] private float minCutoff = 1f;
    [SerializeField] [Range(0.0f, 10f)] private float beta = 0f;

    [Header("몸 점")]
    // 이 값을 넘는 점만 쓴다. 0.5 근처는 MediaPipe 추측값이라 크게 튄다(이슈 #2, 2026-11-23 실측). 화면을 보며 맞춘다
    [SerializeField] [Range(0.0f, 1f)] private float visibleThreshold = 0.65f;
    // 카메라가 정면이 아닐 때: 모니터를 보고 바로 앉아 누르면 어깨선의 좌우 회전·기울기를 정면으로 저장(config.json)
    [SerializeField] private Key bodyRecenterKey = Key.F7;

    [Header("보간")]
    // 데이터는 초당 약 30번이라 그대로 넣으면 화면이 60fps여도 30Hz 계단으로 보인다.
    // 매 화면 프레임 뼈 회전을 목표 쪽으로 이 시간 상수(초)로 따라가게 한다. 0이면 끔. 지연이 대략 이만큼 늘어난다
    [SerializeField] [Range(0f, 0.2f)] private float poseSmoothTime = 0.05f;

    [Header("팔 놓침")]
    [SerializeField] [Min(0f)] private float armDownDelay = 0.5f;            // 안 보인 뒤 Animator 자세로 가기 시작할 때까지(초)
    [SerializeField] [Min(0.01f)] private float armDownDuration = 0.5f;      // Animator 자세로 가기·돌아오기에 걸리는 시간(초)

    [Header("상체")]
    [SerializeField] [Range(0.0f, 1f)] private float chestWeight = 1f; // 상체 회전을 얼마나 반영할지 (0 = 고정)
    // 척추 뼈별 비중 (Spine, Chest, UpperChest 순). 모델에 없는 뼈는 빼고 나머지로 다시 나눈다.
    [SerializeField] private float[] spineWeights = { 0.3f, 0.35f, 0.35f };

    [Header("상체 모드 (명세 06 a5·a6)")]
    [SerializeField] private EUpperMode upperMode = EUpperMode.tracking; // 시작 값. 저장하지 않음
    [SerializeField] [Min(0.01f)] private float modeBlendDuration = 0.5f; // 트래킹 상한과 Upper 레이어 가중치가 함께 바뀌는 시간(초)

    [Header("자세 키 (명세 06 a22∼a24)")]
    [SerializeField] private StanceKey[] stanceKeys = new StanceKey[0]; // 시작 목록. 컨트롤러 stance_keys가 통째로 바꾼다(저장 안 함)

    [Header("자리비움 (명세 06 a14∼a16)")]
    [SerializeField] [Min(0.1f)] private float awayDelay = 10f; // 몸 전체와 얼굴을 모두 놓친 채 이만큼(초) 지나면 자동 자리비움
    [SerializeField] private bool manualAway = false;          // 시작 값. 컨트롤러 away 키. 저장하지 않음

    [Header("루트 위치")]
    [SerializeField] private Transform rootTarget; // 비우면 루트 위치를 쓰지 않는다
    [SerializeField] private Vector3 rootScale = Vector3.one; // 축별 이동 배율. 0이면 그 축 이동을 끈다
    [SerializeField] private Key recenterKey = Key.F9;        // 원점 다시 잡기. Vishamos 창에 포커스가 있을 때만 받는다
    [SerializeField] private bool lockRoot = true;            // 루트 이동 막기(xyz 전체). 기본 고정
    [SerializeField] private Key lockRootKey = Key.F10;       // lockRoot 켜고 끄기
    [SerializeField] [Min(0f)] private float rootDeadZone = 0.1f;      // 목표에서 이만큼(m, 배율 적용 후) 벗어나야 목표를 옮긴다. 작은 흔들림을 버림
    [SerializeField] [Min(0.01f)] private float rootSmoothTime = 0.3f; // 목표까지 따라가는 시간(초)

    [Header("머리 (Face)")]
    [SerializeField] private bool applyHead = true;
    [SerializeField] [Range(0f, 1f)] private float neckWeight = 0.4f; // 나머지는 Head
    [SerializeField] private Key headRecenterKey = Key.F8;
    [SerializeField] [Min(0f)] private float headHoldTime = 0.5f;          // 끊긴 뒤 마지막 각도를 유지하는 시간(초)
    [SerializeField] [Min(0.01f)] private float headReturnDuration = 0.5f; // 정면으로 돌아가는 데 걸리는 시간(초)

    [Header("손")]
    [SerializeField] [Range(0.0f, 10f)] private float handBeta = 0f;
    [SerializeField] private bool applyHands = true;   // 손 뼈(손목) 회전
    [SerializeField] private bool applyFingers = true; // 손가락 마디 회전

    private readonly struct BoneLink
    {
        public readonly HumanBodyBones Bone;   // 돌릴 뼈
        public readonly HumanBodyBones Child;  // 기본 자세의 뼈 방향을 잴 자식 뼈
        public readonly EBodyParts From;       // 트래킹 방향 = 점[To] − 점[From]
        public readonly EBodyParts To;

        public BoneLink(HumanBodyBones bone, HumanBodyBones child, EBodyParts from, EBodyParts to)
        {
            Bone = bone;
            Child = child;
            From = from;
            To = to;
        }
    }

    // 부모 → 자식 순서. BodyFrame은 미러 후 캐릭터 기준이라 Left 뼈에 left_ 점을 그대로 짝짓는다.
    private static readonly BoneLink[] Links =
    {
        new(HumanBodyBones.LeftUpperArm,  HumanBodyBones.LeftLowerArm,  EBodyParts.left_shoulder,  EBodyParts.left_elbow),
        new(HumanBodyBones.LeftLowerArm,  HumanBodyBones.LeftHand,      EBodyParts.left_elbow,     EBodyParts.left_wrist),
        new(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, EBodyParts.right_shoulder, EBodyParts.right_elbow),
        new(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,     EBodyParts.right_elbow,    EBodyParts.right_wrist),
    };

    // 아래 → 위 순서. spineWeights와 같은 순서
    private static readonly HumanBodyBones[] SpineBones =
    {
        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
    };

    // 팔
    private Transform[] bones;
    private Vector3[] restDir;    // 기본 자세의 뼈 방향 (이 오브젝트 기준)
    private Quaternion[] restRot; // 기본 자세의 뼈 회전 (이 오브젝트 기준)
    private Quaternion[] armRestLocal;  // 기본 자세의 부모 기준 회전 (Controller가 비었을 때의 Animator 자세)
    private Quaternion[] armTrackLocal; // 스무딩한 트래킹 자세 (부모 기준). 놓치면 마지막 값 유지(명세 06 a18)
    private float[] hiddenTime;      // 연속으로 안 보인 시간(초)
    private float[] downWeight;      // 0 = 트래킹 자세, 1 = Animator 자세

    // 상체
    private readonly Transform[] spine = new Transform[3];
    private readonly Quaternion[] spineRestRot = new Quaternion[3]; // 이 오브젝트 기준
    private readonly Quaternion[] spineRestLocal = new Quaternion[3];
    private readonly Quaternion[] spineTrackLocal = new Quaternion[3];
    private float spineHiddenTime;
    private float spineDownWeight = 1f; // 0 = 트래킹 자세, 1 = Animator 자세. 시작은 1(명세 06 a8)
    private Quaternion shoulderRestFrameInv;                         // 기본 자세의 어깨선 좌표계의 역회전
    private bool hasSpine;

    // 손: 손가락 마디 하나 = 뼈 하나
    private struct FingerBone
    {
        public Transform Bone;
        public Vector3 RestDir;    // 이 오브젝트 기준
        public Quaternion RestRot; // 이 오브젝트 기준
        public Quaternion RestLocal;  // 기본 자세, 부모 기준
        public Quaternion TrackLocal; // 스무딩한 트래킹 자세, 부모 기준
        public int From, To;      // EHandParts 번호. 트래킹 방향 = Pos[To] − Pos[From]
    }

    private class HandRig
    {
        public Transform Hand;
        public Quaternion HandRestRot;      // 이 오브젝트 기준
        public Quaternion HandRestFrameInv; // 기본 자세 손 좌표계의 역회전
        public Quaternion HandRestLocal;    // 기본 자세, 부모 기준
        public Quaternion HandTrackLocal;   // 스무딩한 트래킹 자세, 부모 기준
        public FingerBone[] Fingers;        // 엄지·검지·중지·약지·새끼 × 뿌리·중간·끝. 없는 뼈는 Bone == null
        public float HiddenTime;
        public float AnimWeight = 1f;       // 0 = 트래킹 자세, 1 = Animator 자세. 시작은 1(명세 06 a8)
    }

    private HandRig leftRig, rightRig;
    private readonly HandTrack leftHand = new();
    private readonly HandTrack rightHand = new();

    // 몸 필터 (캐릭터 기준 좌표, 골반 원점)
    private readonly EuroPoints bodyFilter = new(BodyPointCount);
    private readonly Vector3[] bodyPos = new Vector3[BodyPointCount];
    private readonly bool[] bodyVisible = new bool[BodyPointCount];
    private int lastRestart;
    private Quaternion bodyFrontInv = Quaternion.identity; // 몸·손·루트 방향에 곱한다

    // 루트 필터
    private readonly EuroPoints rootFilter = new(1);
    private Vector3 rootPos;          // 캐릭터 기준, 카메라 원점(z 음수)
    private bool hasRoot;
    private Vector3 rootTargetBase;   // 시작할 때 rootTarget의 localPosition (씬에 배치한 자리)
    private Vector3 rootOrigin;       // 원점 (캐릭터 기준 루트 위치)
    private bool needOrigin = true;   // 다음 유효 루트 값으로 원점을 잡는다
    private Vector3 rootMoveTarget;   // 데드존을 거친 목표 이동량 (캐릭터 기준)
    private Vector3 rootMoveCurrent;  // 지금 적용 중인 이동량
    private Vector3 rootMoveVelocity; // SmoothDamp 내부 속도

    // 머리
    private Transform neckBone, headBone;
    private Quaternion neckRestRot, headRestRot; // 이 오브젝트 기준
    private Quaternion neckRestLocal, headRestLocal, neckTrackLocal, headTrackLocal; // 부모 기준
    private Quaternion headFrontInv = Quaternion.identity;
    private Quaternion headLast = Quaternion.identity; // 마지막으로 추적한 머리 회전 (정면 보정 후)
    private float headLostTime;
    private float headReturnWeight = 1f; // 0 = Face 자세, 1 = Animator 자세. 시작은 1(명세 06 a8)

    // 상한 0∼1. 최종 가중치에 곱한다. 상체는 ApplyMode가 정한다(명세 06 a6·a16)
    private float upperWeightLimit = 1f;
    private float faceWeightLimit = 1f;

    private float modeBlend;            // 0 = tracking, 1 = animation
    private EUpperMode loggedMode;
    private int upperLayer = -1;
    private int lowerLayer = -1;

    private float awayBlend;      // 0 = 평상시, 1 = 자리비움
    private float lostTime;       // 몸 전체와 얼굴을 함께 놓친 시간(초)
    private bool awayActive;
    private bool hasAwayParam;
    private bool hasStanceParam;
    private int stance;
    private bool bodyLost;        // 이번 프레임 Body 놓침(명세 06 a8). LateUpdate에서 정한다

    private Animator animator;
    private float poseLerp = 1f; // 이번 프레임의 보간 비율 (LateUpdate에서 계산)

    public float UpperWeightLimit => upperWeightLimit;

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

        CaptureRestPose(animator);
        FindUpperLayer();
        loggedMode = upperMode;
        modeBlend = upperMode == EUpperMode.animation ? 1f : 0f;
        ApplyModeWeights();
        if (rootTarget)
            rootTargetBase = rootTarget.localPosition;

        if (!BodyReceiver.Instance)
        {
            Debug.LogError("[Humanoid] 씬에 BodyReceiver가 없습니다.");
            enabled = false;
            return;
        }
        BodyReceiver.Instance.OnChangeFrameID += OnBodyFrame;
    }

    private void OnDestroy()
    {
        if (BodyReceiver.Instance)
            BodyReceiver.Instance.OnChangeFrameID -= OnBodyFrame;
    }

    private void FindUpperLayer()
    {
        if (!animator.runtimeAnimatorController)
        {
            Debug.LogWarning("[모션] Animator Controller가 비어 있어 Upper 레이어 가중치는 건너뜁니다.");
            return;
        }
        upperLayer = animator.GetLayerIndex("Upper");
        if (upperLayer < 0)
            Debug.LogWarning("[모션] Controller에 Upper 레이어가 없어 레이어 가중치는 건너뜁니다. 상체 트래킹 상한만 바뀝니다.");
        lowerLayer = animator.GetLayerIndex("Lower");
        if (lowerLayer < 0)
            Debug.LogWarning("[모션] Controller에 Lower 레이어가 없어 자리비움 때 하체 레이어 가중치는 건너뜁니다.");
        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == "Away" && param.type == AnimatorControllerParameterType.Bool)
                hasAwayParam = true;
        }
        if (!hasAwayParam)
            Debug.LogWarning("[모션] Controller에 Away(bool) 파라미터가 없어 자리비움 클립 전환은 건너뜁니다.");
        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == "Stance" && param.type == AnimatorControllerParameterType.Int)
                hasStanceParam = true;
        }
        if (!hasStanceParam)
            Debug.LogWarning("[모션] Controller에 Stance(int) 파라미터가 없어 자세 전환은 건너뜁니다.");
    }

    // 명세 06 a8·a14: 수신이 Receiving이 아니거나 몸·얼굴을 놓친 프레임이면 놓침. 수신이 끊기면 bodyVisible이 갱신되지 않으므로 여기서 거른다
    private static bool IsBodyLost()
    {
        BodyReceiver body = BodyReceiver.Instance;
        return !body || body.State != EReceiveState.Receiving || !body.Frame.BodyDetected;
    }

    private static bool IsFaceLost()
    {
        FaceReceiver face = FaceReceiver.Instance;
        return !face || face.State != EReceiveState.Receiving || !face.Frame.Tracking;
    }

    // 명세 06 a14: Body 몸 전체와 Face 추적을 함께 놓친 채 awayDelay 이어지면 자동. 하나라도 잡히면 바로 해제
    private bool UpdateAway()
    {
        lostTime = IsBodyLost() && IsFaceLost() ? lostTime + Time.deltaTime : 0f;

        bool auto = lostTime >= awayDelay;
        bool away = manualAway || auto;
        if (away != awayActive)
        {
            awayActive = away;
            Debug.Log(away ? $"[모션] 자리비움 켜짐({(manualAway ? "수동" : "자동")})" : "[모션] 자리비움 꺼짐"); // 명세 06 a20
        }
        return away;
    }

    // 모션 가중치를 한 곳에서 정한다. 자리비움(명세 06 a16)은 여기에서 곱한다.
    private void ApplyMode()
    {
        bool away = UpdateAway();
        awayBlend = Mathf.MoveTowards(awayBlend, away ? 1f : 0f, Time.deltaTime / modeBlendDuration);
        if (hasAwayParam)
            animator.SetBool("Away", away);

        if (upperMode != loggedMode)
        {
            Debug.Log($"[모션] 상체 모드 {loggedMode} → {upperMode}"); // 명세 06 a20
            loggedMode = upperMode;
            SetStance(0); // 명세 06 a24
        }
        float target = upperMode == EUpperMode.animation ? 1f : 0f;
        modeBlend = Mathf.MoveTowards(modeBlend, target, Time.deltaTime / modeBlendDuration);
        ApplyModeWeights();
    }

    private void SetStance(int value)
    {
        if (stance == value)
            return;
        Debug.Log($"[모션] 자세 {stance} → {value}"); // 명세 06 a20. 키 코드는 남기지 않음(07 4.5l)
        stance = value;
    }

    // 명세 06 a23·a24. 입력이 끊겨도(Instance가 없어도) 자세는 유지한다
    private void UpdateStance()
    {
        if (upperMode == EUpperMode.animation)
        {
            GameInputReceiver input = GameInputReceiver.Instance;
            if (input && stanceKeys != null)
            {
                for (int i = 0; i < stanceKeys.Length; i++) // 뒤쪽 항목이 이긴다
                {
                    StanceKey k = stanceKeys[i];
                    if (k.Input == EStanceInput.key ? input.GetKeyDown(k.Code) : input.GetButtonDown(k.Code))
                        SetStance(k.Stance);
                }
            }
        }
        else
            SetStance(0);
        if (hasStanceParam)
            animator.SetInteger("Stance", stance);
    }

    private void ApplyModeWeights()
    {
        float notAway = 1f - awayBlend;
        upperWeightLimit = (1f - modeBlend) * notAway;
        if (upperLayer >= 0)
            animator.SetLayerWeight(upperLayer, modeBlend * notAway);
        if (lowerLayer >= 0)
            animator.SetLayerWeight(lowerLayer, notAway);
    }

    // 기본 자세를 이 오브젝트 기준으로 저장한다. 오브젝트를 옮기거나 돌려도 그대로 맞는다.
    // Start는 첫 Animator 평가 전에 불리므로 Controller가 있어도 기준은 모델 기본 자세(T자세)다(명세 06 a19).
    private void CaptureRestPose(Animator animator)
    {
        Quaternion toLocal = Quaternion.Inverse(transform.rotation);

        bones = new Transform[Links.Length];
        restDir = new Vector3[Links.Length];
        restRot = new Quaternion[Links.Length];
        armRestLocal = new Quaternion[Links.Length];
        armTrackLocal = new Quaternion[Links.Length];
        hiddenTime = new float[Links.Length];
        downWeight = new float[Links.Length];
        System.Array.Fill(downWeight, 1f); // 시작은 Animator 자세(명세 06 a8)

        for (int i = 0; i < Links.Length; i++)
        {
            Transform bone = animator.GetBoneTransform(Links[i].Bone);
            Transform child = animator.GetBoneTransform(Links[i].Child);
            if (!bone || !child)
            {
                Debug.LogWarning($"[Humanoid] 뼈 없음: {Links[i].Bone} 또는 {Links[i].Child}. 이 뼈는 움직이지 않습니다.");
                continue;
            }

            bones[i] = bone;
            restDir[i] = toLocal * (child.position - bone.position);
            restRot[i] = toLocal * bone.rotation;
            armRestLocal[i] = armTrackLocal[i] = bone.localRotation;
        }

        // 상체: 척추 뼈 중 있는 것과, 기본 자세의 어깨선(왼위팔 → 오른위팔)을 저장한다.
        for (int k = 0; k < SpineBones.Length; k++)
        {
            spine[k] = animator.GetBoneTransform(SpineBones[k]); // Chest·UpperChest는 선택 뼈라 null일 수 있음
            if (spine[k])
            {
                spineRestRot[k] = toLocal * spine[k].rotation;
                spineRestLocal[k] = spineTrackLocal[k] = spine[k].localRotation;
                hasSpine = true;
            }
        }

        Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (hasSpine && leftArm && rightArm)
            shoulderRestFrameInv = Quaternion.Inverse(ShoulderFrame(toLocal * (rightArm.position - leftArm.position)));
        else
        {
            Debug.LogWarning("[Humanoid] 척추 또는 위팔 뼈가 없어 상체는 움직이지 않습니다.");
            hasSpine = false;
        }

        neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
        headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        if (neckBone)
        {
            neckRestRot = toLocal * neckBone.rotation;
            neckRestLocal = neckTrackLocal = neckBone.localRotation;
        }
        if (headBone)
        {
            headRestRot = toLocal * headBone.rotation;
            headRestLocal = headTrackLocal = headBone.localRotation;
        }
        headFrontInv = Quaternion.Inverse(FileIO.GetFaceFront);
        bodyFrontInv = Quaternion.Inverse(FileIO.GetBodyFront);

        leftRig = CaptureHand(animator, toLocal, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal);
        rightRig = CaptureHand(animator, toLocal, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal);
    }

    // HumanBodyBones에서 손가락 뼈는 엄지·검지·중지·약지·새끼 순서로 뿌리(Proximal)·중간·끝(Distal) 3개씩 이어져 있다.
    // firstFinger = LeftThumbProximal 또는 RightThumbProximal. 손가락 f, 마디 s의 뼈 = firstFinger + f*3 + s
    private static HumanBodyBones FingerBoneId(HumanBodyBones firstFinger, int f, int s) => firstFinger + f * 3 + s;

    // EHandParts에서 손가락 f의 첫 점: 엄지 1(cmc), 검지 5, 중지 9, 약지 13, 새끼 17. 마디 s = 점 (첫 점 + s) → (첫 점 + s + 1)
    private static int FingerPointBase(int f) => 1 + f * 4;

    private HandRig CaptureHand(Animator animator, Quaternion toLocal, HumanBodyBones handId, HumanBodyBones firstFinger)
    {
        var rig = new HandRig { Fingers = new FingerBone[15] };

        for (int f = 0; f < 5; f++)
        {
            for (int s = 0; s < 3; s++)
            {
                Transform bone = animator.GetBoneTransform(FingerBoneId(firstFinger, f, s));
                if (!bone)
                    continue;

                // 마디 방향: 다음 마디 뼈 → 없으면(끝 마디) 첫 자식 Transform → 없으면 부모에서 이어지는 방향
                Vector3 dir;
                Transform next = s < 2 ? animator.GetBoneTransform(FingerBoneId(firstFinger, f, s + 1)) : null;
                if (next)
                    dir = next.position - bone.position;
                else if (bone.childCount > 0)
                    dir = bone.GetChild(0).position - bone.position;
                else if (bone.parent)
                    dir = bone.position - bone.parent.position;
                else
                    continue;

                int i = f * 3 + s;
                rig.Fingers[i].Bone = bone;
                rig.Fingers[i].RestDir = toLocal * dir;
                rig.Fingers[i].RestRot = toLocal * bone.rotation;
                rig.Fingers[i].RestLocal = rig.Fingers[i].TrackLocal = bone.localRotation;
                rig.Fingers[i].From = FingerPointBase(f) + s;
                rig.Fingers[i].To = FingerPointBase(f) + s + 1;
            }
        }

        // 손 좌표계: 손목 → 중지 뿌리(앞), 새끼 뿌리 → 검지 뿌리(옆). 모델의 손가락 뿌리 뼈 위치로 잰다.
        Transform hand = animator.GetBoneTransform(handId);
        Transform index = animator.GetBoneTransform(FingerBoneId(firstFinger, 1, 0));
        Transform middle = animator.GetBoneTransform(FingerBoneId(firstFinger, 2, 0));
        Transform little = animator.GetBoneTransform(FingerBoneId(firstFinger, 4, 0));
        if (hand && index && middle && little)
        {
            rig.Hand = hand;
            rig.HandRestRot = toLocal * hand.rotation;
            rig.HandRestLocal = rig.HandTrackLocal = hand.localRotation;
            rig.HandRestFrameInv = Quaternion.Inverse(HandFrame(
                toLocal * (middle.position - hand.position),
                toLocal * (index.position - little.position)));
        }
        else
            Debug.LogWarning($"[Humanoid] {handId}: 손 또는 검지·중지·새끼 뿌리 뼈가 없어 손 뼈는 움직이지 않습니다.");

        return rig;
    }

    // 손 좌표계. 기본 자세와 트래킹에 같은 식을 쓰므로 위 방향 부호(손바닥/손등)는 결과에 영향이 없다.
    private static Quaternion HandFrame(Vector3 forward, Vector3 side)
    {
        Vector3 up = Vector3.Cross(forward, side);
        if (forward.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f)
            return Quaternion.identity;
        return Quaternion.LookRotation(forward, up);
    }

    // 어깨선 방향(캐릭터 왼쪽 → 오른쪽)으로 상체 좌표계를 만든다.
    // 위 방향은 세계 위(+y) 기준이라 좌우 기울기(roll)와 비틀림(yaw)만 담기고, 앞뒤 숙임(pitch)은 담기지 않는다.
    private static Quaternion ShoulderFrame(Vector3 right)
    {
        Vector3 forward = Vector3.Cross(right, Vector3.up); // 오른쪽 × 위 = 앞 (+z)
        if (forward.sqrMagnitude < 1e-8f)
            return Quaternion.identity; // 어깨선이 수직이면 계산 불가
        Vector3 up = Vector3.Cross(forward, right);          // 어깨선에 수직인 위
        return Quaternion.LookRotation(forward, up);
    }

    // 프레임을 받을 때마다 필터만 갱신한다. 뼈·위치 적용은 LateUpdate.
    private void OnBodyFrame(int frameId)
    {
        BodyReceiver receiver = BodyReceiver.Instance;
        BodyFrame frame = receiver.Frame;

        if (receiver.RestartCount != lastRestart) // 트래커 재시작
        {
            lastRestart = receiver.RestartCount;
            bodyFilter.Reset();
            rootFilter.Reset();
            leftHand.RequestReset();
            rightHand.RequestReset();
        }

        if (!frame.BodyDetected) // 놓치면 모든 점을 안 보임으로(팔은 내려감), 다시 잡히면 필터 초기화
        {
            System.Array.Clear(bodyVisible, 0, BodyPointCount);
            bodyFilter.Reset();
            rootFilter.Reset();
            leftHand.RequestReset();
            rightHand.RequestReset();
            return;
        }

        bodyFilter.Filter(frame.PosePosition, bodyPos, frame.TimestampMs, useFilter, minCutoff, beta);
        for (int i = 0; i < BodyPointCount; i++)
            bodyVisible[i] = frame.PoseVisibility[i] > visibleThreshold;

        UpdateRoot(frame);
        leftHand.Update(frame.LeftHandDetected, frame.LeftHand, frame.TimestampMs, useFilter, minCutoff, handBeta);
        rightHand.Update(frame.RightHandDetected, frame.RightHand, frame.TimestampMs, useFilter, minCutoff, handBeta);
    }

    // 루트 위치: 유효한 프레임만 필터에 넣고, 무효면 이전 위치 유지(명세 07 4.3g)
    private void UpdateRoot(BodyFrame frame)
    {
        if (!frame.RootValid)
            return;

        rootPos = rootFilter.Filter(frame.Root, frame.TimestampMs, useFilter || useRootFilter, minCutoff, beta);
        hasRoot = true;

        if (needOrigin)
        {
            rootOrigin = rootPos;
            needOrigin = false;
            Debug.Log("[Humanoid] 루트 원점을 잡았습니다.");
        }
    }

    // 지금 자리를 원점으로 다시 잡는다(다음 유효 루트 값에서 적용). 단축키·Controller가 부른다.
    [ContextMenu("Recenter (루트 원점 다시 잡기)")]
    public void Recenter()
    {
        needOrigin = true;
    }

    // 지금 머리 자세를 정면으로 저장한다. 모니터를 보며 누른다
    [ContextMenu("Recenter Head (머리 정면 저장)")]
    public void RecenterHead()
    {
        FaceReceiver face = FaceReceiver.Instance;
        if (!face || face.State != EReceiveState.Receiving || !face.Frame.Tracking)
        {
            SocketManager.Report("warn", "[Humanoid] 얼굴을 추적 중일 때만 정면을 저장할 수 있습니다."); // 명세 01 §3.6j
            return;
        }
        Quaternion front = face.Frame.HeadRotation;
        headFrontInv = Quaternion.Inverse(front);
        FileIO.SaveFaceFront(front);
        Debug.Log("[Humanoid] 머리 정면을 저장했습니다.");
    }

    // 기본 자세의 어깨선은 +x(ShoulderFrame = identity)이므로, 지금 어깨선 좌표계가 곧 카메라의 어긋남이다
    [ContextMenu("Recenter Body (몸 정면 저장)")]
    public void RecenterBody()
    {
        int l = (int)EBodyParts.left_shoulder;
        int r = (int)EBodyParts.right_shoulder;
        Vector3 right = bodyPos[r] - bodyPos[l];
        if (!bodyVisible[l] || !bodyVisible[r] || right.sqrMagnitude < 1e-8f)
        {
            SocketManager.Report("warn", "[Humanoid] 두 어깨가 보일 때만 몸 정면을 저장할 수 있습니다."); // 명세 01 §3.6j
            return;
        }
        Quaternion front = ShoulderFrame(right);
        bodyFrontInv = Quaternion.Inverse(front);
        FileIO.SaveBodyFront(front);
        Debug.Log("[Humanoid] 몸 정면을 저장했습니다.");
    }

    bool ICalibration.RootLocked
    {
        get => lockRoot;
        set => lockRoot = value;
    }

    EUpperMode ICalibration.UpperMode
    {
        get => upperMode;
        set => upperMode = value;
    }

    bool ICalibration.Away
    {
        get => manualAway;
        set => manualAway = value;
    }

    StanceKey[] ICalibration.StanceKeys
    {
        get => stanceKeys;
        set
        {
            stanceKeys = value;
            SetStance(0);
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
        ApplyMode(); // Animator 평가 전에 레이어 가중치를 넣는다

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (bodyRecenterKey != Key.None && keyboard[bodyRecenterKey].wasPressedThisFrame)
            RecenterBody();

        if (recenterKey != Key.None && keyboard[recenterKey].wasPressedThisFrame)
            Recenter();

        if (headRecenterKey != Key.None && keyboard[headRecenterKey].wasPressedThisFrame)
            RecenterHead();

        if (lockRootKey != Key.None && keyboard[lockRootKey].wasPressedThisFrame)
        {
            lockRoot = !lockRoot;
            Debug.Log($"[Humanoid] 루트 이동 {(lockRoot ? "고정" : "해제")}");
        }
    }

    // Animator가 자세를 계산한 뒤에 덮어쓰도록 LateUpdate에서 적용한다.
    private void LateUpdate()
    {
        // 프레임 시간과 무관하게 같은 속도로 따라가는 지수 보간 비율
        poseLerp = poseSmoothTime > 0f ? 1f - Mathf.Exp(-Time.deltaTime / poseSmoothTime) : 1f;

        Quaternion space = transform.rotation;
        bodyLost = IsBodyLost();
        UpdateStance(); // 게임 입력은 SocketManager.Update에서 갱신되므로 LateUpdate에서 읽는다(명세 07 4.5k)

        ApplyRoot(space);

        // 상체를 팔보다 먼저 돌린다. 팔은 상체의 자식이라, 팔을 먼저 놓고 상체를 돌리면 팔이 한 번 더 돌아간다.
        ApplySpine(space);

        ApplyHead(space);

        ApplyArms(space);

        // 손은 아래팔의 자식이라 팔 다음에 적용한다.
        // 손목 점이 안 보이면 팔이 멈춰 있으므로 손도 함께 멈춘다(이슈 #2)
        ApplyHand(leftRig, leftHand, space, !bodyLost && bodyVisible[(int)EBodyParts.left_wrist]);
        ApplyHand(rightRig, rightHand, space, !bodyLost && bodyVisible[(int)EBodyParts.right_wrist]);
    }

    // 안 보이는 동안의 트래킹 자세는 부모 기준으로 두므로 팔이 움직여도 손이 아래팔에 붙어 간다.
    private void ApplyHand(HandRig rig, HandTrack track, Quaternion space, bool wristVisible)
    {
        if (rig == null)
            return;

        bool visible = track.Visible && wristVisible;
        float step = Time.deltaTime / armDownDuration;
        if (visible)
        {
            rig.HiddenTime = 0f;
            rig.AnimWeight = Mathf.MoveTowards(rig.AnimWeight, 0f, step);
        }
        else
        {
            rig.HiddenTime += Time.deltaTime;
            if (rig.HiddenTime > armDownDelay)
                rig.AnimWeight = Mathf.MoveTowards(rig.AnimWeight, 1f, step);
        }
        float weight = (1f - Mathf.SmoothStep(0f, 1f, rig.AnimWeight)) * upperWeightLimit;

        Vector3[] p = track.Pos; // 손목 원점, 캐릭터 기준

        // 손 회전(기본 자세 → 트래킹). 손 뼈가 없으면 identity
        Quaternion handDelta = Quaternion.identity;
        if (rig.Hand)
        {
            Quaternion target = Quaternion.identity;
            if (visible)
            {
                Vector3 forward = bodyFrontInv * (p[(int)EHandParts.middle_finger_mcp] - p[(int)EHandParts.wrist]);
                Vector3 side = bodyFrontInv * (p[(int)EHandParts.index_finger_mcp] - p[(int)EHandParts.pinky_mcp]);
                handDelta = HandFrame(forward, side) * rig.HandRestFrameInv;
                target = space * (handDelta * rig.HandRestRot);
            }
            if (applyHands)
                BlendBone(rig.Hand, ref rig.HandTrackLocal, rig.HandRestLocal, visible, target, weight);
        }

        if (!applyFingers)
            return;

        // 뿌리 → 끝 순서로 적용한다. 각 마디에 절대 회전을 넣으므로 부모 마디의 영향은 덮어써진다.
        for (int i = 0; i < rig.Fingers.Length; i++)
        {
            ref FingerBone finger = ref rig.Fingers[i];
            if (!finger.Bone)
                continue;
            bool hasTarget = false;
            Quaternion target = Quaternion.identity;
            if (visible)
            {
                Vector3 dir = bodyFrontInv * (p[finger.To] - p[finger.From]);
                if (dir.sqrMagnitude >= 1e-10f)
                {
                    // 손 회전을 먼저 적용한 자세에서 출발해 남은 방향 차이만 더한다.
                    // 기본 자세에서 바로 돌리면 손의 비틀림(roll)을 물려받지 못해 마디 메시가 꼬인다.
                    Vector3 handRestDir = handDelta * finger.RestDir;
                    target = space * (Quaternion.FromToRotation(handRestDir, dir) * handDelta * finger.RestRot);
                    hasTarget = true;
                }
            }
            BlendBone(finger.Bone, ref finger.TrackLocal, finger.RestLocal, hasTarget, target, weight);
        }
    }

    // 보이는 뼈는 트래킹 방향으로, 오래 안 보인 뼈는 Animator 자세로. 둘 사이는 downWeight로 섞는다.
    private void ApplyArms(Quaternion space)
    {
        float step = Time.deltaTime / armDownDuration;

        for (int i = 0; i < Links.Length; i++)
        {
            if (!bones[i])
                continue;

            int from = (int)Links[i].From;
            int to = (int)Links[i].To;
            bool hasTarget = false;
            Quaternion target = Quaternion.identity;
            if (!bodyLost && bodyVisible[from] && bodyVisible[to]) // 보이지 않는 점은 추측값이라 쓰지 않음
            {
                Vector3 dir = bodyFrontInv * (bodyPos[to] - bodyPos[from]); // 캐릭터 기준 좌표
                if (dir.sqrMagnitude >= 1e-8f)
                {
                    // 기본 자세 방향을 트래킹 방향으로 돌리는 최소 회전. 뼈 축 비틀림(roll)은 반영되지 않는다.
                    target = space * (Quaternion.FromToRotation(restDir[i], dir) * restRot[i]);
                    hasTarget = true;
                }
                hiddenTime[i] = 0f;
                downWeight[i] = Mathf.MoveTowards(downWeight[i], 0f, step);
            }
            else
            {
                hiddenTime[i] += Time.deltaTime;
                if (hiddenTime[i] > armDownDelay)
                    downWeight[i] = Mathf.MoveTowards(downWeight[i], 1f, step);
            }

            float weight = (1f - Mathf.SmoothStep(0f, 1f, downWeight[i])) * upperWeightLimit;
            BlendBone(bones[i], ref armTrackLocal[i], armRestLocal[i], hasTarget, target, weight);
        }
    }

    // rootTarget을 "배치한 자리 + (루트 위치 − 원점) × rootScale"로 옮긴다. 이동량은 캐릭터 기준이라
    // 캐릭터 회전으로 세계 방향으로 바꾼 뒤, rootTarget 부모의 좌표로 바꿔 넣는다. 단위는 미터.
    private void ApplyRoot(Quaternion space)
    {
        if (!rootTarget)
            return;
        if (!lockRoot && (!hasRoot || needOrigin))
            return;

        Vector3 move = lockRoot ? Vector3.zero : Vector3.Scale(bodyFrontInv * (rootPos - rootOrigin), rootScale);

        // 목표에서 rootDeadZone 넘게 벗어날 때만 목표를 옮기고, 실제 위치는 목표를 천천히 따라간다.
        // 0.1 격자로 끊으면 경계값(0.849 ↔ 0.851)에서 목표가 오가므로 데드존을 쓴다.
        if (lockRoot || (move - rootMoveTarget).sqrMagnitude > rootDeadZone * rootDeadZone)
            rootMoveTarget = move;
        rootMoveCurrent = Vector3.SmoothDamp(rootMoveCurrent, rootMoveTarget, ref rootMoveVelocity, rootSmoothTime);

        Vector3 offsetWorld = space * rootMoveCurrent;
        Transform parent = rootTarget.parent;
        Vector3 offsetLocal = parent ? Quaternion.Inverse(parent.rotation) * offsetWorld : offsetWorld;
        rootTarget.localPosition = rootTargetBase + offsetLocal;
    }

    // 어깨선 회전(delta)을 척추 뼈들에 나눠 준다. 자식 뼈는 부모 회전을 물려받으므로
    // 각 뼈에 "그 뼈까지의 누적 비중"만큼 돌린 절대 회전을 넣는다. 맨 위 뼈는 delta 전체가 된다.
    // 어깨가 안 보이면 팔처럼 armDownDelay 뒤 Animator 자세로 간다(명세 06 a8).
    private void ApplySpine(Quaternion space)
    {
        if (!hasSpine)
            return;

        int l = (int)EBodyParts.left_shoulder;
        int r = (int)EBodyParts.right_shoulder;
        bool visible = !bodyLost && bodyVisible[l] && bodyVisible[r];
        Quaternion delta = Quaternion.identity;
        if (visible)
        {
            Vector3 right = bodyFrontInv * (bodyPos[r] - bodyPos[l]); // 미러 후 캐릭터 기준: 왼어깨 → 오른어깨 = +x 쪽
            if (right.sqrMagnitude < 1e-8f)
                visible = false;
            else
            {
                delta = ShoulderFrame(right) * shoulderRestFrameInv; // 기본 어깨선 → 트래킹 어깨선
                delta = Quaternion.Slerp(Quaternion.identity, delta, chestWeight);
            }
        }

        float step = Time.deltaTime / armDownDuration;
        if (visible)
        {
            spineHiddenTime = 0f;
            spineDownWeight = Mathf.MoveTowards(spineDownWeight, 0f, step);
        }
        else
        {
            spineHiddenTime += Time.deltaTime;
            if (spineHiddenTime > armDownDelay)
                spineDownWeight = Mathf.MoveTowards(spineDownWeight, 1f, step);
        }
        float weight = (1f - Mathf.SmoothStep(0f, 1f, spineDownWeight)) * upperWeightLimit;

        float total = 0f;
        for (int k = 0; k < spine.Length; k++)
        {
            if (spine[k])
                total += SpineWeight(k);
        }
        if (total <= 0f)
            return;

        float cumulative = 0f;
        for (int k = 0; k < spine.Length; k++)
        {
            if (!spine[k])
                continue;
            cumulative += SpineWeight(k) / total;
            Quaternion target = space * (Quaternion.Slerp(Quaternion.identity, delta, cumulative) * spineRestRot[k]);
            BlendBone(spine[k], ref spineTrackLocal[k], spineRestLocal[k], visible, target, weight);
        }
    }

    private void ApplyHead(Quaternion space)
    {
        FaceReceiver face = FaceReceiver.Instance;
        if (!applyHead || !headBone || !face || face.State == EReceiveState.None)
            return;

        if (!IsFaceLost())
        {
            // 폰 카메라 기준 → 캐릭터 기준: y 180° 차이라 x·z 부호를 바꾼다(2026-11-24 실측: 위아래 반대였음)
            Quaternion q = headFrontInv * face.Frame.HeadRotation;
            headLast = new Quaternion(-q.x, q.y, -q.z, q.w);
            headLostTime = 0f;
            headReturnWeight = Mathf.MoveTowards(headReturnWeight, 0f, Time.deltaTime / headReturnDuration);
        }
        else
        {
            headLostTime += Time.deltaTime;
            if (headLostTime > headHoldTime)
                headReturnWeight = Mathf.MoveTowards(headReturnWeight, 1f, Time.deltaTime / headReturnDuration);
        }

        // Face 가중치: 끊기면 Animator 머리 자세로(명세 06 a17)
        float weight = (1f - Mathf.SmoothStep(0f, 1f, headReturnWeight)) * faceWeightLimit * (1f - awayBlend);
        if (neckBone)
            BlendBone(neckBone, ref neckTrackLocal, neckRestLocal, true, space * (Quaternion.Slerp(Quaternion.identity, headLast, neckWeight) * neckRestRot), weight);
        BlendBone(headBone, ref headTrackLocal, headRestLocal, true, space * (headLast * headRestRot), weight);
    }

    // 트래킹 자세(부모 기준)를 스무딩해 따로 보관하고, 이번 프레임 Animator 자세와 w로 섞어 넣는다(명세 06 a7·a18).
    // 뼈를 쓰기 전의 localRotation이 Animator 자세다. Controller가 비어 있으면 Animator가 뼈를 안 쓰므로 기본 자세를 쓴다(명세 02 m5).
    private void BlendBone(Transform bone, ref Quaternion trackLocal, Quaternion restLocal, bool hasTarget, Quaternion targetWorld, float weight)
    {
        if (hasTarget)
        {
            Quaternion targetLocal = Quaternion.Inverse(bone.parent.rotation) * targetWorld;
            trackLocal = poseLerp >= 1f ? targetLocal : Quaternion.Slerp(trackLocal, targetLocal, poseLerp);
        }
        Quaternion anim = animator.runtimeAnimatorController != null ? bone.localRotation : restLocal;
        bone.localRotation = weight >= 1f ? trackLocal : Quaternion.Slerp(anim, trackLocal, weight);
    }

    private float SpineWeight(int k) =>
        spineWeights != null && k < spineWeights.Length ? Mathf.Max(0f, spineWeights[k]) : 0f;
}
