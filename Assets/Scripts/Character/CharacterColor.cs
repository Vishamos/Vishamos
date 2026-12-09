using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 colors·toon_colors로 캐릭터 툰 머티리얼의 슬롯 색·그림자·림·외곽선 색을 바꾼다. 명세 11 k10∼k12·k14·k20·k21·k23∼k25.
// 배치: CharacterManager가 캐릭터를 만들 때 모델 루트에 붙인다. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class CharacterColor : MonoBehaviour
{
    private struct Slot
    {
        public Renderer renderer;
        public int index;
    }

    private const string ToonShaderName = "Vishamos/Toon";
    private const int SlotCount = 8;
    private const int ShadeIndex = SlotCount;
    private const int RimIndex = SlotCount + 1;
    private const int OutlineIndex = SlotCount + 2;
    private const int PropertyCount = SlotCount + 3;

    private static readonly int[] propertyIds = CreatePropertyIds();

    private Slot[] slots;
    private Material[] materials; // slots와 같은 순서. 처음 바꿀 때 만든 인스턴스(k10)
    private Color[] originals; // 머티리얼마다 PropertyCount개(k11)
    private readonly string[] colorValues = new string[SlotCount]; // 받은 값 그대로(k23). null = 원래 값
    private readonly string[] toonValues = new string[3];

    private static int[] CreatePropertyIds()
    {
        var ids = new int[PropertyCount];
        for (int i = 0; i < SlotCount; i++)
            ids[i] = Shader.PropertyToID($"_SlotColor{i}");
        ids[ShadeIndex] = Shader.PropertyToID("_ShadeColor");
        ids[RimIndex] = Shader.PropertyToID("_RimColor");
        ids[OutlineIndex] = Shader.PropertyToID("_OutlineColor");
        return ids;
    }

    // 무기 등 나중에 붙는 오브젝트가 들어오지 않게 만들 때 한 번만 모은다(k10)
    public static CharacterColor Attach(GameObject model)
    {
        var color = model.AddComponent<CharacterColor>();
        var list = new System.Collections.Generic.List<Slot>();
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] shared = renderer.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
                if (shared[i] && shared[i].shader && shared[i].shader.name == ToonShaderName)
                    list.Add(new Slot { renderer = renderer, index = i });
        }
        color.slots = list.ToArray();
        return color;
    }

    // 처음 바꿀 때 인스턴스로 바꾸고 원래 값을 기억한다. EyeGazeUvDriver가 이미 만든 인스턴스는 그대로 돌려받는다(명세 04 1e-6)
    private void EnsureInstances()
    {
        if (materials != null)
            return;
        materials = new Material[slots.Length];
        originals = new Color[slots.Length * PropertyCount];
        Renderer last = null;
        Material[] instances = null;
        for (int m = 0; m < slots.Length; m++)
        {
            if (slots[m].renderer != last)
            {
                last = slots[m].renderer;
                instances = last.materials;
            }
            Material material = instances[slots[m].index];
            materials[m] = material;
            for (int p = 0; p < PropertyCount; p++)
                originals[m * PropertyCount + p] = material.GetColor(propertyIds[p]);
        }
    }

    private void SetProperty(int property, Color? color)
    {
        if (materials == null)
            return;
        for (int m = 0; m < materials.Length; m++)
            if (materials[m])
                materials[m].SetColor(propertyIds[property], color ?? originals[m * PropertyCount + property]);
    }

    private static bool AnyValue(string[] values)
    {
        foreach (string v in values)
            if (v != null)
                return true;
        return false;
    }

    private void SetColors(string[] values, Color?[] colors)
    {
        if (materials == null && !AnyValue(values))
            return;
        EnsureInstances();
        for (int i = 0; i < SlotCount; i++)
        {
            colorValues[i] = values[i];
            SetProperty(i, colors[i]);
        }
    }

    private void SetToon(string[] values, Color?[] colors)
    {
        if (materials == null && !AnyValue(values))
            return;
        EnsureInstances();
        for (int i = 0; i < 3; i++)
        {
            toonValues[i] = values[i];
            SetProperty(ShadeIndex + i, colors[i]);
        }
    }

    private JToken ColorsToken()
    {
        var array = new JArray();
        foreach (string v in colorValues)
            array.Add(v != null ? (JToken)v : JValue.CreateNull());
        return array;
    }

    private JToken ToonToken()
    {
        return new JObject
        {
            ["shade"] = toonValues[0] != null ? (JToken)toonValues[0] : JValue.CreateNull(),
            ["rim"] = toonValues[1] != null ? (JToken)toonValues[1] : JValue.CreateNull(),
            ["outline"] = toonValues[2] != null ? (JToken)toonValues[2] : JValue.CreateNull(),
        };
    }

    private void OnDestroy()
    {
        if (materials == null)
            return;
        foreach (Material material in materials)
            if (material)
                Destroy(material);
    }

    // null 또는 "#RRGGBB"(hasAlpha면 "#RRGGBBAA"). 알파가 없으면 1. 슬롯·그림자·외곽선 색의 알파는 셰이더가 쓰지 않는다(k12)
    private static bool TryParseColor(JToken token, bool hasAlpha, out string text, out Color? color)
    {
        text = null;
        color = null;
        if (token.Type == JTokenType.Null)
            return true;
        if (token.Type != JTokenType.String)
            return false;
        string s = (string)token;
        int digits = hasAlpha ? 8 : 6;
        if (s.Length != digits + 1 || s[0] != '#'
            || !uint.TryParse(s.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            return false;
        if (!hasAlpha)
            value = (value << 8) | 0xFF;
        text = s;
        color = new Color32((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    private static bool TryParseColors(JToken value, out string[] texts, out Color?[] colors)
    {
        texts = new string[SlotCount];
        colors = new Color?[SlotCount];
        if (!(value is JArray array) || array.Count != SlotCount)
            return false;
        for (int i = 0; i < SlotCount; i++)
            if (!TryParseColor(array[i], false, out texts[i], out colors[i]))
                return false;
        return true;
    }

    private static bool TryParseToon(JToken value, out string[] texts, out Color?[] colors)
    {
        texts = new string[3];
        colors = new Color?[3];
        if (!(value is JObject obj))
            return false;
        string[] keys = { "shade", "rim", "outline" };
        for (int i = 0; i < 3; i++)
            if (!obj.TryGetValue(keys[i], out JToken item) || !TryParseColor(item, i == 1, out texts[i], out colors[i]))
                return false;
        return true;
    }

    // 명세 11 k20·k21·k23·k24. 캐릭터가 있을 때만 받고, 값은 저장하지 않는다(Handled)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("colors", value =>
        {
            if (!CharacterManager.Instance)
                return CharacterManager.NoManager(nameof(CharacterManager), "colors");
            CharacterColor target = CharacterManager.CurrentColor;
            if (!target)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 colors를 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            if (!TryParseColors(value, out string[] texts, out Color?[] colors))
                return SocketManager.EConfigResult.Invalid;
            target.SetColors(texts, colors);
            return SocketManager.EConfigResult.Handled;
        }, () => CharacterManager.CurrentColor is CharacterColor c && c ? c.ColorsToken() : null, order: SocketManager.ColorConfigOrder);
        SocketManager.RegisterConfigKey("toon_colors", value =>
        {
            if (!CharacterManager.Instance)
                return CharacterManager.NoManager(nameof(CharacterManager), "toon_colors");
            CharacterColor target = CharacterManager.CurrentColor;
            if (!target)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 toon_colors를 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            if (!TryParseToon(value, out string[] texts, out Color?[] colors))
                return SocketManager.EConfigResult.Invalid;
            target.SetToon(texts, colors);
            return SocketManager.EConfigResult.Handled;
        }, () => CharacterManager.CurrentColor is CharacterColor c && c ? c.ToonToken() : null, order: SocketManager.ColorConfigOrder);
    }
}
