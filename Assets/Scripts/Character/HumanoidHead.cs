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
        FileIOManager.SaveFaceFront(front);
        Debug.Log("[Humanoid] 머리 정면을 저장했습니다.");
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
            float shift = body ? body.GetNeckShift(headLast, bodyLost) : 0f;
            Quaternion neckRot = Quaternion.AngleAxis(-shift, Vector3.forward) * Quaternion.Slerp(Quaternion.identity, headLast, motion.NeckWeight);
            neck.Blend(true, space * (neckRot * neck.RestRot), weight, owner.PoseLerp, owner.HasController);
        }
        float headWeight = mode == ECharacterMode.game ? weight * motion.GameHeadFaceWeight : weight;
        head.Blend(true, space * (headLast * head.RestRot), headWeight, owner.PoseLerp, owner.HasController);
    }
}
