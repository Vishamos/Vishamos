using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;
using UnityEngine;

// Body(31) 프레임 수신·보관. 명세 07 §4.1∼4.3, Body 규약 v2(2026-11-23판).
// 해석·보관까지만 한다. 스무딩·캐릭터 적용은 이 값을 읽는 쪽이 한다.
// 미러(거울)를 항상 적용해 보관한다(명세 07 4.3i): x 부호를 바꾸고 왼쪽/오른쪽 번호를 서로 바꾼다(Body §4).
// 그래서 BodyFrame의 왼쪽/오른쪽은 캐릭터 기준이다. 사람이 오른손을 들면 캐릭터의 왼손(Left…)이 올라가고,
// 카메라를 마주 본 캐릭터에서는 화면 같은 쪽 손이 올라가 거울처럼 보인다.

public enum EReceiveState
{
    None,       // 한 번도 받지 않음
    Receiving,  // 수신 중
    NoSignal,   // 마지막 프레임 후 1초 경과, 또는 Synapse 연결 끊김 (값은 유지)
}

// 몸 33점 번호 = BodyFrame.PosePosition·PoseVisibility의 인덱스. MediaPipe Pose 순서 그대로(Body §2.1, §3.1). 미러 후라 왼쪽/오른쪽은 캐릭터 기준
public enum EBodyParts
{
    nose,
    left_eye_inner,
    left_eye,
    left_eye_outer,
    right_eye_inner,
    right_eye,
    right_eye_outer,
    left_ear,
    right_ear,
    mouth_left,
    mouth_right,
    left_shoulder,
    right_shoulder,
    left_elbow,
    right_elbow,
    left_wrist,
    right_wrist,
    left_pinky,
    right_pinky,
    left_index,
    right_index,
    left_thumb,
    right_thumb,
    left_hip,
    right_hip,
    left_knee,
    right_knee,
    left_ankle,
    right_ankle,
    left_heel,
    right_heel,
    left_foot_index,
    right_foot_index,
    max,
}

// 손 21점 번호 = BodyFrame.LeftHand·RightHand의 인덱스. MediaPipe Hand 순서 그대로, 손가락은 뿌리 → 끝(Body §2.1, §3.2)
public enum EHandParts
{
    wrist,             // 항상 (0, 0, 0). 손 좌표의 원점
    thumb_cmc,
    thumb_mcp,
    thumb_ip,
    thumb_tip,
    index_finger_mcp,
    index_finger_pip,
    index_finger_dip,
    index_finger_tip,
    middle_finger_mcp,
    middle_finger_pip,
    middle_finger_dip,
    middle_finger_tip,
    ring_finger_mcp,
    ring_finger_pip,
    ring_finger_dip,
    ring_finger_tip,
    pinky_mcp,
    pinky_pip,
    pinky_dip,
    pinky_tip,
    max,
}

// 가장 최근 Body 프레임. 배열은 한 번만 만들고 수신할 때마다 덮어쓴다(명세 3.4f).
// 읽는 쪽은 값을 바꾸지 않는다.
public class BodyFrame
{
    public byte Flags;
    public uint Seq;
    public uint TimestampMs;
    public readonly Vector3[] PosePosition = new Vector3[(int)EBodyParts.max]; // 골반 중심 원점, m
    public readonly float[] PoseVisibility = new float[(int)EBodyParts.max];
    public readonly Vector3[] LeftHand = new Vector3[(int)EHandParts.max];      // 손목 원점, m
    public readonly Vector3[] RightHand = new Vector3[(int)EHandParts.max];
    public Quaternion LeftPalm = Quaternion.identity;
    public Quaternion RightPalm = Quaternion.identity;

    public Vector3 Root;  // 카메라 기준 골반 중심, m (z는 음수)
    public bool HasRoot;  // 한 번이라도 유효한 루트 위치를 받았나 (4.3g)

    public bool BodyDetected => (Flags & 0x01) != 0;
    public bool LeftHandDetected => (Flags & 0x02) != 0;
    public bool RightHandDetected => (Flags & 0x04) != 0;
    public bool RootValid => (Flags & 0x08) != 0; // 이 프레임의 루트 위치가 유효한가
}

public class BodyReceiveManager : SingletonMonoBehaviour<BodyReceiveManager>
{
    private const byte From = 31;
    private const byte Kind = 31;
    private const byte Version = 2;
    private const int PacketLength = 1092;
    private const int HeaderLength = 16;
    private const float SignalTimeout = 1f; // 4.2e: 코드 상수

    // float 인덱스 (오프셋 16부터, Body §2 바이트 표 기준). 몸 132 + 손 67 × 2 + 루트 3 = 269개
    private const int LeftHandIndex = 132;   // 사람 왼손 → 미러 후 캐릭터 오른손
    private const int RightHandIndex = 199;  // 사람 오른손 → 미러 후 캐릭터 왼손
    private const int RootIndex = 266; // byte 1080. Body §2 C# 예의 "f[268..270]"은 오기(명세 07 §7)

    public BodyFrame Frame { get; } = new BodyFrame();

    // 미러 때 몸 점 번호 짝: 사람의 i번 점이 캐릭터의 MirrorPose[i]번 점이 된다. 코(0)만 자기 자신.
    private static readonly int[] MirrorPose =
    {
        0,              // nose
        4, 5, 6,        // left_eye_inner·eye·outer ↔ right_…
        1, 2, 3,
        8, 7,           // ear
        10, 9,          // mouth
        12, 11, 14, 13, 16, 15, 18, 17, 20, 19, 22, 21, // 어깨·팔꿈치·손목·새끼·검지·엄지
        24, 23, 26, 25, 28, 27, 30, 29, 32, 31,         // 골반·무릎·발목·뒤꿈치·발끝
    };

    // 받을 때마다 +1. 읽는 쪽이 새 프레임 여부를 판단한다(seq는 재시작 때 되돌아가므로 쓰지 않음).
    private int frameId;
    public int FrameId
    {
        get => frameId;
        private set
        {
            int before = frameId;
            frameId = value;
            if(before != frameId)
                OnChangeFrameID?.Invoke(value);
        }
    }

    public event Action<int> OnChangeFrameID;

    // 트래커 재시작(seq 감소) 횟수. 바뀌면 읽는 쪽이 필터 등 상태를 초기화한다(4.2g).
    public int RestartCount { get; private set; }
    
    public float LastReceivedTime { get; private set; } // Time.realtimeSinceStartup (4.2b)

    public EReceiveState State
    {
        get
        {
            if (FrameId == 0) return EReceiveState.None;
            if (disconnected) return EReceiveState.NoSignal;
            return Time.realtimeSinceStartup - LastReceivedTime > SignalTimeout
                ? EReceiveState.NoSignal
                : EReceiveState.Receiving;
        }
    }

    private bool disconnected;
    private bool loggedDrop;
    private bool loggedNonFinite;

    // 명세 07 §4.3j 수신 통계. body_stats(3.6)가 켜져 있을 때만 모은다. 저장하지 않는다
    // 수신 스레드(RecordArrival)와 메인 스레드(Update)가 같이 쓰므로 statsLock 안에서 다룬다(3.4i)
    private const float StatsSeconds = 5f;
    private readonly object statsLock = new object();
    private bool statsEnabled; // 메인 스레드만 바꾼다
    private float statsWindowStart;
    private int statsCount;
    private long statsGaps;
    private int statsCameraCount;
    private double statsCameraSum;
    private double statsCameraMax;
    private double statsArrivalMax;
    private double statsLatencySum;
    private double statsLatencyMin;
    private double statsLatencyMax;
    private double statsLatencyBase; // 켠 뒤(또는 재시작 뒤) 지금까지의 최솟값
    private bool statsHasPrev;       // 이전 프레임 값이 있나(켠 직후·재시작 직후에는 없음)
    private uint statsPrevSeq;
    private uint statsPrevTimestamp;
    private double statsPrevArrivalMs;

    // 인스펙터 체크와 config.set body_stats가 이 한 값을 공유한다. 기본 꺼짐
    [SerializeField] private bool viewBodyStats = false;

    public bool StatsEnabled
    {
        get => viewBodyStats;
        set
        {
            viewBodyStats = value;
            SyncStats();
        }
    }

    // 명세 01 §3.6r. 저장하지 않는다(3.6l과 같이 config.json을 쓰지 않음)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("body_stats", value =>
        {
            if (value.Type != JTokenType.Boolean)
                return SocketManager.EConfigResult.Invalid;
            if (Instance)
                Instance.StatsEnabled = (bool)value;
            return SocketManager.EConfigResult.Handled;
        }, () => Instance && Instance.StatsEnabled);
    }

    // 켜고 끌 때 창·기준을 처음부터 다시 잡는다
    private void SyncStats()
    {
        if (statsEnabled == viewBodyStats)
            return;
        lock (statsLock)
        {
            statsEnabled = viewBodyStats;
            ResetStatsWindow();
            statsLatencyBase = double.MaxValue;
            statsHasPrev = false;
        }
    }

    private static double NowMs() => System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

    private void ResetStatsWindow()
    {
        statsWindowStart = Time.realtimeSinceStartup;
        statsCount = 0;
        statsGaps = 0;
        statsCameraCount = 0;
        statsCameraSum = 0;
        statsCameraMax = 0;
        statsArrivalMax = 0;
        statsLatencySum = 0;
        statsLatencyMin = double.MaxValue;
        statsLatencyMax = double.MinValue;
    }

    // 수신 스레드에서 메시지마다 부른다. 메인 스레드가 버린 프레임도 센다(3.4i). Unity API를 부르지 않는다
    public void RecordArrival(byte[] buffer, int length)
    {
        if (!IsBodyPacket(buffer, length))
            return;
        ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(buffer, 0, length);
        uint seq = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8));
        uint timestamp = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12));
        lock (statsLock)
        {
            if (statsEnabled)
                RecordStats(seq, timestamp);
        }
    }

    // seq 감소(4.3e 재시작)면 이전 프레임·지연 기준 최솟값을 처음부터 다시 잡는다
    private void RecordStats(uint seq, uint timestamp)
    {
        double now = NowMs();
        if (statsHasPrev && seq < statsPrevSeq)
        {
            statsHasPrev = false;
            statsLatencyBase = double.MaxValue;
        }

        statsCount++;
        if (statsHasPrev)
        {
            if (seq > statsPrevSeq + 1)
                statsGaps += seq - statsPrevSeq - 1;
            double camera = (int)(timestamp - statsPrevTimestamp);
            if (camera >= 0)
            {
                statsCameraCount++;
                statsCameraSum += camera;
                if (camera > statsCameraMax)
                    statsCameraMax = camera;
            }
            double arrival = now - statsPrevArrivalMs;
            if (arrival > statsArrivalMax)
                statsArrivalMax = arrival;
        }

        double latency = now - timestamp;
        statsLatencySum += latency;
        if (latency < statsLatencyMin)
            statsLatencyMin = latency;
        if (latency > statsLatencyMax)
            statsLatencyMax = latency;
        if (latency < statsLatencyBase)
            statsLatencyBase = latency;

        statsHasPrev = true;
        statsPrevSeq = seq;
        statsPrevTimestamp = timestamp;
        statsPrevArrivalMs = now;
    }

    private void Update()
    {
        SyncStats(); // 인스펙터에서 바꾼 값 반영
        if (!statsEnabled)
            return;
        float elapsed = Time.realtimeSinceStartup - statsWindowStart;
        if (elapsed < StatsSeconds)
            return;

        int count;
        long gaps;
        double cameraAvg;
        double cameraMax;
        double arrivalMax;
        double jitter;
        double growth;
        lock (statsLock)
        {
            count = statsCount;
            gaps = statsGaps;
            cameraAvg = statsCameraCount > 0 ? statsCameraSum / statsCameraCount : 0;
            cameraMax = statsCameraMax;
            arrivalMax = statsArrivalMax;
            jitter = statsLatencyMax - statsLatencyMin;
            growth = count > 0 ? statsLatencySum / count - statsLatencyBase : 0;
            ResetStatsWindow();
        }

        if (count == 0)
        {
            SocketManager.Report("info", "[Body 통계] 수신 0개");
        }
        else
        {
            double rate = count / (double)elapsed;
            SocketManager.Report("info",
                $"[Body 통계] 수신 {count}개(초당 {rate.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}), " +
                $"seq 건너뜀 {gaps}, 카메라 간격 평균 {Math.Round(cameraAvg)}ms·최대 {Math.Round(cameraMax)}ms, " +
                $"도착 간격 최대 {Math.Round(arrivalMax)}ms, 지연 흔들림 {Math.Round(jitter)}ms, 지연 증가 {Math.Round(growth)}ms");
        }
    }

    // SocketManager가 메인 스레드에서 매 프레임 최신 하나만 넘긴다(3.4i). buffer는 호출이 끝나면 재사용되므로 보관하지 않는다.
    public void Receive(byte[] buffer, int length)
    {
        if (!IsValid(buffer, length))
            return;

        ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(buffer, 0, length);

        // Body는 float가 4바이트 경계에 정렬되어 있어 복사 없이 float로 본다(Body §2). 리틀 엔디언 PC 전제.
        ReadOnlySpan<float> f = MemoryMarshal.Cast<byte, float>(data.Slice(HeaderLength, PacketLength - HeaderLength));

        // NaN·Inf가 하나라도 있으면 프레임째 버리고 이전 프레임을 유지한다(스무딩이 이전 값에서 이어 계산해 한 번 들어가면 계속 깨짐)
        for (int i = 0; i < f.Length; i++)
        {
            if (float.IsFinite(f[i]))
                continue;
            if (!loggedNonFinite)
            {
                loggedNonFinite = true;
                Debug.LogWarning("[Body] NaN·무한대 값이 있는 프레임을 버렸습니다(처음 한 번만 표시). VishasBody를 확인하세요.");
            }
            return;
        }

        uint seq = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8));

        if (FrameId > 0 && seq < Frame.Seq)
            RestartCount++; // 4.3e. seq가 건너뛰는 것은 정상이라 무시

        // 미러: 손 검출 비트(bit1 왼손, bit2 오른손)를 서로 바꾼다
        byte flags = data[4];
        Frame.Flags = (byte)((flags & ~0x06) | ((flags & 0x02) << 1) | ((flags & 0x04) >> 1));
        Frame.Seq = seq;
        Frame.TimestampMs = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12));

        for (int i = 0; i < (int)EBodyParts.max; i++)
        {
            int o = i * 4;
            int m = MirrorPose[i];
            Frame.PosePosition[m] = new Vector3(-f[o], f[o + 1], f[o + 2]);
            Frame.PoseVisibility[m] = f[o + 3];
        }

        // 미러: 사람 왼손 데이터 → 캐릭터 오른손, 사람 오른손 → 캐릭터 왼손
        ReadHand(f, LeftHandIndex, Frame.RightHand, ref Frame.RightPalm);
        ReadHand(f, RightHandIndex, Frame.LeftHand, ref Frame.LeftPalm);

        if (Frame.RootValid) // 4.3g: 무효면 이전 값 유지
        {
            Frame.Root = new Vector3(-f[RootIndex], f[RootIndex + 1], f[RootIndex + 2]);
            Frame.HasRoot = true;
        }

        LastReceivedTime = Time.realtimeSinceStartup;
        disconnected = false;
        FrameId++;
    }

    // Synapse 연결이 끊기면 SocketManager가 호출한다. 바로 신호 없음, 값은 유지(4.2d).
    public void OnDisconnected()
    {
        disconnected = true;
    }

    private static bool IsBodyPacket(byte[] buffer, int length) =>
        length == PacketLength && buffer[1] == From && buffer[2] == Kind && buffer[3] == Version;

    private bool IsValid(byte[] buffer, int length)
    {
        if (IsBodyPacket(buffer, length))
            return true;

        // 4.1c: 처음 한 번만 로그 (v1 트래커를 켜 두면 초당 수십 번 버리므로)
        if (!loggedDrop)
        {
            loggedDrop = true;
            string got = length >= 4 ? $"종류 {buffer[2]}, 버전 {buffer[3]}, " : "";
            Debug.LogWarning($"[Body] 버린 메시지: {got}길이 {length} (기대: 종류 {Kind}, 버전 {Version}, 길이 {PacketLength})");
        }
        return false;
    }

    private static void ReadHand(ReadOnlySpan<float> f, int start, Vector3[] points, ref Quaternion palm)
    {
        for (int j = 0; j < (int)EHandParts.max; j++)
        {
            int o = start + j * 3;
            points[j] = new Vector3(-f[o], f[o + 1], f[o + 2]);
        }

        int q = start + (int)EHandParts.max * 3;
        // 4.3d: (0,0,0,0)이면 회전 없음 → 이전 회전 유지
        // 미러: x축 반사(M·R·M)는 쿼터니언에서 (qx, −qy, −qz, qw). 손가락 방향·손바닥 방향이 점과 같이 반사된다
        if (f[q] != 0f || f[q + 1] != 0f || f[q + 2] != 0f || f[q + 3] != 0f)
            palm = new Quaternion(f[q], -f[q + 1], -f[q + 2], f[q + 3]);
    }
}
