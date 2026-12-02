using UnityEngine;
using UnityEngine.InputSystem;

// Face 머리·목과 머리 정면 보정(F8). HumanoidCharacter와 같은 오브젝트에 붙이고 본체가 부른다(명세 02 m26).
// 동작은 명세 02: 머리 m11·m12·m23, 머리 정면 보정 m10.
public class HumanoidHead : MonoBehaviour
{
    [Header("머리 (Face)")]
    [SerializeField] private bool applyHead = true;
    [SerializeField] [Range(0f, 1f)] private float neckWeight = 0.4f; // 나머지는 Head
    [SerializeField] [Range(0f, 1f)] private float gameHeadFaceWeight = 1f; // game 캐릭터만. 0이면 에임만 따름(명세 06 a39-1)
    [SerializeField] private Key headRecenterKey = Key.F8;

    private Transform neckBone, headBone;
    private Quaternion neckRestRot, headRestRot; // 캐릭터 기준
    private Quaternion neckRestLocal, headRestLocal, neckTrackLocal, headTrackLocal; // 부모 기준
    private Quaternion headFrontInv = Quaternion.identity;
    private Quaternion headLast = Quaternion.identity; // 마지막으로 추적한 머리 회전 (정면 보정 후)
    private FaceLostFade faceFade; // Return 0 = Face 자세, 1 = Animator 자세. 시작은 1(명세 06 a8, 02 m25)

    private HumanoidCharacter owner;

    public void Init(HumanoidCharacter owner, Animator animator, Quaternion toLocal)
    {
        this.owner = owner;
        faceFade = FaceLostFade.Find(this);

        neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
        headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        if (neckBone)
        {
            neckRestRot = toLocal * neckBone.rotation;
            neckRestLocal = neckTrackLocal = neckBone.localRotation;
        }
        if (headBone)
        {
            headRestRot = toLocal * headBone.rotation;
            headRestLocal = headTrackLocal = headBone.localRotation;
        }
        headFrontInv = Quaternion.Inverse(FileIO.GetFaceFront);
    }

    // 지금 머리 자세를 정면으로 저장한다. 모니터를 보며 누른다
    [ContextMenu("Recenter Head (머리 정면 저장)")]
    public void RecenterHead()
    {
        FaceReceiver face = FaceReceiver.Instance;
        if (!face || face.State != EReceiveState.Receiving || !face.Frame.Tracking)
        {
            SocketManager.Report("warn", "[Humanoid] 얼굴을 추적 중일 때만 정면을 저장할 수 있습니다."); // 명세 01 §3.6j
            return;
        }
        Quaternion front = face.Frame.HeadRotation;
        headFrontInv = Quaternion.Inverse(front);
        FileIO.SaveFaceFront(front);
        Debug.Log("[Humanoid] 머리 정면을 저장했습니다.");
    }

    public void HandleKeys(Keyboard keyboard)
    {
        if (headRecenterKey != Key.None && keyboard[headRecenterKey].wasPressedThisFrame)
            RecenterHead();
    }

    public void Apply(Quaternion space)
    {
        FaceReceiver face = FaceReceiver.Instance;
        if (!applyHead || !headBone || !face || face.State == EReceiveState.None)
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
        if (neckBone && mode == ECharacterMode.tracking) // game은 목을 에임이 맡는다(명세 06 a39)
            owner.BlendBone(neckBone, ref neckTrackLocal, neckRestLocal, true, space * (Quaternion.Slerp(Quaternion.identity, headLast, neckWeight) * neckRestRot), weight);
        float headWeight = mode == ECharacterMode.game ? weight * gameHeadFaceWeight : weight;
        owner.BlendBone(headBone, ref headTrackLocal, headRestLocal, true, space * (headLast * headRestRot), headWeight);
    }
}
