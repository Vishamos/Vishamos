using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

// 채팅창(명세 14 §2). 배치 오브젝트 프리팹 루트에 붙인다. 원점이 맨 아래 줄의 아래 가운데이고 위로 쌓인다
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

    private static bool warnedSetup;

    private readonly List<ChatLine> lines = new List<ChatLine>(); // 오래된 것부터
    private readonly Stack<ChatLine> pool = new Stack<ChatLine>();
    private readonly Queue<(string nickname, string content)> pending = new Queue<(string, string)>();
    private readonly StringBuilder builder = new StringBuilder();
    private TMP_FontAsset font;
    private ParticleSystem sparks;
    private int testIndex;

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
        WeaponChargeBeam.Fired += OnBeam;
    }

    // c10: 끄기·삭제·공간 바꾸기
    private void OnDisable()
    {
        ChatReceiveManager.Received -= OnChat;
        WeaponChargeBeam.Fired -= OnBeam;
        if (sparks)
            sparks.Clear(true);
        foreach (ChatLine line in lines)
            Release(line);
        lines.Clear();
        pending.Clear();
    }

    private void OnChat(string nickname, string content)
    {
        content = Clean(content);
        if (content.Length == 0)
            return;
        pending.Enqueue((Clean(nickname), content));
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
        foreach (ChatLine line in lines)
        {
            if (line.Ignite(view, from, to, margin, burnSpeed, burnTime, burnColors))
                PrepareSparks();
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
        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.enabled = false;
        sparks.Play(true);
    }

    private void LateUpdate()
    {
        if (pending.Count > 0)
            AddPending();

        float deltaTime = Time.deltaTime;
        bool removed = false;
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            ChatLine line = lines[i];
            line.TickMove(deltaTime, moveTime);
            if (!line.Fading && lifetime > 0f && (line.Age += deltaTime) >= lifetime)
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

    // c2: 줄 하나를 쌓기에서 뺀다. 윗줄이 내려와 채운다. 뺀 줄은 그대로 남는다
    public bool Detach(ChatLine line)
    {
        if (!lines.Remove(line))
            return false;
        Layout(0);
        return true;
    }

    private void AddPending()
    {
        int added = pending.Count;
        while (pending.Count > 0)
        {
            (string nickname, string content) = pending.Dequeue();
            ChatLine line = pool.Count > 0 ? pool.Pop() : Instantiate(linePrefab, transform, false);
            line.transform.localScale = Vector3.one;
            line.Show(nickname, content, nameColor, bodyColor, width, maxWrap);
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
            addedHeight += lines[i].Height + spacing;

        float y = 0f;
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            if (i >= lines.Count - added)
                lines[i].Place(y - addedHeight);
            lines[i].MoveTo(y);
            y += lines[i].Height + spacing;
        }
    }

    private void Release(ChatLine line)
    {
        if (!line)
            return;
        line.gameObject.SetActive(false);
        pool.Push(line);
    }

    // h5·h6: 제어·방향 제어·사용자 정의 영역·폰트에 없는 글자를 버리고 길이를 제한한다
    private string Clean(string source)
    {
        builder.Clear();
        int length = 0;
        int marks = 0;
        for (int i = 0; i < source.Length; i++)
        {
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

    // c12
    [ContextMenu("시험 채팅 넣기")]
    private void AddTestChat()
    {
        if (!Application.isPlaying)
            return;
        ChatReceiveManager.Publish("시험", TestMessages[testIndex++ % TestMessages.Length]);
    }
}
