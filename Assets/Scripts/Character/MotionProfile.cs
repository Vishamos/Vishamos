using UnityEngine;

// 모션 구성 에셋. 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(명세 08 c10·c11, 06 a5·a34·a35·a43).
[CreateAssetMenu(fileName = "MotionProfile", menuName = "Vishamos/Motion Profile")]
public class MotionProfile : ScriptableObject
{
    [Tooltip("tracking = 대화 캐릭터(Face·Body 트래킹), game = 게임 캐릭터(게임컴 입력으로 걷기·에임·동작)")]
    [SerializeField] private ECharacterMode mode = ECharacterMode.tracking;
    [Tooltip("기본 Animator Controller. 비우면 모델 프리팹의 것을 쓴다")]
    [SerializeField] private RuntimeAnimatorController controller;
    [Tooltip("구성(맨손·검·총)마다 통째로 바꿔 끼우는 Animator Controller(일반 또는 Override). 구성 1 = 첫 항목. 구성 0은 기본 Controller")]
    [SerializeField] private RuntimeAnimatorController[] animSets = new RuntimeAnimatorController[0];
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

    // 명세 08 c19: 에디터가 구성(0 = 기본 Controller, 1+ = animSets)마다 모아 둔 (레이어, 상태) 이름. 빌드에서는 Controller를 읽을 수 없어 저장해 둔다
    [System.Serializable]
    public class ActionName
    {
        public string layer;
        public string state;
    }

    [System.Serializable]
    public class SetActionNames
    {
        public ActionName[] names = new ActionName[0];
    }

    [HideInInspector]
    [SerializeField] private SetActionNames[] collectedSets = new SetActionNames[0];

    public ECharacterMode Mode => mode;
    public RuntimeAnimatorController Controller => controller;
    public RuntimeAnimatorController[] AnimSets => animSets;
    public GameInputMotion.ActionEntry[] Actions => actions;
    public GameInputMotion.SetKeyEntry[] SetKeys => setKeys;
    public GameInputMotion.MoveKeyMap MoveKeys => moveKeys;
    public SetActionNames[] CollectedSets => collectedSets;
}
