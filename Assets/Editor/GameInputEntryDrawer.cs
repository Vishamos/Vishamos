using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 동작·구성 항목: 입력 종류에 맞는 칸만 보인다(명세 06 a32·a35·a41·a42). 저장 값은 바꾸지 않는다.
[CustomPropertyDrawer(typeof(GameInputMotion.ActionEntry))]
[CustomPropertyDrawer(typeof(GameInputMotion.SetKeyEntry))]
public class GameInputEntryDrawer : PropertyDrawer
{
    private static readonly string[] ActionFields = { "layer", "state", "type" };
    private static readonly string[] SetFields = { "set" };

    private static float Line => EditorGUIUtility.singleLineHeight;
    private static float Space => EditorGUIUtility.standardVerticalSpacing;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float h = Line;
        if (!property.isExpanded)
            return h;
        var fields = new List<SerializedProperty>();
        CollectFields(property, fields);
        foreach (SerializedProperty p in fields)
            h += Space + EditorGUI.GetPropertyHeight(p, true);
        return h;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var rect = new Rect(position.x, position.y, position.width, Line);
        var title = new GUIContent($"{label.text}  {Summary(property)}");
        property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, title, true);
        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;
            var fields = new List<SerializedProperty>();
            CollectFields(property, fields);
            foreach (SerializedProperty p in fields)
            {
                rect = new Rect(rect.x, rect.yMax + Space, rect.width, EditorGUI.GetPropertyHeight(p, true));
                if (p.name == "code")
                    EditorGUI.PropertyField(rect, p, new GUIContent(CodeLabel(property, p.intValue), p.tooltip), true);
                else
                    EditorGUI.PropertyField(rect, p, true);
            }
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }

    private static bool IsAction(SerializedProperty entry)
    {
        return entry.FindPropertyRelative("state") != null;
    }

    private static GameInputMotion.EActionInput Input(SerializedProperty entry)
    {
        return (GameInputMotion.EActionInput)entry.FindPropertyRelative("input").enumValueIndex;
    }

    private static void CollectFields(SerializedProperty entry, List<SerializedProperty> fields)
    {
        fields.Add(entry.FindPropertyRelative("input"));
        if (Input(entry) == GameInputMotion.EActionInput.detect)
        {
            SerializedProperty detect = entry.FindPropertyRelative("detect");
            fields.Add(detect.FindPropertyRelative("group"));
            SerializedProperty valueIsNull = detect.FindPropertyRelative("valueIsNull");
            fields.Add(valueIsNull);
            if (!valueIsNull.boolValue)
                fields.Add(detect.FindPropertyRelative("value"));
            SerializedProperty useFrom = detect.FindPropertyRelative("useFrom");
            fields.Add(useFrom);
            if (useFrom.boolValue)
            {
                SerializedProperty fromIsNull = detect.FindPropertyRelative("fromIsNull");
                fields.Add(fromIsNull);
                if (!fromIsNull.boolValue)
                    fields.Add(detect.FindPropertyRelative("from"));
            }
        }
        else
        {
            fields.Add(entry.FindPropertyRelative("code"));
        }
        foreach (string name in IsAction(entry) ? ActionFields : SetFields)
            fields.Add(entry.FindPropertyRelative(name));
    }

    private static string CodeLabel(SerializedProperty entry, int code)
    {
        if (Input(entry) == GameInputMotion.EActionInput.mouse)
            return "code (mouse 1∼5)";
        string name = KeyName(code);
        return name == null ? "code (rawcode)" : $"code ({name})";
    }

    private static string Summary(SerializedProperty entry)
    {
        string input = InputSummary(entry);
        if (!IsAction(entry))
            return $"{input} → 구성 {entry.FindPropertyRelative("set").intValue}";
        string layer = entry.FindPropertyRelative("layer").stringValue;
        string state = entry.FindPropertyRelative("state").stringValue;
        var type = (GameInputMotion.EActionType)entry.FindPropertyRelative("type").enumValueIndex;
        return $"{input} → {layer}/{state} ({type})";
    }

    private static string InputSummary(SerializedProperty entry)
    {
        int code = entry.FindPropertyRelative("code").intValue;
        switch (Input(entry))
        {
            case GameInputMotion.EActionInput.mouse:
                return $"mouse {code}";
            case GameInputMotion.EActionInput.detect:
                SerializedProperty detect = entry.FindPropertyRelative("detect");
                string value = detect.FindPropertyRelative("valueIsNull").boolValue ? "null" : detect.FindPropertyRelative("value").stringValue;
                return $"{detect.FindPropertyRelative("group").stringValue}={value}";
            default:
                return $"key {KeyName(code) ?? code.ToString()}";
        }
    }

    // Windows 가상 키 코드(명세 07 4.5a rawcode)의 자주 쓰는 이름. 없으면 null
    private static string KeyName(int code)
    {
        if (code >= 0x30 && code <= 0x39 || code >= 0x41 && code <= 0x5A)
            return ((char)code).ToString();
        if (code >= 0x60 && code <= 0x69)
            return $"Num{code - 0x60}";
        if (code >= 0x70 && code <= 0x87)
            return $"F{code - 0x6F}";
        switch (code)
        {
            case 0x08: return "Backspace";
            case 0x09: return "Tab";
            case 0x0D: return "Enter";
            case 0x10: return "Shift";
            case 0x11: return "Ctrl";
            case 0x12: return "Alt";
            case 0x14: return "CapsLock";
            case 0x1B: return "Esc";
            case 0x20: return "Space";
            case 0x25: return "←";
            case 0x26: return "↑";
            case 0x27: return "→";
            case 0x28: return "↓";
            case 0xA0: return "LShift";
            case 0xA1: return "RShift";
            case 0xA2: return "LCtrl";
            case 0xA3: return "RCtrl";
            case 0xA4: return "LAlt";
            case 0xA5: return "RAlt";
            case 0xC0: return "`";
            default: return null;
        }
    }
}
