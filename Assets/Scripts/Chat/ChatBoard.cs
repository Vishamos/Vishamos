using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

// 채팅창(명세 14 §2). 배치 오브젝트 프리팹 루트에 붙인다. 원점이 맨 아래 줄의 아래 가운데이고 위로 쌓인다
[DefaultExecutionOrder(50)] // 손뼈를 움직이는 LateUpdate(HumanoidCharacter)보다 뒤(14 t2·t4)
public class ChatBoard : MonoBehaviour
{
    private const int MaxCombiningMarks = 2;

    private static readonly string[] TestMessages =
    {
        "안녕하세요",
        "긴 채팅 확인용 문장입니다. 정해 둔 폭을 넘으면 줄을 바꾸고 정해 둔 줄 수를 넘으면 말줄임표로 잘립니다. 조금 더 길게 적어 둡니다.",
        "<size=500>글자 그대로 보임",
        "{:d_1:} 이모티콘 자리",
    };

    [SerializeField] private ChatLine linePrefab;
    [SerializeField] private int maxLines = 8;
    [SerializeField] private float fadeTime = 0.3f;
    [Tooltip("0이면 쓰지 않음")]
    [SerializeField] private float lifetime = 0f;
    [SerializeField] private float width = 1.5f;
    [SerializeField] private int maxWrap = 2;
    [SerializeField] private float spacing = 0.02f;
    [SerializeField] private float moveTime = 0.2f;
    [SerializeField] private Color nameColor = Color.white;
    [SerializeField] private Color bodyColor = Color.white;
    [Tooltip("닉네임·내용 각각의 최대 글자 수")]
    [SerializeField] private int maxLength = 100;
    [Tooltip("끄면 이모티콘을 :코드: 글자로 보이고 그림을 받지 않는다")]
    [SerializeField] private bool useEmoji = true;

    [Header("레이저로 태우기")]
    [Tooltip("빔이 빗나가도 맞은 것으로 보는 거리(화면 높이 = 1)")]
    [SerializeField] private float hitMargin = 0.02f;
    [Tooltip("초당 번지는 글자 수")]
    [SerializeField] private float burnSpeed = 20f;
    [Tooltip("글자 하나가 다 타는 시간(초)")]
    [SerializeField] private float burnTime = 0.5f;
    [Tooltip("원래 색에서 차례로 바뀌는 색")]
    [SerializeField] private Color[] burnColors = { new Color(1f, 0.45f, 0f), Color.black, Color.clear };
    [Tooltip("불티 파티클 프리팹. 비우면 안 씀")]
    [SerializeField] private ParticleSystem burnParticle;
    [Tooltip("글자 하나가 타기 시작할 때 내는 불티 수")]
    [SerializeField] private int sparkCount = 3;

    [Header("집어 던지기")]
    [Tooltip("손이 빗나가도 집는 거리(화면 높이 = 1)")]
    [SerializeField] private float grabMargin = 0.05f;
    [Tooltip("놓기 전 이 시간(초) 동안의 손 움직임으로 던지는 속도를 구한다")]
    [SerializeField] private float throwWindow = 0.3f;
    [SerializeField] private float throwGain = 1.5f;
    [SerializeField] private float gravity = 9.8f;
    [Tooltip("날아가는 줄이 없어지기까지의 시간(초)")]
    [SerializeField] private float flyTime = 3f;
    [Tooltip("가로로 화면 높이만큼 1초에 날아갈 때의 회전 속도(도/초)")]
    [SerializeField] private float spinSpeed = 360f;

    [Header("가리켜 강조하기")]
    [SerializeField] private bool usePoint = true;
    [Tooltip("검지가 빗나가도 가리킨 것으로 보는 거리(화면 높이 = 1)")]
    [SerializeField] private float pointMargin = 0.03f;
    [SerializeField] private float pointScale = 1.3f;
    [Tooltip("강조하지 않은 줄의 불투명도")]
    [SerializeField] private float dimAlpha = 0.4f;
    [SerializeField] private float pointTime = 0.15f;
    [Tooltip("모든 줄에서 벗어난 채 이 시간(초)이 지나면 강조를 끝낸다")]
    [SerializeField] private float pointRelease = 0.3f;
    [Tooltip("다른 줄로 옮기기까지의 시간(초)")]
    [SerializeField] private float pointHold = 0.15f;

    [Header("쓸어 치우기")]
    [SerializeField] private bool useSwipe = true;
    [Tooltip("쓸기로 보는 손의 속도(초당 화면 높이의 배수)")]
    [SerializeField] private float swipeSpeed = 1.5f;
    [Tooltip("손이 빗나가도 쓸리는 거리(화면 높이 = 1)")]
    [SerializeField] private float swipeMargin = 0.03f;
    [SerializeField] private float swipeGain = 1f;

    private class SwipeState
    {
        public readonly ChatLine.Trail trail = new ChatLine.Trail();
        public int frame;
    }

    // 강조는 모든 채팅창을 통틀어 하나(p2)
    private static ChatBoard pointedBoard;
    private static ChatLine pointedLine;
    private static HandGesture pointer;
    private static ChatLine nextLine;
    private static float nextTime;
    private static float awayTime;
    private static int handFrame;
    private static readonly Dictionary<HandGesture, SwipeState> swipes = new Dictionary<HandGesture, SwipeState>();

    private static readonly List<ChatBoard> boards = new List<ChatBoard>(); // 켜져 있는 채팅창
    private static bool warnedSetup;

    private readonly List<ChatLine> lines = new List<ChatLine>(); // 오래된 것부터
    private readonly List<ChatLine> loose = new List<ChatLine>(); // 손에 든 줄과 날아가는 줄
    private readonly Stack<ChatLine> pool = new Stack<ChatLine>();
    private readonly Queue<(string nickname, string content, IReadOnlyDictionary<string, string> emojis)> pending =
        new Queue<(string, string, IReadOnlyDictionary<string, string>)>();
    private readonly StringBuilder builder = new StringBuilder();
    private TMP_FontAsset font;
    private ParticleSystem sparks;
    private Transform lineRoot; // 줄의 부모
    private int emojiVersion;
    private int testIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterHands()
    {
        boards.Clear();
        pointedBoard = null;
        pointedLine = null;
        pointer = null;
        nextLine = null;
        handFrame = -1;
        swipes.Clear();
        HandGesture.ShapeTaker = TakeShape;
        HandGesture.TakenEnded += EndFist;
    }

    // TMP 글자는 -Z 쪽에서 읽힌다. 오브젝트의 앞(+Z)에서 읽히게 돌린다
    private void Awake()
    {
        lineRoot = new GameObject("Lines").transform;
        lineRoot.SetParent(transform, false);
        lineRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);
    }

    private void OnEnable()
    {
        TextMeshPro prefabText = linePrefab ? linePrefab.GetComponent<TextMeshPro>() : null;
        font = prefabText ? prefabText.font : null;
        if (!font)
        {
            if (!warnedSetup)
                Debug.LogWarning("[채팅] ChatBoard의 Line Prefab 칸과 줄 프리팹의 Font Asset을 채워 주세요", this);
            warnedSetup = true;
            return;
        }
        ChatReceiveManager.Received += OnChat;
        WeaponBeam.Fired += OnBeam;
        boards.Add(this);
    }

    // e8: 플레이 중에 useEmoji를 바꾸면 보이는 줄을 다시 쓴다
    private void OnValidate() => emojiVersion = -1;

    // c10: 끄기·삭제·공간 바꾸기
    private void OnDisable()
    {
        ChatReceiveManager.Received -= OnChat;
        WeaponBeam.Fired -= OnBeam;
        if (sparks)
            sparks.Clear(true);
        boards.Remove(this);
        if (pointedBoard == this)
            EndPoint();
        foreach (ChatLine line in lines)
            Release(line);
        foreach (ChatLine line in loose)
            Release(line);
        lines.Clear();
        loose.Clear();
        pending.Clear();
    }

    // 이모티콘은 줄을 만들 때 다시 확인한다. 그사이 그림 칸이 바뀔 수 있다
    private void OnChat(string nickname, string content, IReadOnlyDictionary<string, string> emojis)
    {
        if (Clean(content, emojis).Length == 0)
            return;
        pending.Enqueue((Clean(nickname, null), content, emojis));
        while (pending.Count > Mathf.Max(1, maxLines))
            pending.Dequeue();
    }

    // b2: 화면에서 겹쳤는지로 본다
    private void OnBeam(Vector3 start, Vector3 end)
    {
        Camera view = Camera.main;
        if (!view)
            return;

        Transform eye = view.transform;
        float startDepth = Vector3.Dot(start - eye.position, eye.forward) - view.nearClipPlane;
        float endDepth = Vector3.Dot(end - eye.position, eye.forward) - view.nearClipPlane;
        if (startDepth < 0f && endDepth < 0f)
            return;
        if (startDepth < 0f)
            start = Vector3.Lerp(start, end, startDepth / (startDepth - endDepth));
        else if (endDepth < 0f)
            end = Vector3.Lerp(end, start, endDepth / (endDepth - startDepth));

        Vector2 from = view.WorldToScreenPoint(start);
        Vector2 to = view.WorldToScreenPoint(end);
        float margin = hitMargin * view.pixelHeight;
        Ignite(lines, view, from, to, margin);
        Ignite(loose, view, from, to, margin); // t8
    }

    private void Ignite(List<ChatLine> targets, Camera view, Vector2 from, Vector2 to, float margin)
    {
        foreach (ChatLine line in targets)
        {
            if (line.Ignite(view, from, to, margin, burnSpeed, burnTime, burnColors))
                PrepareSparks();
        }
    }

    private static bool TakeShape(HandGesture hand, WeaponFunctionInput.EShape shape)
    {
        if (shape == WeaponFunctionInput.EShape.fist)
            return TakeFist(hand);
        Camera view = Camera.main;
        return view && FindPointed(view, hand, out _, out _); // p6
    }

    // t2: 모든 채팅창을 통틀어 손에 가장 가까운 줄 하나를 집는다
    private static bool TakeFist(HandGesture hand)
    {
        Camera view = Camera.main;
        if (!view)
            return false;
        Vector3 point = view.WorldToScreenPoint(hand.Position);
        if (point.z < view.nearClipPlane)
            return false;

        ChatBoard owner = null;
        ChatLine nearest = null;
        float best = float.MaxValue;
        foreach (ChatBoard board in boards)
        {
            float margin = board.grabMargin * view.pixelHeight;
            for (int i = 0; i < board.lines.Count + board.loose.Count; i++)
            {
                ChatLine line = i < board.lines.Count ? board.lines[i] : board.loose[i - board.lines.Count];
                if (line.Fading || line.Burning || line.Holder != null)
                    continue;
                float distance = line.ScreenDistance(view, point);
                if (distance > margin || distance >= best)
                    continue;
                best = distance;
                owner = board;
                nearest = line;
            }
        }
        if (!nearest)
            return false;

        if (owner.lines.Contains(nearest))
            owner.Detach(nearest);
        nearest.Grab(view, hand);
        return true;
    }

    // t5·t6·t9
    private static void EndFist(HandGesture hand, bool thrown)
    {
        foreach (ChatBoard board in boards)
        {
            foreach (ChatLine line in board.loose)
            {
                if (line.Holder == hand)
                    line.Throw(Camera.main, thrown, board.throwWindow, board.throwGain, board.spinSpeed);
            }
        }
    }

    // p2: 검지 끝에 가장 가까운 쌓인 줄
    private static bool FindPointed(Camera view, HandGesture hand, out ChatBoard owner, out ChatLine nearest)
    {
        owner = null;
        nearest = null;
        Vector3 point = view.WorldToScreenPoint(hand.IndexTip);
        if (point.z < view.nearClipPlane)
            return false;

        float best = float.MaxValue;
        foreach (ChatBoard board in boards)
        {
            if (!board.usePoint)
                continue;
            float margin = board.pointMargin * view.pixelHeight;
            foreach (ChatLine line in board.lines)
            {
                if (line.Fading || line.Burning)
                    continue;
                float distance = line.ScreenDistance(view, point);
                if (distance > margin || distance >= best)
                    continue;
                best = distance;
                owner = board;
                nearest = line;
            }
        }
        return nearest;
    }

    // 손 판정은 채팅창 수와 관계없이 프레임마다 한 번
    private static void TickHands(float deltaTime)
    {
        if (handFrame == Time.frameCount)
            return;
        handFrame = Time.frameCount;
        IReadOnlyList<HandGesture> hands = HandGesture.Hands;
        Camera view = hands.Count > 0 ? Camera.main : null;
        TickPoint(view, deltaTime);
        if (!view)
            return;
        for (int i = 0; i < hands.Count; i++)
            TickSwipe(view, hands[i]);
    }

    // p2·p5: point가 인정된 동안 매 프레임 본다
    private static void TickPoint(Camera view, float deltaTime)
    {
        if (pointer != null && !(view && pointedBoard.usePoint && !pointedLine.Burning && !pointedLine.Fading && Pointing(pointer)))
            EndPoint();
        if (!view)
            return;

        if (pointer == null)
        {
            IReadOnlyList<HandGesture> hands = HandGesture.Hands;
            for (int i = 0; i < hands.Count; i++)
            {
                if (Pointing(hands[i]) && FindPointed(view, hands[i], out ChatBoard board, out ChatLine line))
                {
                    StartPoint(hands[i], board, line);
                    return;
                }
            }
            return;
        }

        if (!FindPointed(view, pointer, out ChatBoard owner, out ChatLine nearest))
        {
            nextLine = null;
            if ((awayTime += deltaTime) >= pointedBoard.pointRelease)
                EndPoint();
            return;
        }
        awayTime = 0f;
        if (nearest == pointedLine)
        {
            nextLine = null;
            return;
        }
        if (nearest != nextLine)
        {
            nextLine = nearest;
            nextTime = 0f;
        }
        if ((nextTime += deltaTime) >= pointedBoard.pointHold)
            StartPoint(pointer, owner, nearest);
    }

    private static bool Pointing(HandGesture hand) => hand.Live && hand.Shape == WeaponFunctionInput.EShape.point;

    private static void StartPoint(HandGesture hand, ChatBoard board, ChatLine line)
    {
        EndPoint();
        pointer = hand;
        pointedBoard = board;
        pointedLine = line;
        board.Layout(0);
    }

    private static void EndPoint()
    {
        ChatBoard board = pointedBoard;
        pointedBoard = null;
        pointedLine = null;
        pointer = null;
        nextLine = null;
        awayTime = 0f;
        if (board)
            board.Layout(0);
    }

    // r1·r2: 편 손이 빠르게 지나간 쌓인 줄을 날린다
    private static void TickSwipe(Camera view, HandGesture hand)
    {
        if (!hand.Live)
            return;
        if (!swipes.TryGetValue(hand, out SwipeState state))
            swipes.Add(hand, state = new SwipeState());

        Vector3 point = view.WorldToScreenPoint(hand.Position);
        if (!hand.Visible || point.z < view.nearClipPlane)
        {
            state.trail.Clear();
            return;
        }
        if (state.frame != Time.frameCount - 1) // 끊긴 뒤의 첫 위치는 앞 위치와 잇지 않는다
            state.trail.Clear();
        state.frame = Time.frameCount;
        bool moved = state.trail.TryGetLast(out Vector2 previous);
        state.trail.Record(point);
        if (!moved || hand.Shape != WeaponFunctionInput.EShape.open)
            return;

        Vector2 speed = state.trail.LatestSpeed();
        foreach (ChatBoard board in boards)
        {
            if (!board.useSwipe || speed.magnitude < board.swipeSpeed * view.pixelHeight)
                continue;
            float margin = board.swipeMargin * view.pixelHeight;
            for (int i = board.lines.Count - 1; i >= 0; i--)
            {
                ChatLine line = board.lines[i];
                if (line.Fading || line.Burning || !line.Overlaps(view, previous, point, margin))
                    continue;
                board.Detach(line);
                line.Launch(view, speed * board.swipeGain, board.spinSpeed);
            }
        }
    }

    private void TickLoose(float deltaTime)
    {
        if (loose.Count == 0)
            return;
        Camera view = Camera.main;
        for (int i = loose.Count - 1; i >= 0; i--)
        {
            ChatLine line = loose[i];
            bool gone = false;
            if (line.Holder != null)
                line.Follow(view);
            else
                gone = line.TickFly(view, deltaTime, gravity * transform.lossyScale.y, flyTime); // v7a
            if (line.Burning && line.TickBurn(deltaTime, sparks, sparkCount))
                gone = true;
            if (gone)
            {
                loose.RemoveAt(i);
                Release(line);
            }
        }
    }

    // 불티는 파티클 하나를 함께 쓰고 글자 자리마다 Emit한다
    private void PrepareSparks()
    {
        if (sparks || !burnParticle)
            return;
        sparks = Instantiate(burnParticle, transform, false);
        ParticleSystem.MainModule main = sparks.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy; // v7a: 채팅창 크기를 따른다
        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.enabled = false;
        sparks.Play(true);
    }

    private void LateUpdate()
    {
        if (emojiVersion != ChatEmojiAtlas.Version)
            RefreshEmojis();
        float deltaTime = Time.deltaTime;
        TickHands(deltaTime);
        if (pending.Count > 0 && pointedBoard != this) // p4
            AddPending();

        TickLoose(deltaTime);
        bool removed = false;
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            ChatLine line = lines[i];
            line.TickMove(deltaTime, moveTime);
            line.TickEmphasis(deltaTime, pointTime, line == pointedLine, pointedBoard == this && line != pointedLine,
                pointScale, dimAlpha);
            if (!line.Fading && line != pointedLine && lifetime > 0f && (line.Age += deltaTime) >= lifetime)
                line.StartFade();
            bool gone = line.Fading && line.TickFade(deltaTime, fadeTime);
            if (line.Burning && line.TickBurn(deltaTime, sparks, sparkCount))
                gone = true;
            if (gone)
            {
                lines.RemoveAt(i);
                Release(line);
                removed = true;
            }
        }
        if (removed)
            Layout(0);
    }

    // c2: 줄 하나를 쌓기에서 빼 손에 들거나 날리는 줄로 옮긴다. 윗줄이 내려와 채운다
    private void Detach(ChatLine line)
    {
        lines.Remove(line);
        loose.Add(line);
        if (line == pointedLine)
            EndPoint();
        else
            Layout(0);
        line.ResetEmphasis();
    }

    // e4: 다 받은 그림을 보이는 줄에 넣는다. 손에 든 줄과 날아가는 줄은 loose에 있어 바뀌지 않는다
    private void RefreshEmojis()
    {
        emojiVersion = ChatEmojiAtlas.Version;
        bool changed = false;
        foreach (ChatLine line in lines)
        {
            if (!line.Burning && line.Emojis.Count > 0)
                changed |= line.Rewrite(Clean(line.Source, line.Emojis), width, maxWrap);
        }
        if (changed)
            Layout(0);
    }

    private void AddPending()
    {
        int added = pending.Count;
        while (pending.Count > 0)
        {
            (string nickname, string content, IReadOnlyDictionary<string, string> emojis) = pending.Dequeue();
            ChatLine line = pool.Count > 0 ? pool.Pop() : Instantiate(linePrefab, lineRoot, false);
            line.transform.localScale = Vector3.one;
            line.transform.localRotation = Quaternion.identity;
            line.Source = content;
            line.Emojis = emojis;
            line.Show(nickname, Clean(content, emojis), nameColor, bodyColor, width, maxWrap);
            lines.Add(line);
        }

        int count = 0;
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            if (!lines[i].Fading && ++count > maxLines) // c4
                lines[i].StartFade();
        }
        Layout(added);
    }

    // 새 줄(끝의 added개)은 아래에서 함께 올라온다
    private void Layout(int added)
    {
        float addedHeight = 0f;
        for (int i = lines.Count - added; i < lines.Count; i++)
            addedHeight += StackHeight(lines[i]) + spacing;

        float y = 0f;
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            if (i >= lines.Count - added)
                lines[i].Place(y - addedHeight);
            lines[i].MoveTo(y);
            y += StackHeight(lines[i]) + spacing;
        }
    }

    private float StackHeight(ChatLine line) => line == pointedLine ? line.Height * pointScale : line.Height;

    private void Release(ChatLine line)
    {
        line.ReleaseEmojis();
        if (!line)
            return;
        line.gameObject.SetActive(false);
        pool.Push(line);
    }

    // h5·h6: 제어·방향 제어·사용자 정의 영역·폰트에 없는 글자를 버리고 길이를 제한한다.
    // emojis가 있으면 {:코드:}를 그림 글자나 :코드:로 바꾼다(e1·e4). 그림은 한 글자로 세고, 코드 중간에서 자르지 않는다
    private string Clean(string source, IReadOnlyDictionary<string, string> emojis)
    {
        builder.Clear();
        int length = 0;
        int marks = 0;
        int closing = -1;
        for (int i = 0; i < source.Length; i++)
        {
            if (i == closing)
                continue;
            int end = emojis != null ? EmojiEnd(source, i) : -1;
            if (end > 0)
            {
                char glyph = default;
                bool image = useEmoji && emojis.TryGetValue(source.Substring(i + 2, end - i - 3), out string url)
                    && ChatEmojiAtlas.TryGetGlyph(url, font, out glyph);
                if (length + (image ? 1 : end - i - 1) > maxLength)
                {
                    builder.Append('…');
                    break;
                }
                if (image)
                {
                    builder.Append(glyph);
                    length++;
                    marks = 0;
                    i = end;
                }
                else
                    closing = end;
                continue;
            }

            int size = char.IsSurrogatePair(source, i) ? 2 : 1;
            int start = i;
            i += size - 1;

            char c = source[start];
            if (c == '\n' || c == '\r' || c == '\t' || c == '\u2028' || c == '\u2029')
                c = ' ';
            else if (size == 1 && (char.IsControl(c) || char.IsSurrogate(c)
                || c >= '\u202A' && c <= '\u202E' || c >= '\u2066' && c <= '\u2069' || c >= '\uE000' && c <= '\uF8FF'))
                continue;

            UnicodeCategory category = size == 1 ? char.GetUnicodeCategory(c) : char.GetUnicodeCategory(source, start);
            bool mark = category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark
                || category == UnicodeCategory.EnclosingMark;
            if (mark && marks >= MaxCombiningMarks)
                continue;

            if (size == 1 ? !font.HasCharacter(c, true, true)
                : !font.HasCharacters(source.Substring(start, size), out _, true, true))
                continue;

            if (length >= maxLength)
            {
                builder.Append('…');
                break;
            }
            if (size == 1)
                builder.Append(c);
            else
                builder.Append(source, start, size);
            length++;
            marks = mark ? marks + 1 : 0;
        }
        return builder.ToString().Trim();
    }

    // start에서 시작하는 {:코드:}의 닫는 }의 위치. 아니면 -1
    private static int EmojiEnd(string source, int start)
    {
        if (source[start] != '{' || start + 1 >= source.Length || source[start + 1] != ':')
            return -1;
        int i = start + 2;
        while (i < source.Length && source[i] != ':' && source[i] != '{' && source[i] != '}' && !char.IsWhiteSpace(source[i]))
            i++;
        return i > start + 2 && i + 1 < source.Length && source[i] == ':' && source[i + 1] == '}' ? i + 1 : -1;
    }

    // c12
    [ContextMenu("시험 채팅 넣기")]
    private void AddTestChat()
    {
        if (!Application.isPlaying)
            return;
        ChatReceiveManager.Publish("시험", TestMessages[testIndex++ % TestMessages.Length]);
    }
}
