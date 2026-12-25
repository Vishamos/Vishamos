using System;
using UnityEngine;

// 검지 방향으로 쏘는 무기(WeaponChargeBeam·WeaponLaser)가 함께 쓰는 손끝 계산과 알림. 명세 10 w63·w64·w79-7, 14 b3
public static class WeaponBeam
{
    // 빔의 월드 시작점·끝점
    public static event Action<Vector3, Vector3> Fired;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSubscribers() => Fired = null;

    public static void Notify(Vector3 start, Vector3 end) => Fired?.Invoke(start, end);

    // 길이는 가장 긴 Line Renderer(로컬 좌표)에서 구한다(w65)
    public static bool TryGetEnds(LineRenderer[] lines, out Vector3 start, out Vector3 end)
    {
        start = Vector3.zero;
        end = Vector3.zero;
        float longest = 0f;
        foreach (LineRenderer renderer in lines)
        {
            if (renderer.positionCount < 2)
                continue;
            Vector3 from = renderer.transform.TransformPoint(renderer.GetPosition(0));
            Vector3 to = renderer.transform.TransformPoint(renderer.GetPosition(renderer.positionCount - 1));
            float length = (to - from).sqrMagnitude;
            if (length <= longest)
                continue;
            longest = length;
            start = from;
            end = to;
        }
        return longest > 0f;
    }

    // 무기를 든 손의 검지
    public class Finger
    {
        private readonly Transform proximal;
        private readonly Transform intermediate;
        private readonly Transform distal;

        private Finger(Transform proximal, Transform intermediate, Transform distal)
        {
            this.proximal = proximal;
            this.intermediate = intermediate;
            this.distal = distal;
        }

        // 검지 뼈가 없으면 경고를 남기고 null
        public static Finger Find(Component weapon)
        {
            Transform parent = weapon.transform.parent;
            Animator animator = parent ? parent.GetComponentInParent<Animator>() : null;
            if (animator && animator.isHuman)
            {
                Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                bool left = leftHand && weapon.transform.IsChildOf(leftHand);
                Transform proximal = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
                Transform intermediate = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexIntermediate : HumanBodyBones.RightIndexIntermediate);
                Transform distal = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal);
                if (proximal && intermediate && distal)
                    return new Finger(proximal, intermediate, distal);
            }
            Debug.LogWarning("[무기] 모델에 검지 뼈가 없어 빔을 쏘지 않습니다. 모델의 Humanoid 설정에서 검지 뼈 3개를 연결하세요.", weapon);
            return null;
        }

        // target을 손끝에 놓고 파란 축(Z)을 검지 방향으로 돌린다
        public void Aim(Transform target)
        {
            // 손끝 뼈가 따로 없어 끝마디 길이를 가운데 마디 길이로 어림한다
            Vector3 tip = distal.position + (distal.position - intermediate.position);
            target.SetPositionAndRotation(tip, Quaternion.LookRotation(distal.position - proximal.position));
        }
    }
}
