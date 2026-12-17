using UnityEngine;

// 모션 구성 에셋. 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(명세 08 c10·c11, 06 a5, 02 m26b).
[CreateAssetMenu(fileName = "MotionProfile", menuName = "Vishamos/Motion Profile")]
public class MotionProfile : ScriptableObject
{
    public enum EArmIKTarget { planar, direction3D }

    [Tooltip("tracking = Face·Body 트래킹(CharacterPreset의 trackingMotion 칸), game = 게임컴 입력으로 걷기·에임·동작(animatorMotion 칸)")]
    [SerializeField] private ECharacterMode mode = ECharacterMode.tracking;
    [Tooltip("기본 Animator Controller. 비우면 모델 프리팹의 것을 쓴다")]
    [SerializeField] private RuntimeAnimatorController controller;

    [Header("필터 (One Euro)")]
    [Tooltip("몸 점·루트·손 떨림 필터. 끄면 받은 값 그대로")]
    [SerializeField] private bool useFilter = false;
    [Tooltip("useFilter가 꺼져 있어도 루트만 거른다")]
    [SerializeField] private bool useRootFilter = false;
    [Tooltip("작을수록 떨림이 줄고 느려진다")]
    [SerializeField] [Range(0.01f, 5f)] private float minCutoff = 1f;
    [Tooltip("클수록 빠른 움직임을 덜 늦춘다(몸 점·루트)")]
    [SerializeField] [Range(0f, 10f)] private float beta = 0f;
    [Tooltip("손 점용 beta")]
    [SerializeField] [Range(0f, 10f)] private float handBeta = 0f;

    [Header("몸 점·팔 놓침")]
    [Tooltip("visibility가 이 값을 넘는 점만 쓴다. 0.5 근처는 추측값이라 크게 튄다")]
    [SerializeField] [Range(0f, 1f)] private float visibleThreshold = 0.65f;
    [Tooltip("안 보인 뒤 Animator 자세로 가기 시작할 때까지(초)")]
    [SerializeField] [Min(0f)] private float armDownDelay = 0.5f;
    [Tooltip("Animator 자세로 가기·돌아오기에 걸리는 시간(초)")]
    [SerializeField] [Min(0.01f)] private float armDownDuration = 0.5f;

    [Header("상체·손")]
    [Tooltip("상체 회전을 얼마나 반영할지(0 = 고정)")]
    [SerializeField] [Range(0f, 1f)] private float chestWeight = 1f;
    [Tooltip("척추 뼈별 비중(Spine, Chest, UpperChest 순). 모델에 없는 뼈는 빼고 나머지로 다시 나눈다")]
    [SerializeField] private float[] spineWeights = { 0.3f, 0.35f, 0.35f };
    [Tooltip("손 뼈(손목) 회전")]
    [SerializeField] private bool applyHands = true;
    [Tooltip("손가락 마디 회전")]
    [SerializeField] private bool applyFingers = true;

    [Header("아래팔 트위스트본")]
    [Tooltip("손의 아래팔 축 비틀림 중 트위스트본이 받는 비율(명세 02 m17)")]
    [SerializeField] [Range(0f, 1f)] private float twistRatio = 0.5f;

    [Header("머리 (Face)")]
    [Tooltip("Face 머리 회전 적용")]
    [SerializeField] private bool applyHead = true;
    [Tooltip("머리 회전 중 목이 받는 비율. 나머지는 Head")]
    [SerializeField] [Range(0f, 1f)] private float neckWeight = 0.4f;
    [Tooltip("tracking만. 목 옆으로 밀기 세기(명세 02 m15a). 0이면 끔")]
    [SerializeField] [Range(0f, 3f)] private float neckShiftWeight = 1f;
    [Tooltip("목 옆으로 밀기 최대 각도")]
    [SerializeField] [Range(0f, 45f)] private float neckShiftMaxAngle = 30f;
    [Tooltip("머리 이동에서 상체 이동(Body 루트)을 빼는 비율. 상체만 옮길 때 목이 같은 쪽으로 밀리면 키우고, 반대쪽으로 밀리면 줄인다")]
    [SerializeField] [Range(0f, 2f)] private float neckShiftBodyWeight = 1f;
    [Tooltip("이보다 작은 이동(m)은 무시한다")]
    [SerializeField] [Range(0f, 0.05f)] private float neckShiftDeadZone = 0.01f;
    [Tooltip("목 밀기가 따라가는 시간(초). 상체를 빨리 옮길 때 목이 튀면 키운다")]
    [SerializeField] [Range(0f, 0.5f)] private float neckShiftSmoothTime = 0.1f;
    [Tooltip("고개를 좌우로 돌릴 때 얼굴이 옆으로 움직인 만큼을 빼는 길이(m). 돌린 쪽으로 목이 밀리면 키우고, 반대쪽으로 밀리면 줄인다")]
    [SerializeField] [Range(0f, 0.3f)] private float neckShiftTurnLength = 0.08f;
    [Tooltip("고개를 갸웃할 때 얼굴이 옆으로 움직인 만큼을 빼는 길이(m). 갸웃할 때 목이 같은 쪽으로 더 밀리면 키우고, 반대쪽으로 밀리면 줄인다")]
    [SerializeField] [Range(0f, 0.3f)] private float neckShiftTiltLength = 0.15f;
    [Tooltip("game만. 0이면 머리가 에임만 따른다(명세 06 a39-1)")]
    [SerializeField] [Range(0f, 1f)] private float gameHeadFaceWeight = 1f;

    [Header("루트 위치")]
    [Tooltip("축별 이동 배율. 0이면 그 축 이동을 끈다")]
    [SerializeField] private Vector3 rootScale = Vector3.one;
    [Tooltip("목표에서 이만큼(m, 배율 적용 후) 벗어나야 목표를 옮긴다")]
    [SerializeField] [Min(0f)] private float rootDeadZone = 0.1f;
    [Tooltip("목표까지 따라가는 시간(초)")]
    [SerializeField] [Min(0.01f)] private float rootSmoothTime = 0.3f;

    [Header("팔 IK 테스트 (명세 02 m28∼m34). tracking 캐릭터만. 값은 매 프레임 읽으므로 플레이 중 조절 가능")]
    [Tooltip("켜면 FK 뒤에 팔을 화면 평면 투본 IK로 다시 맞춘다")]
    [SerializeField] private bool armIK = false;
    [Tooltip("planar: 화면 평면 위치 + 팔꿈치 각도로 앞뒤 추정. direction3D: 사람 3D 방향 × 뻗은 비율(명세 02 m30f·m30g)")]
    [SerializeField] private EArmIKTarget armIKTarget = EArmIKTarget.direction3D;
    [Tooltip("사람 팔 길이(어깨→손목, m). 사람 손 위치를 캐릭터 팔 길이로 옮기는 비율의 기준")]
    [SerializeField] [Min(0.01f)] private float personArmLength = 0.55f;
    [Tooltip("손이 어깨에서 이 비율(팔 길이 대비)보다 가까우면 defaultElbowAngle")]
    [SerializeField] [Range(0f, 1f)] private float nearReach = 0.3f;
    [Tooltip("손이 어깨에서 이 비율보다 멀면 데이터 팔꿈치 각도. 사이는 섞는다")]
    [SerializeField] [Range(0f, 1f)] private float farReach = 0.8f;
    [Tooltip("어깨 가까이에서도 데이터 팔꿈치 각도를 이 비율 이상 섞는다(0 = 가까우면 기본 각도만, 명세 02 m30d·m30e)")]
    [SerializeField] [Range(0f, 1f)] private float nearDataWeight = 0f;
    [Tooltip("손이 어깨와 가까울 때 팔꿈치 굽힘 각도(0 = 곧은 팔)")]
    [SerializeField] [Range(0f, 180f)] private float defaultElbowAngle = 90f;

    [Tooltip("손이 어깨선보다 충분히 올라갔을 때의 기본 팔꿈치 각도(명세 02 m37)")]
    [SerializeField] [Range(0f, 180f)] private float highElbowAngle = 45f;
    [Tooltip("손목이 어깨선 위로 이 비율(팔 길이 대비)만큼 올라가면 highElbowAngle")]
    [SerializeField] [Range(0.01f, 1f)] private float highReach = 0.3f;
    [Tooltip("팔꿈치·아래팔이 BodyColliderShape 안에 들어가면 팔꿈치를 돌려 빼는 최대 각(도). 0이면 끔(명세 02 m37d)")]
    [SerializeField] [Range(0f, 180f)] private float elbowSwivelMax = 90f;

    [Header("책상 아래 팔 (명세 02 m36). 모든 tracking 캐릭터. 0이면 끔")]
    [Tooltip("손목이 어깨보다 이 비율 × personArmLength 넘게 아래면 그 팔 전체를 놓침으로 본다")]
    [SerializeField] [Min(0f)] private float deskDrop = 0.6f;
    [Tooltip("놓친 뒤 손목이 이 비율보다 위로 올라오면 다시 잡는다")]
    [SerializeField] [Min(0f)] private float deskRecover = 0.5f;

    [Header("손가락 마디 최소 길이 (명세 02 m38). 0이면 끔")]
    [Tooltip("뿌리·중간 마디 길이가 손목→중지 뿌리 거리의 이 비율보다 짧으면 z를 늘려 맞춘다")]
    [SerializeField] [Min(0f)] private float fingerMinSeg = 0f;
    [Tooltip("끝마디 최소 길이 비율")]
    [SerializeField] [Min(0f)] private float fingerTipMinSeg = 0f;

    [Header("손가락 관절 제한 (명세 02 m39). 끄면 m21 그대로")]
    [Tooltip("검지·중지·약지·새끼 마디를 굽힘 방향(과 뿌리의 제한된 벌림)으로만 돌린다. 엄지는 제외")]
    [SerializeField] private bool fingerHinge = true;
    [Tooltip("뿌리 마디가 뒤로 젖혀지는 최대 각(도)")]
    [SerializeField] [Range(0f, 90f)] private float fingerRootBack = 20f;
    [Tooltip("뿌리 마디 최대 굽힘(도)")]
    [SerializeField] [Range(0f, 180f)] private float fingerRootMaxBend = 90f;
    [Tooltip("뿌리 마디 좌우 벌림 최대 각(도)")]
    [SerializeField] [Range(0f, 90f)] private float fingerSpread = 20f;
    [Tooltip("중간 마디 최대 굽힘(도)")]
    [SerializeField] [Range(0f, 180f)] private float fingerMidMaxBend = 110f;
    [Tooltip("끝마디 최대 굽힘(도)")]
    [SerializeField] [Range(0f, 180f)] private float fingerTipMaxBend = 80f;
    [Tooltip("중간 마디 굽힘 배율(명세 02 m39f). 1 = 그대로. 곱한 뒤 최대 굽힘으로 자른다")]
    [SerializeField] [Range(1f, 3f)] private float fingerMidBendGain = 1f;
    [Tooltip("끝마디 굽힘 배율. 1 = 그대로")]
    [SerializeField] [Range(1f, 3f)] private float fingerTipBendGain = 1f;

    [Header("제스처 (명세 13). tracking만. 값은 매 프레임 읽으므로 플레이 중 조절 가능")]
    [Tooltip("네 손가락이 모두 이 굽힘 각의 합(도) 이상이면 주먹(g7). 검지 펴기에서 나머지 세 손가락에도 쓴다(g5b)")]
    [SerializeField] [Range(0f, 270f)] private float fistBend = 150f;
    [Tooltip("네 손가락이 모두 이 굽힘 각의 합(도) 이하이면 손 펼치기(g7). 검지 펴기에서 검지에도 쓴다(g5b)")]
    [SerializeField] [Range(0f, 270f)] private float openBend = 80f;
    [Tooltip("인정된 모양을 유지하는 여유 각(도). 경계에서 눌림·뗌이 반복되는 것을 막는다(g8)")]
    [SerializeField] [Range(0f, 90f)] private float bendMargin = 30f;
    [Tooltip("새 판정이 이 시간(초) 이어지면 인정한다(g9)")]
    [SerializeField] [Min(0f)] private float gestureHold = 0.15f;
    [Tooltip("손이 안 보인 채 이 시간(초) 이어지면 모양을 없음으로 바꾼다(g11)")]
    [SerializeField] [Min(0f)] private float gestureLost = 0.3f;
    [Tooltip("켜면 인정된 모양이 바뀔 때 손·모양·굽힘 각을 Unity 로그에 남긴다(g14). 기준값을 맞출 때 쓴다")]
    [SerializeField] private bool logGesture = false;

    public ECharacterMode Mode => mode;
    public RuntimeAnimatorController Controller => controller;
    public bool UseFilter => useFilter;
    public bool UseRootFilter => useRootFilter;
    public float MinCutoff => minCutoff;
    public float Beta => beta;
    public float HandBeta => handBeta;
    public float VisibleThreshold => visibleThreshold;
    public float ArmDownDelay => armDownDelay;
    public float ArmDownDuration => armDownDuration;
    public float ChestWeight => chestWeight;
    public float[] SpineWeights => spineWeights;
    public bool ApplyHands => applyHands;
    public bool ApplyFingers => applyFingers;
    public float TwistRatio => twistRatio;
    public bool ApplyHead => applyHead;
    public float NeckWeight => neckWeight;
    public float NeckShiftWeight => neckShiftWeight;
    public float NeckShiftMaxAngle => neckShiftMaxAngle;
    public float NeckShiftBodyWeight => neckShiftBodyWeight;
    public float NeckShiftDeadZone => neckShiftDeadZone;
    public float NeckShiftSmoothTime => neckShiftSmoothTime;
    public float NeckShiftTurnLength => neckShiftTurnLength;
    public float NeckShiftTiltLength => neckShiftTiltLength;
    public float GameHeadFaceWeight => gameHeadFaceWeight;
    public Vector3 RootScale => rootScale;
    public float RootDeadZone => rootDeadZone;
    public float RootSmoothTime => rootSmoothTime;
    public bool ArmIK => armIK;
    public EArmIKTarget ArmIKTarget => armIKTarget;
    public float PersonArmLength => personArmLength;
    public float NearReach => nearReach;
    public float FarReach => farReach;
    public float NearDataWeight => Mathf.Clamp01(nearDataWeight);
    public float DefaultElbowAngle => defaultElbowAngle;
    public float HighElbowAngle => highElbowAngle;
    public float HighReach => highReach;
    public float ElbowSwivelMax => elbowSwivelMax;
    public float DeskDrop => deskDrop;
    public float DeskRecover => deskRecover;
    public float FingerMinSeg => fingerMinSeg;
    public float FingerTipMinSeg => fingerTipMinSeg;
    public bool FingerHinge => fingerHinge;
    public float FingerRootBack => fingerRootBack;
    public float FingerRootMaxBend => fingerRootMaxBend;
    public float FingerSpread => fingerSpread;
    public float FingerMidMaxBend => fingerMidMaxBend;
    public float FingerTipMaxBend => fingerTipMaxBend;
    public float FingerMidBendGain => fingerMidBendGain;
    public float FingerTipBendGain => fingerTipBendGain;
    public float FistBend => fistBend;
    public float OpenBend => openBend;
    public float BendMargin => bendMargin;
    public float GestureHold => gestureHold;
    public float GestureLost => gestureLost;
    public bool LogGesture => logGesture;
}
