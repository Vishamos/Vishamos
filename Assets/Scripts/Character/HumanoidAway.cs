using UnityEngine;

// 자리비움(명세 06 a14∼a16). HumanoidCharacter와 같은 오브젝트에 붙이고 본체가 매 Update에 부른다(명세 02 m26).
public class HumanoidAway : MonoBehaviour
{
    [Header("자리비움 (명세 06 a14∼a16)")]
    [SerializeField] private string awayState = "afk";           // 자리비움 때 Base(0번) 레이어에서 CrossFade할 상태 이름
    [SerializeField] [Min(0.01f)] private float awayFade = 0.5f; // CrossFade와 트래킹 가중치가 바뀌는 시간(초)
    [SerializeField] [Min(0.1f)] private float awayDelay = 10f; // 몸 전체와 얼굴을 모두 놓친 채 이만큼(초) 지나면 자동 자리비움

    private float awayBlend;      // 0 = 평상시, 1 = 자리비움
    private float lostTime;       // 몸 전체와 얼굴을 함께 놓친 시간(초)
    private bool awayActive;
    private bool awayStateValid;
    private bool clipPlaying; // Base 레이어를 awayState로 바꿔 둔 동안
    private bool poseHeld;    // 자세 고정 중에는 Base 레이어를 건드리지 않는다(명세 09 i17)
    private int awayReturnState; // 자리비움 시작 때 Base 레이어에 있던 상태(fullPathHash)

    private Animator animator;
    private ECharacterMode characterMode;

    public float Blend => awayBlend;

    public void Init(Animator animator, ECharacterMode mode)
    {
        this.animator = animator;
        characterMode = mode;
        CheckAwayState();
    }

    // 명세 06 a28: CrossFade는 이름이 틀려도 조용히 무시되므로 켤 때 확인한다
    private void CheckAwayState()
    {
        if (characterMode != ECharacterMode.tracking)
            return;
        awayStateValid = animator.runtimeAnimatorController && animator.HasState(0, Animator.StringToHash(awayState));
        if (!awayStateValid)
            Debug.LogWarning($"[모션] Controller의 Base 레이어에 자리비움 상태 '{awayState}'가 없어 자리비움 클립 전환은 건너뜁니다. awayState를 확인하세요.");
    }

    // 자리비움 판정 후 가중치(0 = 평상시, 1 = 자리비움)를 돌려준다
    public float Tick()
    {
        bool away = UpdateAway();
        awayBlend = Mathf.MoveTowards(awayBlend, away ? 1f : 0f, Time.deltaTime / awayFade);
        return awayBlend;
    }

    // 명세 06 a14: Body 몸 전체와 Face 추적을 함께 놓친 채 awayDelay 이어지면 자동. 하나라도 잡히면 바로 해제
    private bool UpdateAway()
    {
        if (characterMode != ECharacterMode.tracking) // 명세 06 a38
            return false;

        lostTime = HumanoidCharacter.IsBodyLost() && HumanoidCharacter.IsFaceLost() ? lostTime + Time.deltaTime : 0f;

        bool away = lostTime >= awayDelay;
        if (away != awayActive)
        {
            awayActive = away;
            if (awayStateValid && !poseHeld)
            {
                clipPlaying = away;
                if (away)
                {
                    awayReturnState = HumanoidCharacter.GetBaseState(animator); // 명세 06 a14∼a16
                    animator.CrossFadeInFixedTime(awayState, awayFade, 0);
                }
                else
                    animator.CrossFadeInFixedTime(awayReturnState, awayFade, 0);
            }
            Debug.Log(away ? "[모션] 자리비움 켜짐" : "[모션] 자리비움 꺼짐"); // 명세 06 a20
        }
        return away;
    }

    // 자세 고정을 시작한다. 고정이 끝나면 돌아갈 상태(자리비움 클립 중이면 그 전 상태)를 돌려준다
    public int BeginHold()
    {
        int state = clipPlaying ? awayReturnState : HumanoidCharacter.GetBaseState(animator);
        clipPlaying = false;
        poseHeld = true;
        return state;
    }

    // 자세 고정을 끝내고 Base 레이어가 갈 상태를 돌려준다. 자리비움 중이면 자리비움 클립
    public int EndHold(int returnState)
    {
        poseHeld = false;
        if (!awayActive || !awayStateValid)
            return returnState;
        awayReturnState = returnState;
        clipPlaying = true;
        return Animator.StringToHash(awayState);
    }
}
