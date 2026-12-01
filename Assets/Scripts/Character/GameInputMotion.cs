using UnityEngine;

// 게임 입력(GameInputReceiver)을 Animator 파라미터 MoveX·MoveY·AimX·AimY로 넣는다. 명세 06 a9∼a13.
// 모드와 관계없이 매 프레임 넣고, 효과는 레이어 가중치가 정한다. HumanoidCharacter와 독립.
// 배치: Animator가 있는 캐릭터 루트에 붙인다. 키 코드·속도 값은 로그·화면에 내보내지 않는다(명세 07 4.5l).
[RequireComponent(typeof(Animator))]
public class GameInputMotion : MonoBehaviour
{
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int AimXHash = Animator.StringToHash("AimX");
    private static readonly int AimYHash = Animator.StringToHash("AimY");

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

    private Animator animator;
    private bool hasMoveX;
    private bool hasMoveY;
    private bool hasAimX;
    private bool hasAimY;
    private float moveX;
    private float moveY;
    private float aimX;
    private float aimY;

    private void Start()
    {
        animator = GetComponent<Animator>();
        if (!animator.runtimeAnimatorController)
        {
            Debug.LogWarning("[모션] Animator Controller가 비어 있어 게임 입력 파라미터를 넣지 않습니다.");
            return;
        }

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type != AnimatorControllerParameterType.Float) continue;
            if (p.nameHash == MoveXHash) hasMoveX = true;
            else if (p.nameHash == MoveYHash) hasMoveY = true;
            else if (p.nameHash == AimXHash) hasAimX = true;
            else if (p.nameHash == AimYHash) hasAimY = true;
        }
        WarnMissing(hasMoveX, "MoveX");
        WarnMissing(hasMoveY, "MoveY");
        WarnMissing(hasAimX, "AimX");
        WarnMissing(hasAimY, "AimY");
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

        float targetX = 0f;
        float targetY = 0f;
        Vector2 velocity = Vector2.zero;
        if (input)
        {
            targetX = (input.GetKey(keyRight) ? 1f : 0f) - (input.GetKey(keyLeft) ? 1f : 0f);
            targetY = (input.GetKey(keyForward) ? 1f : 0f) - (input.GetKey(keyBack) ? 1f : 0f);
            velocity = input.MouseVelocity;
        }

        float moveBlend = moveSmoothTime > 0f ? 1f - Mathf.Exp(-dt / moveSmoothTime) : 1f;
        moveX = Mathf.Lerp(moveX, targetX, moveBlend);
        moveY = Mathf.Lerp(moveY, targetY, moveBlend);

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

        if (hasMoveX) animator.SetFloat(MoveXHash, moveX);
        if (hasMoveY) animator.SetFloat(MoveYHash, moveY);
        if (hasAimX) animator.SetFloat(AimXHash, aimX);
        if (hasAimY) animator.SetFloat(AimYHash, aimY);
    }
}
