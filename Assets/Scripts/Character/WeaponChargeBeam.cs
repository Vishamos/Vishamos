using UnityEngine;

// 충전된 동안 검지 방향으로 빔을 쏜다. 명세 10 w59∼w65. 배치: 무기 프리팹, WeaponFunctions의 기능3 칸에 연결
// 방송 화면: 충전된 상태에서 누르는 동안 빔이 나온다. 없애려면 떼거나 무기를 바꾼다
[DefaultExecutionOrder(100)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter 등)보다 뒤
public class WeaponChargeBeam : WeaponFunction
{
    [Tooltip("충전 스크립트. 충전된 상태에서만 빔이 나간다")]
    [SerializeField] private WeaponChargeEffect charge;
    [Tooltip("빔 전체를 담은 자식 오브젝트. 파란 축(Z)이 빔이 나가는 방향. 실행하면 손에서 떼어 손끝에 맞춘다")]
    [SerializeField] private Transform beamRoot;
    [Tooltip("누르는 동안만 켤 빔 오브젝트(beamRoot의 자식). 길이와 굵기는 Line Renderer에서 정한다")]
    [SerializeField] private GameObject line;
    [Tooltip("쏘는 순간 한 번 퍼지는 구체(beamRoot의 자식, Looping 끔, Simulation Space World)")]
    [SerializeField] private ParticleSystem pellets;

    private Transform proximal;
    private Transform intermediate;
    private Transform distal;
    private bool firing;

    private void Awake()
    {
        if (!beamRoot)
            return;
        // 파티클 자동 갱신은 손뼈를 움직이는 LateUpdate보다 먼저라, 손 아래에 두면 구체가 트래킹 전 방향으로 나간다. 왼손 반전(w33)도 함께 피한다
        beamRoot.SetParent(null, false);
        beamRoot.localScale = Vector3.one;
        HideAll();
        FindFinger();
    }

    private void FindFinger()
    {
        Animator animator = transform.parent ? transform.parent.GetComponentInParent<Animator>() : null;
        if (animator && animator.isHuman)
        {
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            bool left = leftHand && transform.IsChildOf(leftHand);
            proximal = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            intermediate = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexIntermediate : HumanBodyBones.RightIndexIntermediate);
            distal = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal);
        }
        if (!proximal || !intermediate || !distal)
            Debug.LogWarning("[무기] 모델에 검지 뼈가 없어 빔을 쏘지 않습니다. 모델의 Humanoid 설정에서 검지 뼈 3개를 연결하세요.", this);
    }

    public override void Enter()
    {
        if (!beamRoot || !proximal || !intermediate || !distal || !charge || !charge.Charged)
            return;
        firing = true;
        Place();
        if (line)
            line.SetActive(true);
        if (pellets)
        {
            pellets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 앞선 구체가 남아 있으면 처음부터 다시 재생한다
            pellets.Play(true);
        }
    }

    // 이미 퍼진 구체는 그대로 날아가 사라지게 둔다
    public override void Exit()
    {
        firing = false;
        if (line)
            line.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!firing)
            return;
        if (!charge.Charged) // 쏘는 중에 폭발시켰으면 끝낸다
        {
            Exit();
            return;
        }
        Place();
    }

    private void Place()
    {
        // 손끝 뼈가 따로 없어 끝마디 길이를 가운데 마디 길이로 어림한다
        Vector3 tip = distal.position + (distal.position - intermediate.position);
        beamRoot.SetPositionAndRotation(tip, Quaternion.LookRotation(distal.position - proximal.position));
    }

    private void HideAll()
    {
        firing = false;
        if (line)
            line.SetActive(false);
        if (pellets)
            pellets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // beamRoot는 손에서 떼어 두었으므로 무기가 꺼지거나 없어질 때 직접 정리한다
    private void OnDisable()
    {
        HideAll();
    }

    private void OnDestroy()
    {
        if (beamRoot)
            Destroy(beamRoot.gameObject);
    }
}
