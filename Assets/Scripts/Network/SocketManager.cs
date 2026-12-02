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

    // Handled: 적용했지만 config.json에 저장할 값이 없음(3.6l) 또는 이미 알림을 보냄(3.6k)
    private enum EConfigResult { Unknown, Invalid, Applied, Handled }

    private const int MySignature = 11;
    private const int ControllerSignature = 41;
    private const int MaxMessageBytes = 65536;
    private const int ConnectTimeoutMs = 5000;
    private const int CloseTimeoutMs = 1000;
    private const float MaxConfigSeconds = 60f;
    private const int MaxControllerMessageChars = 200; // 3.6m

    public EState State { get; private set; } = EState.Waiting;

    // 보정 대상 캐릭터. 캐릭터가 켜질 때 등록하고 꺼질 때 해제한다(3.6k)
    public static ICalibration Calibration { get; set; }
    public static GameInputMotion GameMotion { get; set; } // game 캐릭터가 있을 때만. 명세 01 §3.6p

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
    private readonly HashSet<int> loggedUnknownFrom = new HashSet<int>();
    private readonly HashSet<int> loggedReceiveError = new HashSet<int>();
    private readonly Queue<byte[]> outbox = new Queue<byte[]>();
    private bool sending;

    // 3.6d: Unity 로그와 같은 문장을 컨트롤러에도 보낸다. level은 error·warn·info
    // controllerMessage가 있으면 컨트롤러 log에는 그 문장을 보낸다(3.6m: 예외 문장·긴 서버 메시지 제외)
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
        if (!FileIO.HasServer)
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
        if (!Uri.TryCreate($"ws://{FileIO.GetServer}:{FileIO.GetPort}/", UriKind.Absolute, out Uri uri))
        {
            SetState(EState.Failed, "주소 형식 오류");
            Report("error", "[Synapse] 재접속을 멈춥니다: ServerHost·ServerPort로 주소를 만들 수 없습니다. " +
                $"{FileIO.ConfigPathLabel}를 고치고 다시 실행하세요.");
            return;
        }

        byte[] register = Encoding.UTF8.GetBytes(
            new SynapseProtocol { to = 0, from = MySignature, type = "client.register", data = "" }.ToJson());

        while (!token.IsCancellationRequested)
        {
            client = new ClientWebSocket();
            connCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            string reason = null;
            string controllerReason = null; // 3.6m: 예외일 때만 고정 문구 + 종류 이름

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
                connCts.CancelAfter(TimeSpan.FromSeconds(FileIO.GetRegisterTimeoutSeconds)); // 3.2d. 등록되면 해제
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
                controllerReason = $"연결 예외 {e.GetType().Name}";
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
                if (BodyReceiver.Instance)
                    BodyReceiver.Instance.OnDisconnected();
                if (FaceReceiver.Instance)
                    FaceReceiver.Instance.OnDisconnected();
                if (GameInputReceiver.Instance)
                    GameInputReceiver.Instance.OnDisconnected(); // 4.5j
            }

            SetState(EState.Failed, reason, controllerReason);

            if (stopReason != null)
            {
                Report("error", $"[Synapse] 재접속을 멈춥니다: {stopReason}");
                return;
            }

            try
            {
                await Awaitable.WaitForSecondsAsync(FileIO.GetReconnectSeconds, token);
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
            BodyReceiver body = BodyReceiver.Instance;
            if (body is not null) // Unity의 == 연산자를 피한다(수신 스레드)
                body.RecordArrival(buffer, length); // 4.3j: 버린 프레임도 받은 시점에 센다
        }

        if (from == GameInputReceiver.From && GameInputReceiver.IsMousePacket(buffer, length))
        {
            GameInputReceiver input = GameInputReceiver.Instance;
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
        if (GameInputReceiver.Instance)
            GameInputReceiver.Instance.BeginFrame(); // 4.5c: 새 입력을 처리하기 전에 지난 프레임 표시를 지움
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

        if (GameInputReceiver.Instance)
            GameInputReceiver.Instance.UpdateMouse();
        if (bodyLength > 0)
            HandleBinary(31, bodyWork, bodyLength);
        if (faceLength > 0)
            HandleBinary(22, faceWork, faceLength);
        if (unknown && loggedUnknownFrom.Add(from)) // 4.1c: 송신원마다 처음 한 번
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
            case "obs.input.key":
            case "obs.input.mouse":
            case "obs.input.wheel":
                if (State == EState.Connected && TryGetLong(msg["from"], out long fromG) && fromG == GameInputReceiver.From)
                    HandleInput(type, data);
                else if (State == EState.Connected && loggedUnknownFrom.Add(GameInputReceiver.From))
                    Debug.LogWarning($"[Synapse] 버린 메시지: {type} from {msg["from"]}");
                break;
            default:
                Debug.Log($"[Synapse] 처리하지 않는 메시지: {type} (from {msg["from"]})");
                break;
        }
    }

    // 4.5: 키·버튼·휠. 값은 로그에 내보내지 않는다(4.5l)
    private void HandleInput(string type, JObject data)
    {
        GameInputReceiver input = GameInputReceiver.Instance;
        if (!input)
            return;

        bool ok;
        int a = 0;
        int b = 0;
        string state = AsString(data?["state"]);
        bool down = state == "down";
        bool validState = down || state == "up";
        switch (type)
        {
            case "obs.input.key":
                ok = validState && TryGetInt(data, "rawcode", out a);
                if (ok)
                    input.OnKey(a, down);
                break;
            case "obs.input.mouse":
                ok = validState && TryGetInt(data, "button", out a);
                if (ok)
                    input.OnButton(a, down);
                break;
            default:
                ok = TryGetInt(data, "rotation", out a) && TryGetInt(data, "direction", out b);
                if (ok)
                    input.OnWheel(b, a);
                break;
        }

        if (!ok && loggedUnknownFrom.Add(GameInputReceiver.From)) // 4.5m, 4.1c
            Debug.LogWarning($"[Synapse] 버린 메시지: from {GameInputReceiver.From} 형식 오류");
    }

    private static bool TryGetInt(JObject data, string key, out int value)
    {
        value = 0;
        if (!TryGetLong(data?[key], out long v) || v < int.MinValue || v > int.MaxValue)
            return false;
        value = (int)v;
        return true;
    }

    // 정수 토큰을 예외 없이 읽는다. long 범위를 넘으면(BigInteger·ulong) false
    private static bool TryGetLong(JToken t, out long value)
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

    // 3.6: 41의 config.get·config.set. 키는 ApplyConfigKey 한 곳에서 처리한다
    private void HandleConfig(string type, JObject data)
    {
        if (type == "config.set")
        {
            if (data == null)
                return;

            bool applied = false;
            foreach (JProperty p in data.Properties())
            {
                switch (ApplyConfigKey(p.Name, p.Value))
                {
                    case EConfigResult.Applied:
                        applied = true;
                        break;
                    case EConfigResult.Invalid:
                        Report("warn", $"[설정] {p.Name} 값이 잘못됨");
                        break;
                }
            }
            if (applied)
                FileIO.SaveConfig();
        }

        SendConfig();
    }

    // 키를 더할 때는 이 switch와 SendConfig에 더한다(명세 01 §3.6 키 표)
    private static EConfigResult ApplyConfigKey(string key, JToken value)
    {
        switch (key)
        {
            case "reconnect_sec":
                if (!TryGetSeconds(value, out float reconnect))
                    return EConfigResult.Invalid;
                FileIO.SetReconnectSeconds(reconnect);
                return EConfigResult.Applied;
            case "register_timeout_sec":
                if (!TryGetSeconds(value, out float timeout))
                    return EConfigResult.Invalid;
                FileIO.SetRegisterTimeoutSeconds(timeout);
                return EConfigResult.Applied;
            case "root_locked":
                if (value.Type != JTokenType.Boolean)
                    return EConfigResult.Invalid;
                if (!HasCalibration(key))
                    return EConfigResult.Handled;
                Calibration.RootLocked = (bool)value;
                return EConfigResult.Handled;
            case "away":
                if (value.Type != JTokenType.Boolean)
                    return EConfigResult.Invalid;
                if (!HasCalibration(key))
                    return EConfigResult.Handled;
                Calibration.Away = (bool)value;
                return EConfigResult.Handled;
            case "body_stats":
                if (value.Type != JTokenType.Boolean)
                    return EConfigResult.Invalid;
                if (BodyReceiver.Instance)
                    BodyReceiver.Instance.StatsEnabled = (bool)value;
                return EConfigResult.Handled; // 저장하지 않음(3.6l과 같이 config.json을 쓰지 않음)
            case "action_keys":
                if (!TryParseActions(value, out GameInputMotion.ActionEntry[] actions))
                    return EConfigResult.Invalid;
                if (!HasGameMotion(key))
                    return EConfigResult.Handled;
                GameMotion.SetActions(actions);
                return EConfigResult.Handled; // 저장하지 않음(3.6l)
            case "set_keys":
                if (!TryParseSetKeys(value, out GameInputMotion.SetKeyEntry[] setKeys))
                    return EConfigResult.Invalid;
                if (!HasGameMotion(key))
                    return EConfigResult.Handled;
                GameMotion.SetSetKeys(setKeys);
                return EConfigResult.Handled; // 저장하지 않음(3.6l)
            case "recenter":
                string target = AsString(value);
                if (target != "body" && target != "head" && target != "root")
                    return EConfigResult.Invalid;
                if (!HasCalibration(key))
                    return EConfigResult.Handled;
                if (target == "body")
                    Calibration.RecenterBody();
                else if (target == "head")
                    Calibration.RecenterHead();
                else
                    Calibration.Recenter();
                return EConfigResult.Handled;
            default:
                return EConfigResult.Unknown;
        }
    }

    // 캐릭터가 아예 없으면 규약 문장, 대화 캐릭터라 GameInputMotion이 없으면 게임 캐릭터 문장
    private static bool HasGameMotion(string key)
    {
        if (!HasCalibration(key))
            return false;
        if (GameMotion)
            return true;
        Report("warn", $"[설정] 게임 캐릭터가 없어 {key}를 처리하지 못함");
        return false;
    }

    private static bool HasCalibration(string key)
    {
        if (Calibration != null)
            return true;
        Report("warn", $"[설정] 캐릭터가 없어 {key}를 처리하지 못함");
        return false;
    }

    // 3.6p: 항목 하나라도 틀리면 목록 전체를 적용하지 않는다
    private static bool TryParseActions(JToken value, out GameInputMotion.ActionEntry[] actions)
    {
        actions = null;
        if (value is not JArray array)
            return false;

        var list = new GameInputMotion.ActionEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!TryParseInput(item, out GameInputMotion.EActionInput inputKind, out int c))
                return false;
            string type = AsString(item["type"]);
            string layer = AsString(item["layer"]);
            string state = AsString(item["state"]);
            if (layer == null || state == null)
                return false;

            GameInputMotion.ActionEntry e = default;
            e.input = inputKind;
            if (type == "once") e.type = GameInputMotion.EActionType.once;
            else if (type == "hold") e.type = GameInputMotion.EActionType.hold;
            else return false;
            e.code = c;
            e.layer = layer;
            e.state = state;
            list[i] = e;
        }
        actions = list;
        return true;
    }

    // 3.6p: set_keys. 항목 하나라도 틀리면 목록 전체를 적용하지 않는다
    private static bool TryParseSetKeys(JToken value, out GameInputMotion.SetKeyEntry[] setKeys)
    {
        setKeys = null;
        if (value is not JArray array)
            return false;

        var list = new GameInputMotion.SetKeyEntry[array.Count];
        for (int i = 0; i < list.Length; i++)
        {
            if (array[i] is not JObject item)
                return false;
            if (!TryParseInput(item, out GameInputMotion.EActionInput inputKind, out int c))
                return false;
            if (!TryGetLong(item["set"], out long set) || set < 0 || set > int.MaxValue)
                return false;
            list[i] = new GameInputMotion.SetKeyEntry { input = inputKind, code = c, set = (int)set };
        }
        setKeys = list;
        return true;
    }

    // 3.6p: input·code 검사(key 0∼255, mouse 1∼5)
    private static bool TryParseInput(JObject item, out GameInputMotion.EActionInput input, out int code)
    {
        input = default;
        code = 0;
        if (!TryGetLong(item["code"], out long raw) || raw < 0 || raw > 255)
            return false;
        code = (int)raw;
        string kind = AsString(item["input"]);
        if (kind == "key")
            input = GameInputMotion.EActionInput.key;
        else if (kind == "mouse" && code >= 1 && code <= 5)
            input = GameInputMotion.EActionInput.mouse;
        else
            return false;
        return true;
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

    private void SendConfig()
    {
        var data = new JObject
        {
            ["reconnect_sec"] = FileIO.GetReconnectSeconds,
            ["register_timeout_sec"] = FileIO.GetRegisterTimeoutSeconds,
        };
        data["body_stats"] = BodyReceiver.Instance && BodyReceiver.Instance.StatsEnabled;
        if (Calibration != null) // 3.6k
        {
            data["root_locked"] = Calibration.RootLocked;
            data["away"] = Calibration.Away;
        }
        if (GameMotion)
        {
            var actions = new JArray();
            foreach (GameInputMotion.ActionEntry e in GameMotion.Actions)
            {
                actions.Add(new JObject
                {
                    ["input"] = e.input.ToString(),
                    ["code"] = e.code,
                    ["layer"] = e.layer,
                    ["state"] = e.state,
                    ["type"] = e.type.ToString(),
                });
            }
            data["action_keys"] = actions;

            var setKeyArray = new JArray();
            foreach (GameInputMotion.SetKeyEntry e in GameMotion.SetKeyEntries)
            {
                setKeyArray.Add(new JObject
                {
                    ["input"] = e.input.ToString(),
                    ["code"] = e.code,
                    ["set"] = e.set,
                });
            }
            data["set_keys"] = setKeyArray;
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
        outbox.Enqueue(Encoding.UTF8.GetBytes(msg.ToString(Newtonsoft.Json.Formatting.None)));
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

    private static string AsString(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;

    private void HandleBinary(int from, byte[] data, int length)
    {
        try
        {
            if (from == 31)
            {
                if (BodyReceiver.Instance)
                    BodyReceiver.Instance.Receive(data, length);
            }
            else if (FaceReceiver.Instance)
            {
                FaceReceiver.Instance.Receive(data, length);
            }
        }
        catch (Exception e)
        {
            if (loggedReceiveError.Add(from))
                Debug.LogWarning($"[Synapse] from {from} 해석 중 예외(처음 한 번만 표시): {e.Message}"); // 3.4h
        }
    }

    private void SetState(EState next, string reason = null, string controllerReason = null)
    {
        if (State == next)
            return;
        string head = $"[Synapse] {Label(State)} → {Label(next)}";
        string text = reason != null ? $"{head} ({reason})" : head;
        string controllerText = controllerReason != null ? $"{head} ({controllerReason})" : null;
        State = next;
        Report("info", text, controllerText); // State를 먼저 바꿔 "→ 연결성공" 줄은 컨트롤러로 간다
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
