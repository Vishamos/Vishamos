using System;
using MyMath;
using UnityEngine;

// Body 프레임(BodyReceiveManager)을 필터링해 보관하고, 에디터 기즈모로 점을 그린다.
// 기즈모는 에디터 전용이라 빌드(방송 화면)에는 나오지 않는다(CLAUDE.md 안전 규칙 1).
// Game 뷰에서 보려면 Game 뷰 툴바의 Gizmos 버튼을 켠다.
public class MainCharacter : MonoBehaviour
{
    private const int BodyPointCount = (int)EBodyParts.max;
    private const float VisibleThreshold = 0.4f;

    [Header("필터 (One Euro, 이슈 #4)")]
    [SerializeField] private bool useFilter = false;     // 몸 점·루트·손. 끄면 받은 값 그대로
    [SerializeField] private bool useRootFilter = false; // useFilter가 꺼져 있어도 루트만 거른다
    [SerializeField] [Range(0.01f, 5f)] private float minCutoff = 1f;
    [SerializeField] [Range(0.0f, 10f)] private float beta = 0f;

    [Header("디버그 기즈모 (에디터 전용)")]
    [SerializeField] private bool drawGizmos = false;
    [SerializeField] private float bodyGizmoRadius = 0.03f;
    [SerializeField] private float handGizmoRadius = 0.008f;

    // 필터 결과. 캐릭터 기준 좌표(미러 적용됨). 휴머노이드 적용도 이 값을 쓴다.
    private readonly EuroPoints bodyFilter = new(BodyPointCount);
    private readonly Vector3[] bodyPos = new Vector3[BodyPointCount];      // 골반 원점
    private readonly bool[] bodyVisible = new bool[BodyPointCount];
    private bool hasBody;

    private readonly EuroPoints rootFilter = new(1);
    private Vector3 rootPos;                                                  // 원점 없음(명세 02 m7)

    private readonly HandTrack leftHand = new();
    private readonly HandTrack rightHand = new();

    private int lastRestart;

    private void Start()
    {
        if (MainManager.Instance.MainCharacter)
        {
            Destroy(gameObject);
            return;
        }

        MainManager.Instance.MainCharacter = this;
        BodyReceiveManager.Instance.OnChangeFrameID += OnChangeBodyFrameID;
    }

    private void OnDestroy()
    {
        BodyReceiveManager.Instance.OnChangeFrameID -= OnChangeBodyFrameID;
    }

    private void OnChangeBodyFrameID(int value)
    {
        var receiver = BodyReceiveManager.Instance;
        var frame = receiver.Frame;

        if (receiver.RestartCount != lastRestart) // 트래커 재시작: 전부 초기화
        {
            lastRestart = receiver.RestartCount;
            bodyFilter.Reset();
            rootFilter.Reset();
            leftHand.RequestReset();
            rightHand.RequestReset();
        }

        if (!frame.BodyDetected) // 몸을 놓치면 표시를 끄고, 다시 잡히면 초기화
        {
            hasBody = false;
            bodyFilter.Reset();
            rootFilter.Reset();
            leftHand.RequestReset();
            rightHand.RequestReset();
            return;
        }

        bodyFilter.Filter(frame.PosePosition, bodyPos, frame.TimestampMs, useFilter, minCutoff, beta);
        for (int i = 0; i < BodyPointCount; i++)
            bodyVisible[i] = frame.PoseVisibility[i] > VisibleThreshold;
        hasBody = true;

        UpdateRoot(frame);
        leftHand.Update(frame.LeftHandDetected, frame.LeftHand, frame.TimestampMs, useFilter, minCutoff, beta);
        rightHand.Update(frame.RightHandDetected, frame.RightHand, frame.TimestampMs, useFilter, minCutoff, beta);
    }

    // 루트 위치: 유효한 프레임만 필터에 넣고, 무효면 이전 위치 유지(명세 07 4.3g)
    private void UpdateRoot(BodyFrame frame)
    {
        if (!frame.RootValid)
            return;

        rootPos = rootFilter.Filter(frame.Root, frame.TimestampMs, useFilter || useRootFilter, minCutoff, beta);
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos || !Application.isPlaying || !hasBody)
            return;

        // 캐릭터 트랜스폼(위치·y 180° 회전) + 루트 위치를 한 번에 적용해 캐릭터 기준 좌표를 그대로 그린다
        Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.Translate(rootPos);

        Gizmos.color = Color.cyan;
        for (int i = 0; i < BodyPointCount; i++)
        {
            if (bodyVisible[i])
                Gizmos.DrawSphere(bodyPos[i], bodyGizmoRadius);
        }

        DrawHand(leftHand, bodyPos[(int)EBodyParts.left_wrist], Color.yellow);
        DrawHand(rightHand, bodyPos[(int)EBodyParts.right_wrist], Color.magenta);

        Gizmos.matrix = Matrix4x4.identity;
    }

    private void DrawHand(HandTrack hand, Vector3 wrist, Color color)
    {
        if (!hand.Visible)
            return;

        // 손 좌표는 손목 원점, 축은 캐릭터 기준이라 손목 위치를 더하기만 한다(회전 없음, Body §3.2)
        Gizmos.color = color;
        for (int i = 0; i < HandTrack.PointCount; i++)
            Gizmos.DrawSphere(wrist + hand.Pos[i], handGizmoRadius);
    }
}
