using UnityEngine;

// 모션 구성 에셋. 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(명세 08 c10·c11, 06 a5·a34·a35·a43).
[CreateAssetMenu(fileName = "MotionProfile", menuName = "Vishamos/Motion Profile")]
public class MotionProfile : ScriptableObject
{
    [SerializeField] private ECharacterMode mode = ECharacterMode.tracking; // 대화 캐릭터 tracking, 게임 캐릭터 game
    [SerializeField] private RuntimeAnimatorController controller; // 기본 Animator Controller. 비우면 모델 프리팹의 것을 쓴다
    [SerializeField] private AnimatorOverrideController[] animSets = new AnimatorOverrideController[0]; // 구성 번호 1 이상 = 목록 순서. 0은 기본 Controller
    [SerializeField] private GameInputMotion.ActionEntry[] actions = new GameInputMotion.ActionEntry[0]; // action_keys를 받은 적이 없을 때 쓰는 기본 목록
    [SerializeField] private GameInputMotion.SetKeyEntry[] setKeys = new GameInputMotion.SetKeyEntry[0];
    [SerializeField] private GameInputMotion.MoveKeyMap moveKeys = new GameInputMotion.MoveKeyMap
    {
        forward = new[] { 87 }, // W
        back = new[] { 83 },    // S
        left = new[] { 65 },    // A
        right = new[] { 68 },   // D
    };

    public ECharacterMode Mode => mode;
    public RuntimeAnimatorController Controller => controller;
    public AnimatorOverrideController[] AnimSets => animSets;
    public GameInputMotion.ActionEntry[] Actions => actions;
    public GameInputMotion.SetKeyEntry[] SetKeys => setKeys;
    public GameInputMotion.MoveKeyMap MoveKeys => moveKeys;
}
