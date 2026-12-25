using System.Collections;
using UnityEngine;

// 누를 때마다 바닥에 놓는 소품을 캐릭터 앞에 소환하거나 되돌린다. 명세 10 w78. 배치: 무기 프리팹, WeaponFunctions의 기능 칸에 연결
// 방송 화면: 소환한 동안 소품이 나온다. 기본은 나오지 않고, 다시 누르거나 무기를 바꾸면 사라진다(w78-2)
public class WeaponSummon : WeaponFunction
{
    [Tooltip("소환할 프리팹. 원점이 캐릭터 발밑이고 +Z가 캐릭터 앞이다")]
    [SerializeField] private GameObject prefab;
    [Tooltip("누른 뒤 나타나거나 사라지기 시작할 때까지의 시간(초). 소환 동작에 맞춘다")]
    [SerializeField, Min(0f)] private float delay = 0.4f;
    [Tooltip("솟아오르거나 가라앉는 시간(초)")]
    [SerializeField, Min(0.01f)] private float growTime = 0.3f;
    [Tooltip("솟아오를 때 원래 높이를 넘었다 돌아오는 정도. 0이면 넘지 않는다")]
    [SerializeField, Range(0f, 1f)] private float bounce = 0.35f;

    private GameObject summoned;
    private Coroutine running;

    public override void Enter()
    {
        if (prefab && running == null)
            running = StartCoroutine(Toggle());
    }

    private void OnDestroy()
    {
        if (summoned)
            Destroy(summoned);
    }

    private IEnumerator Toggle()
    {
        yield return new WaitForSeconds(delay);
        bool appear = !summoned;
        if (appear)
        {
            // 클립이 Animator 기준이라 그 자리에 놓아야 망치와 맞는다. 자식으로 두면 걸을 때 끌려다녀서 월드에 둔다
            Animator animator = GetComponentInParent<Animator>();
            Transform origin = animator ? animator.transform : transform.root;
            summoned = Instantiate(prefab, origin.position, origin.rotation);
            summoned.transform.localScale = Vector3.Scale(prefab.transform.localScale, origin.lossyScale);
        }

        Vector3 full = summoned.transform.localScale;
        for (float t = 0f; t < growTime && summoned; t += Time.deltaTime)
        {
            float k = t / growTime;
            float height = appear ? k + bounce * Mathf.Sin(k * Mathf.PI) : 1f - k;
            summoned.transform.localScale = new Vector3(full.x, full.y * height, full.z);
            yield return null;
        }

        if (summoned && appear)
            summoned.transform.localScale = full;
        else if (summoned)
            Destroy(summoned);
        running = null;
    }
}
