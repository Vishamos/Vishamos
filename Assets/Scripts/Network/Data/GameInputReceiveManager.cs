using System;
using System.Buffers.Binary;
using System.Diagnostics;
using UnityEngine;

// 게임컴 키보드·마우스 입력(121 OBS)과 컨트롤러 감지 키(41, 4.5p) 수신·보관. 명세 07 §4.5, Synapse §5e.
// 값은 SocketManager.Update에서 갱신되므로 읽는 쪽은 LateUpdate에서 읽는다(4.5k).
// 키 코드·좌표·속도는 로그·화면에 내보내지 않는다(4.5l).
public class GameInputReceiveManager : SingletonMonoBehaviour<GameInputReceiveManager>
{
    public const byte From = 121;
    private const int ControllerFrom = 41;
    private const int DetectKeyFirst = 124; // F13
    private const int DetectKeyLast = 135; // F24
    private const byte Kind = 121;
    private const byte Version = 1;
    private const int PacketLength = 12;
    private const int KeyCount = 256;
    private const int VkShift = 16; // 16 Shift, 17 Ctrl, 18 Alt
    private const int LeftModifierFirst = 160; // 160·161 Shift, 162·163 Ctrl, 164·165 Alt
    private const int RightModifierLast = 165;
    private const int ButtonCount = 6; // 1∼5 사용
    private const int WheelVertical = 3;
    private const int WheelHorizontal = 4;

    [Header("마우스 속도 (명세 07 §4.5g, §4.5h)")]
    [SerializeField] private float stopSeconds = 0.1f;
    [SerializeField, Min(0.001f)] private float minIntervalSeconds = 0.02f;

    // 마우스 속도: 게임컴 화면 px/초, x 오른쪽 +, y 아래 +
    public Vector2 MouseVelocity { get; private set; }
    // 이번 프레임에 받은 휠 방향 합. 음수 = 아래로 굴림
    public int WheelVerticalSign { get; private set; }
    public int WheelHorizontalSign { get; private set; }

    private readonly bool[] keyState = new bool[KeyCount];
    private readonly bool[] keyDown = new bool[KeyCount];
    private readonly bool[] keyUp = new bool[KeyCount];
    private readonly bool[] buttonState = new bool[ButtonCount];
    private readonly bool[] buttonDown = new bool[ButtonCount];
    private readonly bool[] buttonUp = new bool[ButtonCount];
    private int restartFrame = -1;

    // 수신 스레드가 쓰고 메인 스레드가 읽는다. 가장 최근 좌표 하나(4.5f)
    private readonly object mouseLock = new object();
    private int latestX;
    private int latestY;
    private double latestTime;
    private bool hasLatest;

    private bool hasPrev;
    private int prevX;
    private int prevY;
    private double prevTime;

    public bool GetKey(int rawcode) => InKeyRange(rawcode) && keyState[rawcode];
    public bool GetKeyDown(int rawcode) => InKeyRange(rawcode) && keyDown[rawcode];
    public bool GetKeyUp(int rawcode) => InKeyRange(rawcode) && keyUp[rawcode];
    public bool GetButton(int button) => InButtonRange(button) && buttonState[button];
    public bool GetButtonDown(int button) => InButtonRange(button) && buttonDown[button];
    public bool GetButtonUp(int button) => InButtonRange(button) && buttonUp[button];

    // 명세 06 a51-1: 상태를 바꾼 눌림을 이 프레임의 다른 기능이 쓰지 않게 한다. 좌우 수정자와 16∼18은 같은 눌림이다(4.5o)
    public void ConsumeKeyDown(int rawcode)
    {
        keyDown[rawcode] = false;
        if (rawcode >= LeftModifierFirst && rawcode <= RightModifierLast)
        {
            keyDown[VkShift + (rawcode - LeftModifierFirst) / 2] = false;
        }
        else if (rawcode >= VkShift && rawcode <= VkShift + 2)
        {
            int left = LeftModifierFirst + (rawcode - VkShift) * 2;
            keyDown[left] = false;
            keyDown[left + 1] = false;
        }
    }

    public void ConsumeButtonDown(int button) => buttonDown[button] = false;

    // 명세 01 §3.6r: 게임컴 입력 JSON 해석을 여기서 맡는다. 값은 로그에 내보내지 않는다(4.5l)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterMessages()
    {
        SocketManager.RegisterMessageHandler("obs.input.key", From, data =>
        {
            if (!TryGetState(data, out bool down) || !SocketManager.TryGetInt(data, "rawcode", out int rawcode))
                return false;
            if (Instance)
                Instance.OnKey(rawcode, down);
            return true;
        });
        SocketManager.RegisterMessageHandler("obs.input.key", ControllerFrom, data =>
        {
            if (!TryGetState(data, out bool down) || !SocketManager.TryGetInt(data, "rawcode", out int rawcode))
                return false;
            if (Instance && rawcode >= DetectKeyFirst && rawcode <= DetectKeyLast)
                Instance.OnKey(rawcode, down);
            return true;
        });
        SocketManager.RegisterMessageHandler("obs.input.mouse", From, data =>
        {
            if (!TryGetState(data, out bool down) || !SocketManager.TryGetInt(data, "button", out int button))
                return false;
            if (Instance)
                Instance.OnButton(button, down);
            return true;
        });
        SocketManager.RegisterMessageHandler("obs.input.wheel", From, data =>
        {
            if (!SocketManager.TryGetInt(data, "rotation", out int rotation) ||
                !SocketManager.TryGetInt(data, "direction", out int direction))
                return false;
            if (Instance)
                Instance.OnWheel(direction, rotation);
            return true;
        });
    }

    private static bool TryGetState(Newtonsoft.Json.Linq.JObject data, out bool down)
    {
        string state = SocketManager.AsString(data?["state"]);
        down = state == "down";
        return down || state == "up";
    }

    private static bool InKeyRange(int rawcode) => rawcode >= 0 && rawcode < KeyCount;
    private static bool InButtonRange(int button) => button >= 1 && button < ButtonCount;

    // 수신 스레드와 메인 스레드가 같은 기준을 쓴다(Unity API 없음)
    private static double NowSeconds() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    // 4.1b: from·종류·버전·길이가 모두 맞을 때만 해석한다
    public static bool IsMousePacket(byte[] buffer, int length)
    {
        return length == PacketLength && buffer[1] == From && buffer[2] == Kind && buffer[3] == Version;
    }

    // 수신 스레드. 덮어쓴 이전 좌표는 버린다
    public void StoreMouse(byte[] buffer, int length)
    {
        int x = BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(buffer, 4, 4));
        int y = BinaryPrimitives.ReadInt32LittleEndian(new ReadOnlySpan<byte>(buffer, 8, 4));
        lock (mouseLock)
        {
            latestX = x;
            latestY = y;
            latestTime = NowSeconds();
            hasLatest = true;
        }
    }

    // 메인 스레드. 이번 프레임 표시를 지운다(4.5c, 4.5e). 같은 프레임의 새 입력보다 먼저 부른다
    public void BeginFrame()
    {
        if (Time.frameCount != restartFrame + 1)
            ClearPresses();
        WheelVerticalSign = 0;
        WheelHorizontalSign = 0;
    }

    // 4.5p: 새 캐릭터는 다음 프레임부터 입력을 읽는다. 지금까지의 눌림·뗌 표시는 버리고, 이 프레임에 더 오는 것은 다음 프레임까지 남긴다
    public void RestartPresses()
    {
        ClearPresses();
        restartFrame = Time.frameCount;
    }

    private void ClearPresses()
    {
        Array.Clear(keyDown, 0, KeyCount);
        Array.Clear(keyUp, 0, KeyCount);
        Array.Clear(buttonDown, 0, ButtonCount);
        Array.Clear(buttonUp, 0, ButtonCount);
    }

    public void OnKey(int rawcode, bool down)
    {
        if (!InKeyRange(rawcode))
            return; // 4.5a
        Apply(keyState, keyDown, keyUp, rawcode, down);
        if (rawcode >= LeftModifierFirst && rawcode <= RightModifierLast)
        {
            // 4.5o: 좌우 수정자(160∼165)를 16∼18에도 반영한다. 한쪽이라도 눌려 있으면 눌림
            int left = rawcode & ~1;
            int generic = VkShift + (left - LeftModifierFirst) / 2;
            Apply(keyState, keyDown, keyUp, generic, keyState[left] || keyState[left + 1]);
        }
    }

    public void OnButton(int button, bool down)
    {
        if (!InButtonRange(button))
            return; // 4.5b
        Apply(buttonState, buttonDown, buttonUp, button, down);
    }

    // 4.5d: 상태가 이미 같으면 무시한다
    private static void Apply(bool[] state, bool[] downFlags, bool[] upFlags, int index, bool down)
    {
        if (state[index] == down)
            return;
        state[index] = down;
        if (down)
            downFlags[index] = true;
        else
            upFlags[index] = true;
    }

    public void OnWheel(int direction, int rotation)
    {
        if (rotation == 0)
            return;
        int sign = rotation < 0 ? -1 : 1;
        if (direction == WheelVertical)
            WheelVerticalSign += sign;
        else if (direction == WheelHorizontal)
            WheelHorizontalSign += sign;
    }

    // 메인 스레드. 이번 프레임에 받은 좌표를 속도로 바꾸고 정지를 판정한다(4.5f∼4.5h)
    public void UpdateMouse()
    {
        bool has;
        int x;
        int y;
        double time;
        lock (mouseLock)
        {
            has = hasLatest;
            x = latestX;
            y = latestY;
            time = latestTime;
            hasLatest = false;
        }

        if (has)
        {
            if (hasPrev && time - prevTime <= stopSeconds)
            {
                float dt = (float)Math.Max(time - prevTime, minIntervalSeconds);
                MouseVelocity = new Vector2(x - prevX, y - prevY) / dt;
            }
            else
            {
                MouseVelocity = Vector2.zero;
            }
            hasPrev = true;
            prevX = x;
            prevY = y;
            prevTime = time;
        }
        else if (hasPrev && NowSeconds() - prevTime > stopSeconds)
        {
            MouseVelocity = Vector2.zero;
        }
    }

    // 4.5j: 연결성공 밖으로 전환될 때
    public void OnDisconnected()
    {
        for (int i = 0; i < KeyCount; i++)
            OnKey(i, false);
        for (int i = 1; i < ButtonCount; i++)
            OnButton(i, false);
        WheelVerticalSign = 0;
        WheelHorizontalSign = 0;
        MouseVelocity = Vector2.zero;
        hasPrev = false;
        lock (mouseLock)
            hasLatest = false;
    }
}
