using TMPro;
using UnityEngine;

// 채팅 하나(명세 14 c9). 줄 프리팹 루트에 붙인다. 자리와 수명은 ChatBoard가 정한다
[RequireComponent(typeof(TextMeshPro))]
public class ChatLine : MonoBehaviour
{
    private const string Ellipsis = "…";

    private TextMeshPro text;
    private int nameLength;
    private Color nameColor;
    private Color bodyColor;
    private float alpha;
    private float fromY;
    private float targetY;
    private float moveElapsed;
    private float fadeElapsed;
    private bool moving;

    public float Height { get; private set; }
    public float Age { get; set; }
    public bool Fading { get; private set; }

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
        this.nameColor = nameColor;
        this.bodyColor = bodyColor;
        nameLength = nickname.Length;
        alpha = 1f;
        fadeElapsed = 0f;
        Fading = false;
        Age = 0f;
        moving = false;
        gameObject.SetActive(true);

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
        Paint(text.textInfo);
        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        return alpha <= 0f;
    }

    // c8: 태그를 쓰지 않고 글자 정점 색으로 입힌다
    private void Paint(TMP_TextInfo info)
    {
        Color name = nameColor;
        Color body = bodyColor;
        name.a *= alpha;
        body.a *= alpha;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];
            if (!c.isVisible)
                continue;
            Color32 color = c.index < nameLength ? name : body;
            Color32[] colors = info.meshInfo[c.materialReferenceIndex].colors32;
            int v = c.vertexIndex;
            colors[v] = color;
            colors[v + 1] = color;
            colors[v + 2] = color;
            colors[v + 3] = color;
        }
    }
}
