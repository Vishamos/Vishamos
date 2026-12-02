using UnityEngine;

// 트래킹으로 돌리는 뼈 하나의 기본 자세와 스무딩한 트래킹 자세. HumanoidCharacter.BlendBone이 섞는다(명세 06 a7·a18).
public struct TrackedBone
{
    public Transform Transform;   // 없는 뼈는 null
    public Quaternion RestRot;    // 기본 자세 회전, 캐릭터 기준
    public Quaternion RestLocal;  // 기본 자세, 부모 기준 (Controller가 비었을 때의 Animator 자세)
    public Quaternion TrackLocal; // 스무딩한 트래킹 자세, 부모 기준. 놓치면 마지막 값 유지

    // 트래킹 자세(부모 기준)를 poseLerp로 스무딩해 보관하고, 이번 프레임 Animator 자세와 weight로 섞어 넣는다(명세 06 a7·a18).
    // 뼈를 쓰기 전의 localRotation이 Animator 자세다. Controller가 비어 있으면 Animator가 뼈를 안 쓰므로 기본 자세를 쓴다(명세 02 m5).
    public void Blend(bool hasTarget, Quaternion targetWorld, float weight, float poseLerp, bool hasController)
    {
        if (hasTarget)
        {
            Quaternion targetLocal = Quaternion.Inverse(Transform.parent.rotation) * targetWorld;
            TrackLocal = poseLerp >= 1f ? targetLocal : Quaternion.Slerp(TrackLocal, targetLocal, poseLerp);
        }
        Quaternion anim = hasController ? Transform.localRotation : RestLocal;
        Transform.localRotation = weight >= 1f ? TrackLocal : Quaternion.Slerp(anim, TrackLocal, weight);
    }

    // 기본 자세를 캐릭터 기준(toLocal = 캐릭터 회전의 역)으로 저장한다. bone이 없으면 빈 값
    public static TrackedBone Capture(Transform bone, Quaternion toLocal)
    {
        if (!bone)
            return default;
        return new TrackedBone
        {
            Transform = bone,
            RestRot = toLocal * bone.rotation,
            RestLocal = bone.localRotation,
            TrackLocal = bone.localRotation,
        };
    }
}
