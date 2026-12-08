using UnityEngine;
using UnityEngine.InputSystem;

// Face 머리·목과 머리 정면 보정(F8). HumanoidCharacter와 같은 오브젝트에 붙이고 본체가 부른다(명세 02 m26).
// 동작은 명세 02: 머리 m11·m12·m23, 목 옆으로 밀기 m15, 머리 정면 보정 m10.
public class HumanoidHead : MonoBehaviour
{
    [SerializeField] private InputAction headRecenterAction = new("Recenter Head", InputActionType.Button, "<Keyboard>/f8");

    private TrackedBone neck, head;
    private Quaternion headFrontInv = Quaternion.identity;
    private Quaternion headLast = Quaternion.identity; // 마지막으로 추적한 머리 회전 (정면 보정 후)
    private const float PersonNeckLength = 0.15f; // m, 명세 02 m15a
    private bool hasShiftOrigin; // 기준 위치가 없으면 목을 밀지 않는다(명세 02 m15c)
    private Vector3 headOrigin;  // 폰 카메라 기준
    private Vector3 rootOrigin;  // Body 카메라 기준
    private float shiftTarget, shiftCurrent, shiftVelocity; // m, +면 캐릭터 오른쪽
    private LostFade shiftFade = new(1f);

    // 확인용: 인스펙터 Debug 모드에서 본다(m)
    private float viewHeadSide;
    private float viewBodySide;
    private float viewTurnSide;

    private FaceLostFade faceFade; // Return 0 = Face 자세, 1 = Animator 자세. 시작은 1(명세 06 a8, 02 m25)

    private HumanoidCharacter owner;
    private MotionProfile motion; // 조절 값(명세 02 m26b). 매 프레임 읽는다

    private void Awake()
    {
        headRecenterAction.performed += _ => RecenterHead();
    }

    private void OnEnable()
    {
        if (owner)
            headRecenterAction.Enable();
    }

    private void OnDisable()
    {
        headRecenterAction.Disable();
    }

    public void Init(HumanoidCharacter owner, Animator animator, Quaternion toLocal)
    {
        this.owner = owner;
        motion = owner.Motion;
        if (enabled)
            headRecenterAction.Enable();
        faceFade = FaceLostFade.Find(this);

        neck = TrackedBone.Capture(animator.GetBoneTransform(HumanBodyBones.Neck), toLocal);
        head = TrackedBone.Capture(animator.GetBoneTransform(HumanBodyBones.Head), toLocal);
        headFrontInv = Quaternion.Inverse(FileIOManager.GetFaceFront);
        hasShiftOrigin = FileIOManager.TryGetNeckShiftOrigin(out headOrigin, out rootOrigin);
    }

    // 지금 머리 자세를 정면으로 저장한다. 모니터를 보며 누른다
    [ContextMenu("Recenter Head (머리 정면 저장)")]
    public void RecenterHead()
    {
        FaceReceiveManager face = FaceReceiveManager.Instance;
        if (!face || face.State != EReceiveState.Receiving || !face.Frame.Tracking)
        {
            SocketManager.Report("warn", "[Humanoid] 얼굴을 추적 중일 때만 정면을 저장할 수 있습니다."); // 명세 01 §3.6j
            return;
        }
        Quaternion front = face.Frame.HeadRotation;
        headFrontInv = Quaternion.Inverse(front);

        BodyReceiveManager body = BodyReceiveManager.Instance;
        hasShiftOrigin = !HumanoidCharacter.IsBodyLost() && body.Frame.RootValid;
        headOrigin = face.Frame.HeadPosition;
        rootOrigin = hasShiftOrigin ? body.Frame.Root : Vector3.zero;
        FileIOManager.SaveFaceFront(front, hasShiftOrigin, headOrigin, rootOrigin);
        Debug.Log("[Humanoid] 머리 정면을 저장했습니다.");
        if (!hasShiftOrigin)
            SocketManager.Report("warn", "[Humanoid] 몸이 안 보여 목 밀기 기준은 저장하지 못했습니다. 몸이 보일 때 머리 정면을 다시 저장하세요.");
    }


    // body가 null이면 목을 옆으로 밀지 않는다(명세 02 m15b)
    public void Apply(Quaternion space, HumanoidBody body, bool bodyLost)
    {
        FaceReceiveManager face = FaceReceiveManager.Instance;
        if (!motion.ApplyHead || !head.Transform || !face || face.State == EReceiveState.None)
            return;

        if (!HumanoidCharacter.IsFaceLost())
        {
            // 폰 카메라 기준 → 캐릭터 기준: y 180° 차이라 x·z 부호를 바꾼다(2026-11-24 실측: 위아래 반대였음)
            Quaternion q = headFrontInv * face.Frame.HeadRotation;
            headLast = new Quaternion(-q.x, q.y, -q.z, q.w);
        }

        ECharacterMode mode = owner.Mode;
        // Face 가중치: 끊기면 Animator 머리 자세로(명세 06 a17)
        float weight = (1f - faceFade.Return) * owner.FaceWeightLimit * (1f - owner.AwayBlend);
        if (neck.Transform && mode == ECharacterMode.tracking) // game은 목을 에임이 맡는다(명세 06 a39)
        {
            float shift = body ? GetNeckShift(body.FrontInv, bodyLost) : 0f;
            Quaternion neckRot = Quaternion.AngleAxis(-shift, Vector3.forward) * Quaternion.Slerp(Quaternion.identity, headLast, motion.NeckWeight);
            neck.Blend(true, space * (neckRot * neck.RestRot), weight, owner.PoseLerp, owner.HasController);
        }
        float headWeight = mode == ECharacterMode.game ? weight * motion.GameHeadFaceWeight : weight;
        head.Blend(true, space * (headLast * head.RestRot), headWeight, owner.PoseLerp, owner.HasController);
    }

    // 명세 02 m15a·m15b: 목을 옆으로 기울일 각도(도). +면 캐릭터 오른쪽(+x)
    private float GetNeckShift(Quaternion bodyFrontInv, bool bodyLost)
    {
        bool tracked = hasShiftOrigin && !bodyLost && BodyReceiveManager.Instance.Frame.RootValid;
        if (tracked && !HumanoidCharacter.IsFaceLost())
        {
            // 머리 회전과 같은 y 180° 변환이라 x 부호를 바꾼다
            float headSide = -(headFrontInv * (FaceReceiveManager.Instance.Frame.HeadPosition - headOrigin)).x;
            float bodySide = (bodyFrontInv * (BodyReceiveManager.Instance.Frame.Root - rootOrigin)).x;
            float turnSide = (headLast * new Vector3(0f, motion.NeckShiftTiltLength, motion.NeckShiftTurnLength)).x;
            float side = headSide - bodySide * motion.NeckShiftBodyWeight - turnSide;
            shiftTarget = Mathf.Sign(side) * Mathf.Max(0f, Mathf.Abs(side) - motion.NeckShiftDeadZone);
#if UNITY_EDITOR
            viewHeadSide = headSide;
            viewBodySide = bodySide;
            viewTurnSide = turnSide;
#endif
        }
        shiftCurrent = Mathf.SmoothDamp(shiftCurrent, shiftTarget, ref shiftVelocity, motion.NeckShiftSmoothTime);
        shiftFade.Update(tracked, motion.ArmDownDelay, motion.ArmDownDuration);
        float angle = Mathf.Atan2(shiftCurrent, PersonNeckLength) * Mathf.Rad2Deg * motion.NeckShiftWeight;
        float max = motion.NeckShiftMaxAngle;
        return Mathf.Clamp(angle, -max, max) * (1f - shiftFade.Return);
    }
}
