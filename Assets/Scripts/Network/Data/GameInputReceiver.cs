using System;
using System.Buffers.Binary;
using System.Diagnostics;
using UnityEngine;

// 게임컴 키보드·마우스 입력(121 OBS) 수신·보관. 명세 01 §4.5, Synapse §5e.
// 값은 SocketManager.Update에서 갱신되므로 읽는 쪽은 LateUpdate에서 읽는다(4.5k).
// 키 코드·속도는 viewInputLog를 켰을 때만 Unity 로그에 쓴다(4.5l, 기본 꺼짐).
public class GameInputReceiver : SingletonMonoBehaviour<GameInputReceiver>
{
    public const byte From = 121;
    private const byte Kind = 121;
    private const byte Version = 1;
    private const int PacketLength = 12;
    private const int KeyCount = 256;
    private const int ButtonCount = 6; // 1∼5 사용
    private const int WheelVertical = 3;
    private const int WheelHorizontal = 4;

    [Header("마우스 속도 (명세 01 §4.5g, §4.5h)")]
    [SerializeField] private float stopSeconds = 0.1f;
    [SerializeField] private float minIntervalSeconds = 0.02f;

    [Header("확인용 로그 (명세 01 §4.5l). 키 입력이 남으므로 확인할 때만 켠다")]
    [SerializeField] private bool viewInputLog = false;
    [SerializeField] private float mouseLogSeconds = 0.5f;
    private double nextMouseLogTime;
    private bool mouseLogMoving;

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
        Array.Clear(keyDown, 0, KeyCount);
        Array.Clear(keyUp, 0, KeyCount);
        Array.Clear(buttonDown, 0, ButtonCount);
        Array.Clear(buttonUp, 0, ButtonCount);
        WheelVerticalSign = 0;
        WheelHorizontalSign = 0;
    }

    public void OnKey(int rawcode, bool down)
    {
        if (!InKeyRange(rawcode))
            return; // 4.5a
        if (Apply(keyState, keyDown, keyUp, rawcode, down) && viewInputLog)
            UnityEngine.Debug.Log($"[게임 입력] 키 {rawcode} {(down ? "down" : "up")}");
    }

    public void OnButton(int button, bool down)
    {
        if (!InButtonRange(button))
            return; // 4.5b
        if (Apply(buttonState, buttonDown, buttonUp, button, down) && viewInputLog)
            UnityEngine.Debug.Log($"[게임 입력] 버튼 {button} {(down ? "down" : "up")}");
    }

    // 4.5d: 상태가 이미 같으면 무시한다
    private static bool Apply(bool[] state, bool[] downFlags, bool[] upFlags, int index, bool down)
    {
        if (state[index] == down)
            return false;
        state[index] = down;
        if (down)
            downFlags[index] = true;
        else
            upFlags[index] = true;
        return true;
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
        else
            return;
        if (viewInputLog)
            UnityEngine.Debug.Log($"[게임 입력] 휠 {(direction == WheelVertical ? "세로" : "가로")} {(sign < 0 ? "-" : "+")}");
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

        if (viewInputLog)
            LogMouse();
    }

    // 움직이는 동안 mouseLogSeconds마다, 멈추면 한 번
    private void LogMouse()
    {
        bool moving = MouseVelocity != Vector2.zero;
        double now = NowSeconds();
        if (moving && now >= nextMouseLogTime)
        {
            UnityEngine.Debug.Log($"[게임 입력] 마우스 속도 ({MouseVelocity.x:F0}, {MouseVelocity.y:F0}) px/초");
            nextMouseLogTime = now + mouseLogSeconds;
        }
        else if (!moving && mouseLogMoving)
        {
            UnityEngine.Debug.Log("[게임 입력] 마우스 정지");
            nextMouseLogTime = 0;
        }
        mouseLogMoving = moving;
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
