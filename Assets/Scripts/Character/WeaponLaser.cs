using UnityEngine;

// 누르는 동안 검지 방향으로 레이저를 계속 내보낸다. 명세 10 w79∼w79-9. 배치: 무기 프리팹 루트, WeaponFunctions의 기능3 칸에 연결
// 방송 화면: 기본은 꺼짐이고 누르는 동안(과 사라지는 endTime)만 보인다. 쓰지 않으려면 기능3 칸을 비운다
[DefaultExecutionOrder(100)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter 등)보다 뒤
public class WeaponLaser : WeaponFunction
{
    [Tooltip("레이저 전체를 담은 자식 오브젝트. 파란 축(Z)이 나가는 방향. 실행하면 손에서 떼어 손끝에 맞춘다")]
    [SerializeField] private Transform beamRoot;
    [Tooltip("나가는 동안 켤 빔 오브젝트(beamRoot의 자식). 길이·굵기·색은 Line Renderer에서 정한다")]
    [SerializeField] private GameObject line;
    [Tooltip("나가는 동안 재생할 파티클(beamRoot의 자식, Looping 켬, Play On Awake 끔): 손끝 빛, 불티")]
    [SerializeField] private ParticleSystem[] particles = new ParticleSystem[0];
    [Tooltip("켜질 때 굵어지는 시간(초)")]
    [SerializeField, Min(0.01f)] private float startTime = 0.08f;
    [Tooltip("뗀 뒤 가늘어지며 사라지는 시간(초)")]
    [SerializeField, Min(0.01f)] private float endTime = 0.12f;
    [Tooltip("굵기가 떨리는 폭(비율)")]
    [SerializeField, Range(0f, 0.5f)] private float flicker = 0.08f;
    [Tooltip("굵기가 떨리는 빠르기")]
    [SerializeField, Min(0f)] private float flickerSpeed = 25f;
    [Tooltip("채팅 판정(14 b4b): 끝점이 이 거리(m)만큼 움직일 때마다 앞 프레임과 사이를 나눠 알린다")]
    [SerializeField, Min(0.01f)] private float sweepStep = 0.1f;

    private const int MaxSweeps = 5;

    private WeaponBeam.Finger finger;
    private LineRenderer[] lines = new LineRenderer[0];
    private float[] widths = new float[0];
    private bool pressed;
    private bool visible;
    private bool swept; // 앞 프레임의 끝점이 있다
    private float ratio;
    private Vector3 previousStart;
    private Vector3 previousEnd;

    private void Awake()
    {
        if (!beamRoot)
            return;
        // 손 아래에 두면 왼손 반전(w33)이 섞이고 파티클이 트래킹 전 방향으로 나간다
        beamRoot.SetParent(null, false);
        beamRoot.localScale = Vector3.one;
        if (line)
        {
            lines = line.GetComponentsInChildren<LineRenderer>(true);
            widths = new float[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                widths[i] = lines[i].widthMultiplier;
        }
        Hide();
        finger = WeaponBeam.Finger.Find(this);
    }

    public override void Enter()
    {
        if (!beamRoot || finger == null)
            return;
        pressed = true;
        swept = false;
    }

    public override void Exit()
    {
        pressed = false;
        foreach (ParticleSystem particle in particles)
            if (particle)
                particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // 손뼈가 아직 트래킹 전 자세일 수 있어 LateUpdate에서 맞춘다
    private void LateUpdate()
    {
        if (!pressed && !visible)
            return;
        ratio = Mathf.MoveTowards(ratio, pressed ? 1f : 0f, Time.deltaTime / (pressed ? startTime : endTime));
        if (!pressed && ratio <= 0f)
        {
            Hide();
            return;
        }
        finger.Aim(beamRoot);
        float width = ratio * (1f + flicker * (Mathf.Clamp01(Mathf.PerlinNoise(Time.time * flickerSpeed, 0.5f)) * 2f - 1f));
        for (int i = 0; i < lines.Length; i++)
            lines[i].widthMultiplier = widths[i] * width;
        if (pressed)
        {
            Show();
            Sweep();
        }
    }

    private void Show()
    {
        visible = true;
        if (line)
            line.SetActive(true);
        foreach (ParticleSystem particle in particles)
            if (particle && !particle.isEmitting)
                particle.Play(true);
    }

    // 14 b4a·b4b: 빠르게 쓸어도 건너뛰지 않게 앞 프레임과 사이를 나눠 알린다
    private void Sweep()
    {
        if (!WeaponBeam.TryGetEnds(lines, out Vector3 start, out Vector3 end))
            return;
        int count = swept ? Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(previousEnd, end) / sweepStep), 1, MaxSweeps) : 1;
        for (int i = 1; i <= count; i++)
        {
            float t = (float)i / count;
            WeaponBeam.Notify(Vector3.Lerp(previousStart, start, t), Vector3.Lerp(previousEnd, end, t));
        }
        swept = true;
        previousStart = start;
        previousEnd = end;
    }

    private void Hide()
    {
        visible = false;
        ratio = 0f;
        if (line)
            line.SetActive(false);
        foreach (ParticleSystem particle in particles)
            if (particle)
                particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // beamRoot는 손에서 떼어 두었으므로 무기가 꺼지거나 없어질 때 직접 정리한다
    private void OnDisable()
    {
        pressed = false;
        Hide();
    }

    private void OnDestroy()
    {
        if (beamRoot)
            Destroy(beamRoot.gameObject);
    }
}
