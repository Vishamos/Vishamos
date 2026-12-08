using UnityEngine;

// 모션 구성 에셋. 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(명세 08 c10·c11, 06 a5·a34·a35·a43).
[CreateAssetMenu(fileName = "MotionProfile", menuName = "Vishamos/Motion Profile")]
public class MotionProfile : ScriptableObject
{
    [Tooltip("tracking = Face·Body 트래킹(CharacterPreset의 trackingMotion 칸), game = 게임컴 입력으로 걷기·에임·동작(animatorMotion 칸)")]
    [SerializeField] private ECharacterMode mode = ECharacterMode.tracking;
    [Tooltip("기본 Animator Controller. 비우면 모델 프리팹의 것을 쓴다")]
    [SerializeField] private RuntimeAnimatorController controller;
    [Tooltip("입력을 받으면 Animator 상태를 재생하는 동작 목록. 컨트롤러가 action_keys를 보내면 그 목록이 대신 쓰이고 저장된다")]
    [SerializeField] private GameInputMotion.ActionEntry[] actions = new GameInputMotion.ActionEntry[0];
    [Tooltip("입력을 받으면 구성을 바꾸는 목록. 컨트롤러가 set_keys를 보내면 그 목록이 대신 쓰이고 저장된다")]
    [SerializeField] private GameInputMotion.SetKeyEntry[] setKeys = new GameInputMotion.SetKeyEntry[0];
    [Tooltip("방향별 걷기 키. 컨트롤러가 move_keys를 보내면 그 값이 대신 쓰이고 저장된다")]
    [SerializeField] private GameInputMotion.MoveKeyMap moveKeys = new GameInputMotion.MoveKeyMap
    {
        forward = new[] { 87 }, // W
        back = new[] { 83 },    // S
        left = new[] { 65 },    // A
        right = new[] { 68 },   // D
    };

    [Header("팔 IK 테스트 (명세 02 m28∼m34). tracking 캐릭터만. 값은 매 프레임 읽으므로 플레이 중 조절 가능")]
    [Tooltip("켜면 FK 뒤에 팔을 화면 평면 투본 IK로 다시 맞춘다")]
    [SerializeField] private bool armIK = false;
    [Tooltip("사람 팔 길이(어깨→손목, m). 사람 손 위치를 캐릭터 팔 길이로 옮기는 비율의 기준")]
    [SerializeField] [Min(0.01f)] private float personArmLength = 0.55f;
    [Tooltip("손이 어깨에서 이 비율(팔 길이 대비)보다 가까우면 defaultElbowAngle")]
    [SerializeField] [Range(0f, 1f)] private float nearReach = 0.3f;
    [Tooltip("손이 어깨에서 이 비율보다 멀면 데이터 팔꿈치 각도. 사이는 섞는다")]
    [SerializeField] [Range(0f, 1f)] private float farReach = 0.8f;
    [Tooltip("손이 어깨와 가까울 때 팔꿈치 굽힘 각도(0 = 곧은 팔)")]
    [SerializeField] [Range(0f, 180f)] private float defaultElbowAngle = 90f;

    [Tooltip("손이 어깨선보다 충분히 올라갔을 때의 기본 팔꿈치 각도(명세 02 m37)")]
    [SerializeField] [Range(0f, 180f)] private float highElbowAngle = 45f;
    [Tooltip("손목이 어깨선 위로 이 비율(팔 길이 대비)만큼 올라가면 highElbowAngle")]
    [SerializeField] [Range(0.01f, 1f)] private float highReach = 0.3f;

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

    public ECharacterMode Mode => mode;
    public RuntimeAnimatorController Controller => controller;
    public GameInputMotion.ActionEntry[] Actions => actions;
    public GameInputMotion.SetKeyEntry[] SetKeys => setKeys;
    public GameInputMotion.MoveKeyMap MoveKeys => moveKeys;
    public bool ArmIK => armIK;
    public float PersonArmLength => personArmLength;
    public float NearReach => nearReach;
    public float FarReach => farReach;
    public float DefaultElbowAngle => defaultElbowAngle;
    public float HighElbowAngle => highElbowAngle;
    public float HighReach => highReach;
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
}
