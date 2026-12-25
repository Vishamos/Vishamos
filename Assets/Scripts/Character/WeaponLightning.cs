using UnityEngine;

// 누르는 동안 구체에서 몸통 앞쪽으로 전기를 내보낸다. 명세 10 w69∼w73. 배치: 무기 프리팹 루트, WeaponFunctions의 기능1 칸에 연결
// 방송 화면: 기본은 꺼짐이고 누르는 동안만 보인다. 쓰지 않으려면 기능1 칸을 비운다
[DefaultExecutionOrder(100)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter 등)보다 뒤
public class WeaponLightning : WeaponFunction
{
    [Tooltip("전기가 나오는 구체. 나가는 동안 림이 밝아진다")]
    [SerializeField] private Renderer orb;
    [Tooltip("본줄기 오브젝트(빈 오브젝트). 바로 아래 자식의 Line Renderer들이 같은 모양을 그린다. 색과 굵기는 Line Renderer에서 정한다. 실행하면 손에서 떼어 구체에 맞춘다")]
    [SerializeField] private Transform bolt;
    [Tooltip("전기 길이(m)")]
    [SerializeField, Min(0.1f)] private float length = 1.5f;
    [Tooltip("모양을 새로 만드는 간격(초)")]
    [SerializeField, Min(0.01f)] private float interval = 0.05f;
    [Tooltip("본줄기가 좌우·위아래로 꺾이는 폭(m)")]
    [SerializeField, Min(0f)] private float jitter = 0.07f;
    [Tooltip("잔가지 수. 실행 중에는 바뀌지 않는다")]
    [SerializeField, Range(0, 6)] private int branchCount = 3;
    [Tooltip("잔가지 굵기(본줄기에 대한 비율)")]
    [SerializeField, Range(0.05f, 1f)] private float branchWidth = 0.45f;
    [Tooltip("나가는 동안 구체 림 세기에 곱할 값")]
    [SerializeField, Min(1f)] private float rimBoost = 2f;

    private const int TrunkPoints = 14;
    private const int BranchPoints = 6;
    private static readonly int RimIntensityId = Shader.PropertyToID("_RimIntensity");

    private readonly Vector3[] trunk = new Vector3[TrunkPoints];
    private readonly Vector3[] branch = new Vector3[BranchPoints];
    private LineRenderer[] trunkLines = new LineRenderer[0];
    private LineRenderer[][] branchLines = new LineRenderer[0][];
    private MaterialPropertyBlock block;
    private float baseRim;
    private Transform chest;
    private Transform characterRoot;
    private bool firing;
    private float untilReshape;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (orb && orb.sharedMaterial && orb.sharedMaterial.HasFloat(RimIntensityId))
            baseRim = orb.sharedMaterial.GetFloat(RimIntensityId);
        if (bolt)
        {
            // 손 아래에 두면 왼손 반전(w33)이 모양에 섞인다
            bolt.SetParent(null, false);
            bolt.localScale = Vector3.one;
            trunkLines = bolt.GetComponentsInChildren<LineRenderer>(true);
            CreateBranches();
            SetPointCount(trunkLines, TrunkPoints);
            bolt.gameObject.SetActive(false);
        }
        FindChest();
    }

    private void CreateBranches()
    {
        branchLines = new LineRenderer[branchCount][];
        for (int i = 0; i < branchCount; i++)
        {
            branchLines[i] = new LineRenderer[trunkLines.Length];
            for (int k = 0; k < trunkLines.Length; k++)
            {
                LineRenderer line = Instantiate(trunkLines[k], bolt, false);
                line.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                line.widthMultiplier *= branchWidth;
                branchLines[i][k] = line;
            }
            SetPointCount(branchLines[i], BranchPoints);
        }
    }

    private void FindChest()
    {
        Animator animator = transform.parent ? transform.parent.GetComponentInParent<Animator>() : null;
        characterRoot = animator ? animator.transform : transform.root;
        if (animator && animator.isHuman)
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        if (!chest)
            Debug.LogWarning("[무기] 모델에 Chest 뼈가 없어 전기가 캐릭터 루트의 앞쪽으로 나갑니다. 모델의 Humanoid 설정에서 Chest를 연결하세요.", this);
    }

    public override void Enter()
    {
        if (!bolt || !orb)
            return;
        firing = true;
        untilReshape = 0f;
        SetRim(baseRim * rimBoost);
    }

    public override void Exit()
    {
        Stop();
    }

    private void LateUpdate()
    {
        if (!firing)
            return;
        bolt.SetPositionAndRotation(orb.transform.position, Quaternion.LookRotation(chest ? chest.forward : characterRoot.forward));
        untilReshape -= Time.deltaTime;
        if (untilReshape <= 0f)
        {
            untilReshape = interval;
            Reshape();
        }
        if (!bolt.gameObject.activeSelf)
            bolt.gameObject.SetActive(true);
    }

    private void Reshape()
    {
        float step = length / (TrunkPoints - 1);
        trunk[0] = Vector3.zero;
        for (int i = 1; i < TrunkPoints; i++)
        {
            Vector2 offset = Random.insideUnitCircle * jitter;
            trunk[i] = new Vector3(offset.x, offset.y, step * i);
        }
        SetPoints(trunkLines, trunk);

        for (int b = 0; b < branchLines.Length; b++)
        {
            int start = Random.Range(2, TrunkPoints - 4);
            Vector2 side = Random.insideUnitCircle.normalized * 0.7f;
            Vector3 advance = new Vector3(side.x, side.y, 1f) * (step * Random.Range(0.5f, 0.9f));
            branch[0] = trunk[start];
            for (int i = 1; i < BranchPoints; i++)
                branch[i] = branch[0] + advance * i + Random.insideUnitSphere * (jitter * 0.5f);
            SetPoints(branchLines[b], branch);
        }
    }

    private static void SetPointCount(LineRenderer[] lines, int count)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].useWorldSpace = false;
            lines[i].positionCount = count;
        }
    }

    private static void SetPoints(LineRenderer[] lines, Vector3[] points)
    {
        for (int i = 0; i < lines.Length; i++)
            lines[i].SetPositions(points);
    }

    private void SetRim(float value)
    {
        block.SetFloat(RimIntensityId, value);
        orb.SetPropertyBlock(block);
    }

    private void Stop()
    {
        if (!firing)
            return;
        firing = false;
        if (bolt)
            bolt.gameObject.SetActive(false);
        if (orb)
            orb.SetPropertyBlock(null);
    }

    // bolt는 손에서 떼어 두었으므로 무기가 꺼지거나 없어질 때 직접 정리한다
    private void OnDisable()
    {
        Stop();
    }

    private void OnDestroy()
    {
        if (bolt)
            Destroy(bolt.gameObject);
    }
}
