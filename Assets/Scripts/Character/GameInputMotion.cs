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

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.type != AnimatorControllerParameterType.Float) continue;
            if (p.nameHash == DirectionHash) hasDirection = true;
            else if (p.nameHash == SpeedHash) hasSpeed = true;
        }
        WarnMissing(hasDirection, "Direction");
        WarnMissing(hasSpeed, "Speed");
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
        ApplyAim();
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
