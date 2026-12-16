using UnityEngine;

// 이펙트 무기의 충전. 명세 10 w49∼w53. 배치: 무기 프리팹, WeaponFunctions의 기능1 칸에 연결
// 방송 화면: 충전이 끝나면 이펙트가 나온다. 없애려면 폭발시키거나 무기를 바꾼다
public class WeaponChargeEffect : WeaponFunction
{
    [Tooltip("충전 이펙트(무기 프리팹 안의 자식 오브젝트, Looping 켬)")]
    [SerializeField] private ParticleSystem chargeEffect;
    [Tooltip("폭발 이펙트(무기 프리팹 안의 자식 오브젝트, Looping 끔)")]
    [SerializeField] private ParticleSystem burstEffect;
    [Tooltip("충전 이펙트가 켜질 때까지 누르고 있어야 하는 시간(초)")]
    [SerializeField, Min(0f)] private float holdSeconds = 1f;

    private bool holding;
    private bool charged;
    private float holdTime;

    public bool Charged => charged;

    // Play On Awake가 켜져 있어도 보이지 않게 오브젝트째 끈다
    private void Awake()
    {
        Hide(chargeEffect);
        Hide(burstEffect);
    }

    public override void Enter()
    {
        holding = true;
        holdTime = 0f;
    }

    public override void Exit()
    {
        holding = false;
    }

    private void Update()
    {
        if (!holding || charged)
            return;
        holdTime += Time.deltaTime;
        if (holdTime < holdSeconds)
            return;
        charged = true;
        Show(chargeEffect);
    }

    public void Burst()
    {
        if (!charged)
            return;
        charged = false;
        holding = false; // 기능1을 계속 누르고 있어도 다시 눌러야 충전한다(w52)
        Hide(chargeEffect);
        Hide(burstEffect); // 앞선 폭발이 남아 있으면 처음부터 다시 재생한다
        Show(burstEffect);
    }

    private static void Show(ParticleSystem effect)
    {
        if (!effect)
            return;
        effect.gameObject.SetActive(true);
        effect.Play(true);
    }

    private static void Hide(ParticleSystem effect)
    {
        if (effect)
            effect.gameObject.SetActive(false);
    }
}
