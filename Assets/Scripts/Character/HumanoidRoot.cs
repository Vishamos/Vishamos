using UnityEngine;
using UnityEngine.InputSystem;

// 루트 위치·원점(F9)·잠금(F10). HumanoidCharacter와 같은 오브젝트에 붙이고 본체가 부른다(명세 02 m7·m26).
// 몸 정면 보정은 HumanoidBody 값을 쓴다. HumanoidBody가 없으면 거르지 않고 정면 보정도 하지 않는다.
public class HumanoidRoot : MonoBehaviour
{
    [Header("루트 위치")]
    [SerializeField] private Transform rootTarget; // 비우면 루트 위치를 쓰지 않는다
    [SerializeField] private InputAction recenterAction = new("Recenter Root", InputActionType.Button, "<Keyboard>/f9"); // Vishamos 창에 포커스가 있을 때만 받는다
    [SerializeField] private InputAction lockRootAction = new("Lock Root", InputActionType.Button, "<Keyboard>/f10");

    private readonly EuroPoints rootFilter = new(1);
    private Vector3 rootPos;          // 캐릭터 기준, 카메라 원점(z 음수)
    private bool hasRoot;
    private Vector3 rootTargetBase;   // 시작할 때 rootTarget의 localPosition (씬에 배치한 자리)
    private Vector3 rootOrigin;       // 원점 (캐릭터 기준 루트 위치)
    private bool needOrigin = true;   // 다음 유효 루트 값으로 원점을 잡는다
    private Vector3 rootMoveTarget;   // 데드존을 거친 목표 이동량 (캐릭터 기준)
    private Vector3 rootMoveCurrent;  // 지금 적용 중인 이동량
    private Vector3 rootMoveVelocity; // SmoothDamp 내부 속도

    private MotionProfile motion; // 조절 값(명세 02 m26b). 매 프레임 읽는다
    private HumanoidBody body;
    private bool BodyOn => body && body.enabled; // 명세 02 m26a
    private bool lockRoot = true; // 루트 이동 막기(xyz 전체). 매니저가 켜기 전에 전역 값을 넣는다(명세 08 c14)

    public bool Locked
    {
        get => lockRoot;
        set
        {
            lockRoot = value;
            CharacterManager.SetRootLocked(value);
        }
    }

    public void Configure(bool locked) => lockRoot = locked;

    private bool ready;
    private bool held; // 자세 고정 중(명세 09 i16)

    private void Awake()
    {
        recenterAction.performed += _ => Recenter();
        lockRootAction.performed += _ => ToggleLock();
    }

    private void OnEnable()
    {
        if (ready)
            EnableKeys();
    }

    private void OnDisable()
    {
        recenterAction.Disable();
        lockRootAction.Disable();
    }

    private void EnableKeys()
    {
        recenterAction.Enable();
        lockRootAction.Enable();
    }

    public void Init(HumanoidBody body, MotionProfile motion)
    {
        this.motion = motion;
        this.body = body;
        ready = true;
        if (enabled)
            EnableKeys();
        if (rootTarget)
            rootTargetBase = rootTarget.localPosition;
    }

    public void OnBodyFrame(BodyFrame frame, bool restarted)
    {
        if (restarted || !frame.BodyDetected)
            rootFilter.Reset();
        if (frame.BodyDetected)
            UpdateRoot(frame);
    }

    // 루트 위치: 유효한 프레임만 필터에 넣고, 무효면 이전 위치 유지(명세 07 4.3g)
    private void UpdateRoot(BodyFrame frame)
    {
        if (!frame.RootValid)
            return;

        bool useFilter = BodyOn && (motion.UseFilter || motion.UseRootFilter);
        rootPos = BodyOn
            ? rootFilter.Filter(frame.Root, frame.TimestampMs, useFilter, motion.MinCutoff, motion.Beta)
            : frame.Root;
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

    private void ToggleLock()
    {
        lockRoot = !lockRoot;
        CharacterManager.SetRootLocked(lockRoot, true);
        Debug.Log($"[Humanoid] 루트 이동 {(lockRoot ? "고정" : "해제")}");
    }

    // 자세 고정 동안 이동량을 바로 0으로 둔다. lockRoot는 바꾸지 않는다(명세 09 i16)
    public void SetHeld(bool value)
    {
        held = value;
        rootMoveTarget = rootMoveCurrent = rootMoveVelocity = Vector3.zero;
        if (held && rootTarget)
            rootTarget.localPosition = rootTargetBase;
    }

    // rootTarget을 "배치한 자리 + (루트 위치 − 원점) × rootScale"로 옮긴다. 이동량은 캐릭터 기준이라
    // 캐릭터 회전으로 세계 방향으로 바꾼 뒤, rootTarget 부모의 좌표로 바꿔 넣는다. 단위는 미터.
    public void Apply(Quaternion space)
    {
        if (!rootTarget || held)
            return;
        if (!lockRoot && (!hasRoot || needOrigin))
            return;

        Quaternion frontInv = BodyOn ? body.FrontInv : Quaternion.identity;
        Vector3 move = lockRoot ? Vector3.zero : Vector3.Scale(frontInv * (rootPos - rootOrigin), motion.RootScale);

        // 목표에서 rootDeadZone 넘게 벗어날 때만 목표를 옮기고, 실제 위치는 목표를 천천히 따라간다.
        // 0.1 격자로 끊으면 경계값(0.849 ↔ 0.851)에서 목표가 오가므로 데드존을 쓴다.
        if (lockRoot || (move - rootMoveTarget).sqrMagnitude > motion.RootDeadZone * motion.RootDeadZone)
            rootMoveTarget = move;
        rootMoveCurrent = Vector3.SmoothDamp(rootMoveCurrent, rootMoveTarget, ref rootMoveVelocity, motion.RootSmoothTime);

        Vector3 offsetWorld = space * rootMoveCurrent;
        Transform parent = rootTarget.parent;
        Vector3 offsetLocal = parent ? Quaternion.Inverse(parent.rotation) * offsetWorld : offsetWorld;
        rootTarget.localPosition = rootTargetBase + offsetLocal;
    }
}
