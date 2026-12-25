using System;
using UnityEngine;

// 충전된 상태에서 누르면 검지 방향으로 빔을 한 번 쏜다. 명세 10 w59∼w65. 배치: 무기 프리팹, WeaponFunctions의 기능3 칸에 연결
// 방송 화면: 누를 때마다 빔이 duration 동안 나왔다가 저절로 사라진다
[DefaultExecutionOrder(100)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter 등)보다 뒤
public class WeaponChargeBeam : WeaponFunction
{
    [Tooltip("충전 스크립트. 충전된 상태에서만 빔이 나간다")]
    [SerializeField] private WeaponChargeEffect charge;
    [Tooltip("빔 전체를 담은 자식 오브젝트. 파란 축(Z)이 빔이 나가는 방향. 실행하면 손에서 떼어 손끝에 맞춘다")]
    [SerializeField] private Transform beamRoot;
    [Tooltip("쏠 때 잠깐 켤 빔 오브젝트(beamRoot의 자식). 길이와 처음 굵기는 Line Renderer에서 정한다")]
    [SerializeField] private GameObject line;
    [Tooltip("빔이 가늘어지며 사라질 때까지의 시간(초)")]
    [SerializeField, Min(0.01f)] private float duration = 0.15f;
    [Tooltip("쏘는 순간 한 번 퍼지는 구체(beamRoot의 자식, Looping 끔, Simulation Space World)")]
    [SerializeField] private ParticleSystem pellets;

    // 쏠 때의 월드 시작점·끝점(명세 14 b3)
    public static event Action<Vector3, Vector3> Fired;

    private Transform proximal;
    private Transform intermediate;
    private Transform distal;
    private LineRenderer[] lines = new LineRenderer[0];
    private float[] widths = new float[0];
    private bool pending;
    private bool firing;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSubscribers() => Fired = null;

    private void Awake()
    {
        if (!beamRoot)
            return;
        // 파티클 자동 갱신은 손뼈를 움직이는 LateUpdate보다 먼저라, 손 아래에 두면 구체가 트래킹 전 방향으로 나간다. 왼손 반전(w33)도 함께 피한다
        beamRoot.SetParent(null, false);
        beamRoot.localScale = Vector3.one;
        if (line)
        {
            lines = line.GetComponentsInChildren<LineRenderer>(true);
            widths = new float[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                widths[i] = lines[i].widthMultiplier;
        }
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

    // 손뼈가 아직 트래킹 전 자세일 수 있어 LateUpdate에서 쏜다
    public override void Enter()
    {
        if (beamRoot && proximal && intermediate && distal && charge && charge.Charged)
            pending = true;
    }

    public override void Exit()
    {
    }

    private void LateUpdate()
    {
        if (pending)
        {
            pending = false;
            Shoot();
            return;
        }
        if (!firing)
            return;
        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            firing = false;
            if (line)
                line.SetActive(false);
            return;
        }
        SetWidth(1f - elapsed / duration);
    }

    private void Shoot()
    {
        firing = true;
        elapsed = 0f;
        Place();
        SetWidth(1f);
        if (line)
            line.SetActive(true);
        if (pellets)
        {
            pellets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 앞선 구체가 남아 있으면 처음부터 다시 재생한다
            pellets.Play(true);
        }
        NotifyFired();
    }

    // 길이는 가장 긴 Line Renderer(로컬 좌표)에서 구한다(w65)
    private void NotifyFired()
    {
        Vector3 start = Vector3.zero;
        Vector3 end = Vector3.zero;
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
        if (longest > 0f)
            Fired?.Invoke(start, end);
    }

    private void SetWidth(float ratio)
    {
        for (int i = 0; i < lines.Length; i++)
            lines[i].widthMultiplier = widths[i] * ratio;
    }

    private void Place()
    {
        // 손끝 뼈가 따로 없어 끝마디 길이를 가운데 마디 길이로 어림한다
        Vector3 tip = distal.position + (distal.position - intermediate.position);
        beamRoot.SetPositionAndRotation(tip, Quaternion.LookRotation(distal.position - proximal.position));
    }

    private void HideAll()
    {
        pending = false;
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
