using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 채팅 하나(명세 14 c9). 줄 프리팹 루트에 붙인다. 자리와 수명은 ChatBoard가 정한다
[RequireComponent(typeof(TextMeshPro))]
public class ChatLine : MonoBehaviour
{
    private const string Ellipsis = "…";
    private const int SampleCount = 128; // 손 위치 기록. throwWindow 0.3초는 240fps에서 72개
    private const float SpeedSpan = 0.05f; // 던지는 속도를 재는 구간(초). 한 프레임 간격은 떨림이 크다

    private TextMeshPro text;
    private string content = "";
    private string nickname;
    private int nameLength;
    private Color nameColor;
    private Color bodyColor;
    private float alpha;
    private float fromY;
    private float targetY;
    private float moveElapsed;
    private float fadeElapsed;
    private bool moving;
    private float[] burnDelays = new float[0]; // 글자마다 타기 시작하는 시각
    private float burnElapsed;
    private float burnEnd;
    private float burnTime;
    private Color[] burnColors;
    private Vector2 grabOffset; // 손에서 글자 가운데까지(화면)
    private float depth;
    private Vector2[] samples;
    private float[] sampleTimes;
    private int sampleNext;
    private int sampleUsed;
    private Vector3 velocity;
    private float spin;
    private float flyElapsed;

    public HandGesture Holder { get; private set; } // 이 줄을 든 손. null = 들지 않음
    public bool Burning { get; private set; }
    public float Height { get; private set; }
    public float Age { get; set; }
    public bool Fading { get; private set; }
    public string Source { get; set; } // 정리하기 전 내용. 그림을 받은 뒤 다시 정리할 때 쓴다(e4)
    public IReadOnlyDictionary<string, string> Emojis { get; set; }

    public void Show(string nickname, string content, Color nameColor, Color bodyColor, float width, int maxWrap)
    {
        if (!text)
        {
            text = GetComponent<TextMeshPro>();
            text.richText = false;
            text.parseCtrlCharacters = false; // 글자로 친 \n·\u….도 그대로 보인다(h4)
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.BottomLeft;
            text.margin = Vector4.zero;
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.OnPreRenderText += Paint; // 메시를 다시 만들 때마다 정점 색을 다시 입힌다
        }
        this.nickname = nickname;
        this.nameColor = nameColor;
        this.bodyColor = bodyColor;
        nameLength = nickname.Length;
        alpha = 1f;
        fadeElapsed = 0f;
        Fading = false;
        Burning = false;
        Holder = null;
        Age = 0f;
        moving = false;
        gameObject.SetActive(true);
        Write(content, width, maxWrap);
    }

    // e4: 나이·자리 이동·흐려지기는 이어 간다. 바뀐 것이 없으면 false
    public bool Rewrite(string content, float width, int maxWrap)
    {
        if (content == this.content)
            return false;
        Write(content, width, maxWrap);
        return true;
    }

    // e6: 화면에서 사라졌으니 그림 칸을 다시 써도 된다
    public void ReleaseEmojis()
    {
        ChatEmojiAtlas.Release(content);
        content = "";
        Source = null;
        Emojis = null;
    }

    private void Write(string content, float width, int maxWrap)
    {
        ChatEmojiAtlas.Hold(content);
        ChatEmojiAtlas.Release(this.content);
        this.content = content;
        if (text.spriteAsset != ChatEmojiAtlas.SpriteAsset)
            text.spriteAsset = ChatEmojiAtlas.SpriteAsset;

        string full = nickname.Length > 0 ? nickname + ": " + content : content;
        text.rectTransform.sizeDelta = new Vector2(width, 0f);
        SetText(full);

        maxWrap = Mathf.Max(1, maxWrap);
        TMP_TextInfo info = text.textInfo;
        if (info.lineCount > maxWrap) // c6
        {
            int cut = info.characterInfo[info.lineInfo[maxWrap - 1].lastCharacterIndex].index;
            while (cut > 0)
            {
                if (char.IsLowSurrogate(full[cut]))
                    cut--;
                SetText(full.Substring(0, cut) + Ellipsis);
                if (text.textInfo.lineCount <= maxWrap)
                    break;
                cut--;
            }
            info = text.textInfo;
        }

        Height = info.lineCount > 0 ? info.lineInfo[0].ascender - info.lineInfo[info.lineCount - 1].descender : 0f;
        text.rectTransform.sizeDelta = new Vector2(width, Height);
        text.ForceMeshUpdate();
    }

    private void SetText(string value)
    {
        text.text = value;
        text.ForceMeshUpdate();
    }

    public void Place(float y)
    {
        targetY = y;
        moving = false;
        transform.localPosition = new Vector3(0f, y, 0f);
    }

    public void MoveTo(float y)
    {
        if (Mathf.Approximately(y, targetY))
            return;
        fromY = transform.localPosition.y;
        targetY = y;
        moveElapsed = 0f;
        moving = true;
    }

    public void TickMove(float deltaTime, float duration)
    {
        if (!moving)
            return;
        moveElapsed += deltaTime;
        float t = duration > 0f ? Mathf.Clamp01(moveElapsed / duration) : 1f;
        transform.localPosition = new Vector3(0f, Mathf.Lerp(fromY, targetY, Mathf.SmoothStep(0f, 1f, t)), 0f);
        moving = t < 1f;
    }

    public void StartFade() => Fading = true;

    // 다 흐려졌으면 true
    public bool TickFade(float deltaTime, float duration)
    {
        fadeElapsed += deltaTime;
        alpha = duration > 0f ? 1f - Mathf.Clamp01(fadeElapsed / duration) : 0f;
        Repaint();
        return alpha <= 0f;
    }

    // t2·t4: 지금 깊이를 유지한 채 손을 따라간다. 날아가던 줄도 다시 집는다
    public void Grab(Camera view, HandGesture hand)
    {
        Holder = hand;
        moving = false;
        Vector3 center = view.WorldToScreenPoint(Center);
        depth = center.z;
        Vector2 point = view.WorldToScreenPoint(hand.Position);
        grabOffset = (Vector2)center - point;
        if (samples == null)
        {
            samples = new Vector2[SampleCount];
            sampleTimes = new float[SampleCount];
        }
        sampleNext = 0;
        sampleUsed = 0;
        Record(point);
    }

    public void Follow(Camera view)
    {
        if (!view)
            return;
        Vector3 point = view.WorldToScreenPoint(Holder.Position);
        if (point.z < view.nearClipPlane)
            return;
        Record(point);
        Vector3 target = view.ScreenToWorldPoint(new Vector3(point.x + grabOffset.x, point.y + grabOffset.y, depth));
        transform.position += target - Center;
    }

    // t5·t6: thrown이 아니면 그 자리에서 떨어진다
    public void Throw(Camera view, bool thrown, float window, float gain, float spinSpeed)
    {
        Holder = null;
        velocity = Vector3.zero;
        spin = 0f;
        flyElapsed = 0f;
        if (!thrown || !view)
            return;
        Vector2 speed = FastestSpeed(window) * gain; // 픽셀/초
        Vector3 center = view.WorldToScreenPoint(Center);
        velocity = view.ScreenToWorldPoint(center + (Vector3)speed) - view.ScreenToWorldPoint(center);
        spin = -speed.x / view.pixelHeight * spinSpeed;
    }

    // t7: 화면 평면에서 날아간다. 없어질 때가 되면 true
    public bool TickFly(Camera view, float deltaTime, float gravity, float duration)
    {
        flyElapsed += deltaTime;
        if (flyElapsed >= duration)
            return true;
        if (!view)
            return false;
        velocity -= view.transform.up * (gravity * deltaTime);
        transform.position += velocity * deltaTime;
        transform.RotateAround(Center, view.transform.forward, spin * deltaTime);
        return OffScreen(view);
    }

    // 화면 좌표의 점에서 글자 영역까지의 거리. 안이면 0, 카메라 뒤면 MaxValue
    public float ScreenDistance(Camera view, Vector2 point)
    {
        if (!ScreenCorners(view, out Vector2 a, out Vector2 b, out Vector2 c, out Vector2 d))
            return float.MaxValue;
        if (Inside(point, a, b, c, d))
            return 0f;
        return Mathf.Min(Mathf.Min(SegmentDistance(point, a, b), SegmentDistance(point, b, c)),
            Mathf.Min(SegmentDistance(point, c, d), SegmentDistance(point, d, a)));
    }

    private Vector3 Center => transform.TransformPoint(text.textBounds.center);

    private void Record(Vector2 point)
    {
        samples[sampleNext] = point;
        sampleTimes[sampleNext] = Time.time;
        sampleNext = (sampleNext + 1) % SampleCount;
        sampleUsed = Mathf.Min(sampleUsed + 1, SampleCount);
    }

    // 최근 window초의 기록에서 SpeedSpan 이상 떨어진 두 점 사이가 가장 빠른 속도
    private Vector2 FastestSpeed(float window)
    {
        float since = Time.time - window;
        Vector2 fastest = Vector2.zero;
        int oldest = (sampleNext - sampleUsed + SampleCount) % SampleCount;
        int end = 0;
        for (int i = 0; i < sampleUsed; i++)
        {
            int from = (oldest + i) % SampleCount;
            if (sampleTimes[from] < since)
                continue;
            end = Mathf.Max(end, i + 1);
            while (end < sampleUsed && sampleTimes[(oldest + end) % SampleCount] - sampleTimes[from] < SpeedSpan)
                end++;
            if (end >= sampleUsed)
                break;
            int to = (oldest + end) % SampleCount;
            Vector2 speed = (samples[to] - samples[from]) / (sampleTimes[to] - sampleTimes[from]);
            if (speed.sqrMagnitude > fastest.sqrMagnitude)
                fastest = speed;
        }
        return fastest;
    }

    private bool OffScreen(Camera view)
    {
        if (!ScreenCorners(view, out Vector2 a, out Vector2 b, out Vector2 c, out Vector2 d))
            return true;
        Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
        Vector2 max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
        return max.x < 0f || max.y < 0f || min.x > view.pixelWidth || min.y > view.pixelHeight;
    }

    // b2·b4·b5: 화면의 선분(from∼to)이 글자 영역에 닿으면 태우기 시작한다. 새로 타기 시작하면 true
    public bool Ignite(Camera view, Vector2 from, Vector2 to, float margin, float speed, float time, Color[] colors)
    {
        if (Burning || !Overlaps(view, from, to, margin))
            return false;

        TMP_TextInfo info = text.textInfo;
        if (burnDelays.Length < info.characterCount)
            burnDelays = new float[info.characterCount];
        speed = Mathf.Max(0.01f, speed);
        burnTime = Mathf.Max(0.01f, time);
        burnColors = colors;
        burnElapsed = 0f;
        burnEnd = 0f;

        for (int l = 0; l < info.lineCount; l++)
        {
            int first = info.lineInfo[l].firstCharacterIndex;
            int last = info.lineInfo[l].lastCharacterIndex;
            int seed = first;
            float nearest = float.MaxValue;
            for (int i = first; i <= last; i++)
            {
                if (!info.characterInfo[i].isVisible)
                    continue;
                Vector2 point = view.WorldToScreenPoint(CharacterCenter(info.characterInfo[i]));
                float distance = SegmentDistance(point, from, to);
                if (distance < nearest)
                {
                    nearest = distance;
                    seed = i;
                }
            }
            for (int i = first; i <= last; i++)
            {
                burnDelays[i] = Mathf.Abs(i - seed) / speed;
                if (info.characterInfo[i].isVisible)
                    burnEnd = Mathf.Max(burnEnd, burnDelays[i] + burnTime);
            }
        }
        Burning = true;
        return true;
    }

    // 다 탔으면 true. sparks는 없어도 된다
    public bool TickBurn(float deltaTime, ParticleSystem sparks, int sparkCount)
    {
        float previous = burnElapsed;
        burnElapsed += deltaTime;
        if (sparks && sparkCount > 0)
            EmitSparks(sparks, sparkCount, previous);
        Repaint();
        return burnElapsed >= burnEnd;
    }

    private void EmitSparks(ParticleSystem sparks, int count, float previous)
    {
        TMP_TextInfo info = text.textInfo;
        ParticleSystem.EmitParams emit = default;
        emit.applyShapeToPosition = true;
        for (int i = 0; i < info.characterCount; i++)
        {
            if (!info.characterInfo[i].isVisible || burnDelays[i] < previous || burnDelays[i] >= burnElapsed)
                continue;
            emit.position = CharacterCenter(info.characterInfo[i]);
            sparks.Emit(emit, count);
        }
    }

    private Vector3 CharacterCenter(in TMP_CharacterInfo c) =>
        text.transform.TransformPoint((c.bottomLeft + c.topRight) * 0.5f);

    // 채팅창이 돌아가 있을 수 있어 글자 영역의 네 모서리를 각각 화면으로 바꾼다
    private bool ScreenCorners(Camera view, out Vector2 first, out Vector2 second, out Vector2 third, out Vector2 fourth)
    {
        Bounds bounds = text.textBounds;
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        Vector3 a = view.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(min.x, min.y)));
        Vector3 b = view.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(min.x, max.y)));
        Vector3 c = view.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(max.x, max.y)));
        Vector3 d = view.WorldToScreenPoint(text.transform.TransformPoint(new Vector3(max.x, min.y)));
        float near = view.nearClipPlane;
        first = a;
        second = b;
        third = c;
        fourth = d;
        return a.z >= near && b.z >= near && c.z >= near && d.z >= near;
    }

    private bool Overlaps(Camera view, Vector2 from, Vector2 to, float margin)
    {
        if (!ScreenCorners(view, out Vector2 a, out Vector2 b, out Vector2 c, out Vector2 d))
            return false;
        if (Inside(from, a, b, c, d) || Inside(to, a, b, c, d))
            return true;
        return Touches(from, to, a, b, margin) || Touches(from, to, b, c, margin)
            || Touches(from, to, c, d, margin) || Touches(from, to, d, a, margin);
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float ab = Cross(b - a, p - a);
        float bc = Cross(c - b, p - b);
        float cd = Cross(d - c, p - c);
        float da = Cross(a - d, p - d);
        return ab > 0f && bc > 0f && cd > 0f && da > 0f || ab < 0f && bc < 0f && cd < 0f && da < 0f;
    }

    private static bool Touches(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float margin)
    {
        if (Cross(b - a, c - a) * Cross(b - a, d - a) < 0f && Cross(d - c, a - c) * Cross(d - c, b - c) < 0f)
            return true;
        return SegmentDistance(a, c, d) <= margin || SegmentDistance(b, c, d) <= margin
            || SegmentDistance(c, a, b) <= margin || SegmentDistance(d, a, b) <= margin;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float length = ab.sqrMagnitude;
        float t = length > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / length) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private void Repaint()
    {
        Paint(text.textInfo);
        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    // b5: 원래 색에서 burnColors를 차례로 거친다
    private Color Burn(Color original, float t)
    {
        int count = burnColors.Length;
        if (t <= 0f || count == 0)
            return original;
        float step = Mathf.Clamp01(t) * count;
        int i = Mathf.Min((int)step, count - 1);
        return Color.Lerp(i == 0 ? original : burnColors[i - 1], burnColors[i], step - i);
    }

    // c8: 태그를 쓰지 않고 글자 정점 색으로 입힌다
    private void Paint(TMP_TextInfo info)
    {
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];
            if (!c.isVisible)
                continue;
            Color painted = c.elementType == TMP_TextElementType.Sprite ? Color.white
                : c.index < nameLength ? nameColor : bodyColor;
            if (Burning)
                painted = Burn(painted, (burnElapsed - burnDelays[i]) / burnTime);
            painted.a *= alpha;
            Color32 color = painted;
            Color32[] colors = info.meshInfo[c.materialReferenceIndex].colors32;
            int v = c.vertexIndex;
            colors[v] = color;
            colors[v + 1] = color;
            colors[v + 2] = color;
            colors[v + 3] = color;
        }
    }
}
