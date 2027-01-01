using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.WebSockets;
using Newtonsoft.Json.Linq;
using UnityEngine;


public class SocketManager : SingletonMonoBehaviour<SocketManager>
{
    // 명세 01 §3.1: 이름은 Synapse §3a와 같다
    public enum EState { Waiting, Connecting, Registering, Connected, Failed }

    // Applied: config.json에 저장할 값을 바꿈. Handled: 적용했지만 저장할 값이 없음(3.6l) 또는 이미 알림을 보냄(3.6k)
    public enum EConfigResult { Invalid, Applied, Handled }

    private const int MySignature = 11;
    private const int ControllerSignature = 41;
    private const int MaxMessageBytes = 65536;
    private const int ConnectTimeoutMs = 5000;
    private const int CloseTimeoutMs = 1000;
    private const float MaxConfigSeconds = 60f;
    private const int MaxControllerMessageChars = 200; // 3.6m

    public EState State { get; private set; } = EState.Waiting;

    // 명세 01 §3.6r: 키별 처리는 그 기능이 키 이름으로 등록한다. 등록 순서가 config.get 답의 순서
    private static readonly List<string> configKeys = new List<string>();
    private static readonly Dictionary<string, int> configOrder = new Dictionary<string, int>(); // 없으면 OtherConfigOrder
    private static int firstConfigOrder; // 등록된 순서 번호 중 가장 작은 것
    private static int lastConfigOrder; // 등록된 순서 번호 중 가장 큰 것
    private static readonly Dictionary<string, (Func<JToken, EConfigResult> set, Func<JToken> get)> configHandlers =
        new Dictionary<string, (Func<JToken, EConfigResult> set, Func<JToken> get)>();

    // 명세 01 §3.6r: config 밖의 메시지 종류는 기능 쪽이 type 이름과 송신원으로 등록한다
    private static readonly Dictionary<string, Dictionary<long, Func<JObject, bool>>> messageHandlers =
        new Dictionary<string, Dictionary<long, Func<JObject, bool>>>();

    private ClientWebSocket client;
    private CancellationTokenSource lifeCts;
    private CancellationTokenSource connCts;
    private string stopReason;
    private readonly byte[] buffer = new byte[MaxMessageBytes]; // 수신 스레드 전용

    // 3.4i: 수신 스레드가 넣고 메인 스레드가 Update에서 꺼낸다. 바이너리는 송신원마다 최신 하나
    private readonly ConcurrentQueue<string> texts = new ConcurrentQueue<string>();
    private readonly object latestLock = new object();
    private byte[] bodyLatest = new byte[MaxMessageBytes];
    private byte[] bodyWork = new byte[MaxMessageBytes];
    private int bodyLatestLength;
    private byte[] faceLatest = new byte[MaxMessageBytes];
    private byte[] faceWork = new byte[MaxMessageBytes];
    private int faceLatestLength;
    private bool hasUnknown;
    private int unknownFrom;
    private byte unknownKind;
    private byte unknownVersion;
    private int unknownLength;
    private volatile bool overflowed;
    private readonly HashSet<int> loggedUnknownBinary = new HashSet<int>();
    private readonly HashSet<string> loggedWrongFrom = new HashSet<string>();
    private readonly HashSet<int> loggedBadFormat = new HashSet<int>();
    private readonly HashSet<string> loggedUnknownType = new HashSet<string>();
    private readonly HashSet<int> loggedReceiveError = new HashSet<int>();
    private readonly Queue<byte[]> outbox = new Queue<byte[]>();
    private bool sending;

    // 명세 01 3.6c: Unity 로그에만 붙이는 받은 값(한 줄 JSON, 앞 200자)
    private static string ShortValue(JToken value)
    {
        string s = value.ToString(Newtonsoft.Json.Formatting.None);
        return s.Length <= 200 ? s : s.Substring(0, 200) + "…";
    }

    // 3.6d. controllerMessage가 있으면 컨트롤러 log에는 그 문장을 보낸다(3.6m)
    public static void Report(string level, string message, string controllerMessage = null)
    {
        switch (level)
        {
            case "error": Debug.LogError(message); break;
            case "warn": Debug.LogWarning(message); break;
            default: Debug.Log(message); break;
        }

        // 3.6e: 연결 전 로그는 컨트롤러로 보내지 않는다
        if (!Instance || Instance.State != EState.Connected)
            return;
        Instance.Send("log", new JObject
        {
            ["level"] = level,
            ["message"] = controllerMessage ?? message,
            ["time"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
    }

    protected override void OnStart()
    {
        if (!FileIOManager.HasServer)
            return; // FileIO가 에러 로그를 남김

        lifeCts = new CancellationTokenSource();
        _ = RunAsync(lifeCts.Token);
    }

    private void OnDestroy()
    {
        if (lifeCts == null)
            return;

        // 3.5: 정상 종료(1000)를 최대 1초 보낸 뒤 수신 대기를 취소한다.
        // 메인 스레드에서 기다리므로 Task.Run으로 동기화 컨텍스트를 피한다(교착 방지)
        ClientWebSocket ws = client;
        if (ws != null && ws.State == WebSocketState.Open)
        {
            try
            {
                Task.Run(() => ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None))
                    .Wait(CloseTimeoutMs);
            }
            catch (Exception) { }
        }

        lifeCts.Cancel(); // Dispose하지 않는다: 남은 await가 이 토큰을 확인한 뒤 끝나야 함
        lifeCts = null;
    }

    private async Awaitable RunAsync(CancellationToken token)
    {
        // 3.2f: 주소를 만들 수 없으면 재시도하지 않는다
        if (!Uri.TryCreate($"ws://{FileIOManager.GetServer}:{FileIOManager.GetPort}/", UriKind.Absolute, out Uri uri))
        {
            SetState(EState.Failed, "주소 형식 오류");
            Report("error", "[Synapse] 재접속을 멈춥니다: ServerHost·ServerPort로 주소를 만들 수 없습니다. " +
                $"{FileIOManager.ConfigPathLabel}를 고치고 다시 실행하세요.");
            return;
        }

        byte[] register = Encoding.UTF8.GetBytes(
            new SynapseProtocol { to = 0, from = MySignature, type = "client.register", data = "" }.ToJson());

        while (!token.IsCancellationRequested)
        {
            client = new ClientWebSocket();
            connCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            string reason = null;

            try
            {
                SetState(EState.Connecting);
                using (var cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    cts.CancelAfter(ConnectTimeoutMs);
                    try
                    {
                        await client.ConnectAsync(uri, cts.Token);
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        throw new TimeoutException($"접속 시간 초과({ConnectTimeoutMs / 1000}초)");
                    }
                }

                SetState(EState.Registering);
                connCts.CancelAfter(TimeSpan.FromSeconds(FileIOManager.GetRegisterTimeoutSeconds)); // 3.2d. 등록되면 해제
                await client.SendAsync(new ArraySegment<byte>(register), WebSocketMessageType.Text, true, connCts.Token);
                ClientWebSocket ws = client;
                CancellationToken connToken = connCts.Token;
                try
                {
                    await Task.Run(() => ReceiveLoopAsync(ws, connToken));
                }
                finally
                {
                    if (!token.IsCancellationRequested)
                        ProcessTexts(); // 끊기기 직전에 받은 에러(3.2f 404 등)를 끊김 이유에 반영
                }
                if (token.IsCancellationRequested)
                    return; // 종료 신호를 보낸 뒤 수신 루프가 정상으로 빠져나온 경우

                reason = stopReason ?? (client.CloseStatus.HasValue
                    ? $"{(int)client.CloseStatus.Value} {client.CloseStatusDescription}"
                    : "종료 신호 없음");
            }
            catch (Exception) when (token.IsCancellationRequested)
            {
                return; // 3.5c: 종료 중에는 로그를 남기지 않는다
            }
            catch (OperationCanceledException)
            {
                reason = stopReason ?? "등록 응답 시간 초과"; // connCts만 취소된 경우
            }
            catch (Exception e)
            {
                reason = e.Message;
            }
            finally
            {
                connCts.Dispose();
                connCts = null;
                client.Dispose();
                client = null;
                outbox.Clear();
                while (texts.TryDequeue(out _)) { }
                lock (latestLock)
                {
                    bodyLatestLength = 0;
                    faceLatestLength = 0;
                    hasUnknown = false;
                }
                overflowed = false;
                if (BodyReceiveManager.Instance)
                    BodyReceiveManager.Instance.OnDisconnected();
                if (FaceReceiveManager.Instance)
                    FaceReceiveManager.Instance.OnDisconnected();
                if (GameInputReceiveManager.Instance)
                    GameInputReceiveManager.Instance.OnDisconnected(); // 4.5j
                DetectState.OnDisconnected(); // 06 a42-2
            }

            SetState(EState.Failed, reason);

            if (stopReason != null)
            {
                Report("error", $"[Synapse] 재접속을 멈춥니다: {stopReason}");
                return;
            }

            try
            {
                await Awaitable.WaitForSecondsAsync(FileIOManager.GetReconnectSeconds, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // 3.4i: 수신 스레드에서 돈다. Unity API·Debug를 부르지 않고 메인 스레드가 Update에서 꺼내 처리한다
    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken token)
    {
        while (ws.State == WebSocketState.Open)
        {
            int offset = 0;
            bool overflow = false;
            ValueWebSocketReceiveResult result;
            do
            {
                // 3.4c: 64KB를 넘으면 나머지는 버퍼 앞에 덮어쓰며 끝까지 읽고 메시지를 버린다
                if (offset == buffer.Length)
                {
                    overflow = true;
                    offset = 0;
                }
                result = await ws.ReceiveAsync(buffer.AsMemory(offset), token).ConfigureAwait(false);
                offset += result.Count;
            } while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
                break;

            if (overflow)
            {
                overflowed = true;
                continue;
            }

            if (result.MessageType == WebSocketMessageType.Text)
                texts.Enqueue(Encoding.UTF8.GetString(buffer, 0, offset));
            else
                StoreBinary(offset);
        }
    }

    // 수신 스레드. 덮어쓴 이전 프레임은 버린다(3.4i)
    private void StoreBinary(int length)
    {
        if (length < 4)
            return;

        int from = buffer[1];
        if (from == 31)
        {
            BodyReceiveManager body = BodyReceiveManager.Instance;
            if (body is not null) // Unity의 == 연산자를 피한다(수신 스레드)
                body.RecordArrival(buffer, length); // 4.3j: 버린 프레임도 받은 시점에 센다
        }

        if (from == GameInputReceiveManager.From && GameInputReceiveManager.IsMousePacket(buffer, length))
        {
            GameInputReceiveManager input = GameInputReceiveManager.Instance;
            if (input is not null)
                input.StoreMouse(buffer, length); // 4.5f
            return;
        }

        lock (latestLock)
        {
            switch (from)
            {
                case 31:
                    Buffer.BlockCopy(buffer, 0, bodyLatest, 0, length);
                    bodyLatestLength = length;
                    break;
                case 22:
                    Buffer.BlockCopy(buffer, 0, faceLatest, 0, length);
                    faceLatestLength = length;
                    break;
                default:
                    hasUnknown = true;
                    unknownFrom = from;
                    unknownKind = buffer[2];
                    unknownVersion = buffer[3];
                    unknownLength = length;
                    break;
            }
        }
    }

    private void Update()
    {
        if (GameInputReceiveManager.Instance)
            GameInputReceiveManager.Instance.BeginFrame(); // 4.5c: 새 입력을 처리하기 전에 지난 프레임 표시를 지움
        ProcessTexts();

        if (overflowed)
        {
            overflowed = false;
            Debug.LogWarning($"[Synapse] {MaxMessageBytes / 1024}KB를 넘는 메시지를 버렸습니다.");
        }

        int bodyLength;
        int faceLength;
        bool unknown;
        int from;
        byte kind;
        byte version;
        int length;
        lock (latestLock)
        {
            bodyLength = bodyLatestLength;
            if (bodyLength > 0)
            {
                (bodyLatest, bodyWork) = (bodyWork, bodyLatest);
                bodyLatestLength = 0;
            }
            faceLength = faceLatestLength;
            if (faceLength > 0)
            {
                (faceLatest, faceWork) = (faceWork, faceLatest);
                faceLatestLength = 0;
            }
            unknown = hasUnknown;
            hasUnknown = false;
            from = unknownFrom;
            kind = unknownKind;
            version = unknownVersion;
            length = unknownLength;
        }

        if (State != EState.Connected) // 3.2c
            return;

        if (GameInputReceiveManager.Instance)
            GameInputReceiveManager.Instance.UpdateMouse();
        if (bodyLength > 0)
            HandleBinary(31, bodyWork, bodyLength);
        if (faceLength > 0)
            HandleBinary(22, faceWork, faceLength);
        if (unknown && loggedUnknownBinary.Add(from)) // 4.1c: 송신원마다 처음 한 번
            Debug.LogWarning($"[Synapse] 버린 메시지: from {from} 종류 {kind} 버전 {version} 길이 {length}");
    }

    private void ProcessTexts()
    {
        while (texts.TryDequeue(out string text))
            HandleText(text);
    }

    private void HandleText(string text)
    {
        JObject msg;
        try
        {
            msg = JObject.Parse(text);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Synapse] JSON을 읽지 못했습니다: {e.Message}");
            return;
        }

        string type = AsString(msg["type"]);
        JObject data = msg["data"] as JObject;
        switch (type)
        {
            case "client.registered":
                connCts?.CancelAfter(Timeout.InfiniteTimeSpan);
                SetState(EState.Connected);
                break;
            case "error":
                HandleServerError(data);
                break;
            case "config.get":
            case "config.set":
                if (State == EState.Connected && TryGetLong(msg["from"], out long fromC) && fromC == ControllerSignature)
                    HandleConfig(type, data);
                break;
            default:
                if (type != null && messageHandlers.TryGetValue(type, out var registered))
                    DispatchMessage(type, msg["from"], data, registered);
                else if (loggedUnknownType.Add(type ?? ""))
                    Debug.Log($"[Synapse] 처리하지 않는 메시지(처음 한 번만 표시): {type} (from {msg["from"]})");
                break;
        }
    }

    // 명세 01 §3.6r. handler는 data를 해석해 적용하고 형식이 맞으면 true(false면 4.5m·3.6s대로 처음 한 번 경고).
    // 메인 스레드에서 불린다. 같은 type·from을 다시 등록하면 처리기만 바꾼다
    public static void RegisterMessageHandler(string type, int from, Func<JObject, bool> handler)
    {
        if (!messageHandlers.TryGetValue(type, out var byFrom))
            messageHandlers[type] = byFrom = new Dictionary<long, Func<JObject, bool>>();
        byFrom[from] = handler;
    }

    // 41에게 보내는 답. 연결됨 상태가 아니면 보내지 않는다(명세 01 3.6u)
    public static void SendToController(string type, JObject data)
    {
        if (Instance && Instance.State == EState.Connected)
            Instance.Send(type, data);
    }

    // 연결됨 상태와 송신원 확인은 공통으로 한다(4.5, 3.6a)
    private void DispatchMessage(string type, JToken from, JObject data, Dictionary<long, Func<JObject, bool>> registered)
    {
        if (State != EState.Connected)
            return;

        if (!TryGetLong(from, out long f) || !registered.TryGetValue(f, out var handler))
        {
            if (loggedWrongFrom.Add(type))
                Debug.LogWarning($"[Synapse] 버린 메시지: {type} from {from}");
            return;
        }

        if (!handler(data) && loggedBadFormat.Add((int)f)) // 4.5m, 4.1c
            Debug.LogWarning($"[Synapse] 버린 메시지: from {f} 형식 오류");
    }

    public static bool TryGetInt(JObject data, string key, out int value)
    {
        value = 0;
        if (!TryGetLong(data?[key], out long v) || v < int.MinValue || v > int.MaxValue)
            return false;
        value = (int)v;
        return true;
    }

    // 정수 토큰을 예외 없이 읽는다. long 범위를 넘으면(BigInteger·ulong) false
    public static bool TryGetLong(JToken t, out long value)
    {
        value = 0;
        if (t is JValue jv && t.Type == JTokenType.Integer && (jv.Value is long || jv.Value is int))
        {
            value = Convert.ToInt64(jv.Value);
            return true;
        }
        return false;
    }

    private void HandleServerError(JObject data)
    {
        int code = TryGetInt(data, "code", out int errCode) ? errCode : 0;
        string message = AsString(data?["message"]);

        if (code == 404)
        {
            // 3.6g: 등록 뒤 404는 41이 없다는 뜻이라 로그를 남기지 않는다(남기면 그 로그가 다시 404를 부름)
            if (State == EState.Connected)
                return;
            // 3.2f: 등록 전 404는 다시 시도해도 같다
            stopReason = $"에러 404 {message}";
            connCts?.Cancel();
            return;
        }

        string shortMessage = message != null && message.Length > MaxControllerMessageChars
            ? message.Substring(0, MaxControllerMessageChars) : message;
        Report("warn", $"[Synapse] 에러 {code} {message}", $"[Synapse] 에러 {code} {shortMessage}");
    }
    // 명세 01 §3.6r. set은 값 검사·적용, get은 config.get 답에 넣을 현재 값(null이면 뺌. 없으면 쓰기 전용).
    // 처리기는 메인 스레드에서 불린다. 같은 키를 다시 등록하면 처리기만 바꾼다(도메인 다시 읽기를 끈 플레이 모드)
    // order가 작을수록 config.set 한 메시지 안에서 먼저 처리한다: 0 character, 1 motion, 2 game·outfit, 3 나머지(08 c5·c17, 01 3.6t·3.6x)
    // 명세 01 3.6ad·09 s9·10 w12a·11 k24: 목록 키(3) 뒤에 states(4), weapon(5), sub_weapon(6), colors·toon_colors·eye(7), space(8), space_faces(9), space_objects_set(10), space_object_add(11), space_objects(12), space_pose(13), camera_frame(14), camera_adjust(15, 17 k18), space_face_fit(16), space_interact(17)
    public const int TransitionConfigOrder = -1; // 15 x23a: 같은 메시지의 다른 전환보다 먼저
    public const int OtherConfigOrder = 3;
    public const int StatesConfigOrder = 4;
    public const int WeaponConfigOrder = 5;
    public const int SubWeaponConfigOrder = 6;
    public const int ColorConfigOrder = 7;
    public const int SpaceConfigOrder = 8;
    public const int SpaceFacesConfigOrder = 9;
    public const int SpaceObjectsSetConfigOrder = 10;
    public const int SpaceObjectAddConfigOrder = 11;
    public const int SpaceObjectsConfigOrder = 12;
    public const int SpacePoseConfigOrder = 13;
    public const int CameraFrameConfigOrder = 14;
    public const int CameraAdjustConfigOrder = 15;
    public const int SpaceFaceFitConfigOrder = 16;
    public const int SpaceInteractConfigOrder = 17;
    public const int FrontObjectsSetConfigOrder = 18; // 14 v5: 전면부는 공간과 관계없어 뒤에 둔다
    public const int FrontObjectAddConfigOrder = 19;
    public const int FrontObjectsConfigOrder = 20;
    public const int CharacterPhotoConfigOrder = 21;

    // 처리 중인 config.set의 data. 처리기가 같은 메시지의 다른 키를 볼 때 쓴다(character·motion, weapon·sub_weapon). 처리 밖에서는 null
    public static JObject CurrentConfigSet { get; private set; }
    public static void RegisterConfigKey(string key, Func<JToken, EConfigResult> set, Func<JToken> get = null, int order = OtherConfigOrder)
    {
        if (!configHandlers.ContainsKey(key))
            configKeys.Add(key);
        configHandlers[key] = (set, get);
        configOrder[key] = order;
        firstConfigOrder = Mathf.Min(firstConfigOrder, order);
        lastConfigOrder = Mathf.Max(lastConfigOrder, order);
    }

    // 다른 기능의 등록보다 먼저 해서 config.get 답의 앞에 둔다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterOwnConfigKeys()
    {
        RegisterConfigKey("reconnect_sec", value =>
        {
            if (!TryGetSeconds(value, out float seconds))
                return EConfigResult.Invalid;
            FileIOManager.SetReconnectSeconds(seconds);
            return EConfigResult.Applied;
        }, () => FileIOManager.GetReconnectSeconds);
        RegisterConfigKey("register_timeout_sec", value =>
        {
            if (!TryGetSeconds(value, out float seconds))
                return EConfigResult.Invalid;
            FileIOManager.SetRegisterTimeoutSeconds(seconds);
            return EConfigResult.Applied;
        }, () => FileIOManager.GetRegisterTimeoutSeconds);
        // 3.6ab: 읽기 전용
        RegisterConfigKey("version", _ => EConfigResult.Handled,
            () => Application.isEditor ? $"{Application.version} (editor)" : Application.version);
    }

    // 3.6: 41의 config.get·config.set. 모르는 키(등록되지 않은 키)는 무시한다(3.6c)
    private void HandleConfig(string type, JObject data)
    {
        if (type == "config.set")
        {
            bool applied = false;
            if (data == null)
                Report("warn", "[설정] config.set의 data가 객체가 아니라 처리하지 않음");
            CurrentConfigSet = data;
            for (int pass = firstConfigOrder; data != null && pass <= lastConfigOrder; pass++)
            {
                foreach (JProperty p in data.Properties())
                {
                    if (!configOrder.TryGetValue(p.Name, out int order) || order != pass
                        || !configHandlers.TryGetValue(p.Name, out var handler))
                        continue;
                    switch (ApplyConfig(p, handler.set))
                    {
                        case EConfigResult.Applied:
                            applied = true;
                            break;
                        case EConfigResult.Invalid:
                            Report("warn", $"[설정] {p.Name} 값이 잘못됨: {ShortValue(p.Value)}", $"[설정] {p.Name} 값이 잘못됨");
                            break;
                    }
                }
            }
            CurrentConfigSet = null;
            if (applied)
                FileIOManager.SaveConfig();
        }

        SendConfig();
    }

    // 한 키의 처리기가 예외를 내도 나머지 키·저장·답장은 계속한다. 컨트롤러에는 예외 종류만 보낸다(3.6m)
    private static EConfigResult ApplyConfig(JProperty p, Func<JToken, EConfigResult> set)
    {
        try
        {
            return set(p.Value);
        }
        catch (Exception e)
        {
            Report("error", $"[설정] {p.Name} 처리 중 오류: {e.GetType().Name} {e.Message}", $"[설정] {p.Name} 처리 중 오류: {e.GetType().Name}");
            return EConfigResult.Handled;
        }
    }

    // 0 초과 60 이하
    private static bool TryGetSeconds(JToken value, out float seconds)
    {
        seconds = 0f;
        if (value.Type != JTokenType.Integer && value.Type != JTokenType.Float)
            return false;
        seconds = (float)value;
        return seconds > 0f && seconds <= MaxConfigSeconds;
    }

    // 비동기로 끝난 처리가 값을 바꿨을 때 config.get 답을 다시 보낸다(명세 09 f13a)
    public static void SendConfigToController()
    {
        if (Instance && Instance.State == EState.Connected)
            Instance.SendConfig();
    }

    private void SendConfig()
    {
        var data = new JObject();
        foreach (string key in configKeys)
        {
            JToken value = configHandlers[key].get?.Invoke();
            if (value != null)
                data[key] = value;
        }
        Send("config.get", data);
    }

    private void Send(string type, JObject data)
    {
        var msg = new JObject
        {
            ["to"] = ControllerSignature,
            ["from"] = MySignature,
            ["type"] = type,
            ["data"] = data,
        };
        byte[] bytes = Encoding.UTF8.GetBytes(msg.ToString(Newtonsoft.Json.Formatting.None));
        if (bytes.Length > MaxMessageBytes) // 3.6f-1: 넘으면 서버가 연결을 끊는다
        {
            Report("warn", $"[Synapse] {type} 메시지가 {MaxMessageBytes / 1024}KB를 넘어 보내지 않음");
            return;
        }
        outbox.Enqueue(bytes);
        _ = PumpAsync();
    }

    // 3.6f: 한 번에 하나만 보낸다. 보내다 실패해도 로그를 남기지 않는다(되먹임 방지)
    private async Awaitable PumpAsync()
    {
        if (sending || lifeCts == null)
            return;

        sending = true;
        CancellationToken token = lifeCts.Token;
        ClientWebSocket ws = client;
        try
        {
            while (outbox.Count > 0 && ws != null && ws.State == WebSocketState.Open)
            {
                byte[] bytes = outbox.Dequeue();
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
            }
        }
        catch (Exception) { }
        finally
        {
            sending = false;
        }
    }

    public static string AsString(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;

    private void HandleBinary(int from, byte[] data, int length)
    {
        try
        {
            if (from == 31)
            {
                if (BodyReceiveManager.Instance)
                    BodyReceiveManager.Instance.Receive(data, length);
            }
            else if (FaceReceiveManager.Instance)
            {
                FaceReceiveManager.Instance.Receive(data, length);
            }
        }
        catch (Exception e)
        {
            if (loggedReceiveError.Add(from))
                Debug.LogWarning($"[Synapse] from {from} 해석 중 예외(처음 한 번만 표시): {e.Message}"); // 3.4h
        }
    }

    private void SetState(EState next, string reason = null)
    {
        if (State == next)
            return;
        string head = $"[Synapse] {Label(State)} → {Label(next)}";
        string text = reason != null ? $"{head} ({reason})" : head;
        State = next;
        Report("info", text); // State를 먼저 바꿔 "→ 연결성공" 줄만 컨트롤러로 간다(예외 문장이 든 끊김 이유는 안 감, 3.6m)
    }

    private static string Label(EState s) => s switch
    {
        EState.Waiting => "대기중",
        EState.Connecting => "연결중",
        EState.Registering => "등록중",
        EState.Connected => "연결성공",
        _ => "연결실패",
    };
}
