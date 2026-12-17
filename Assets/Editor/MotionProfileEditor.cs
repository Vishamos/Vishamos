using System;
using System.Collections.Generic;
using UnityEditor;

// 모드가 쓰는 값만 보인다(명세 06 a6, 02 m26b). 숨긴 칸의 저장 값은 그대로 둔다.
// 켜고 끄는 값(bool·enum)에 따라 실행 코드가 읽지 않는 칸도 숨긴다.
[CustomEditor(typeof(MotionProfile))]
public class MotionProfileEditor : Editor
{
    private static readonly string[] GameFields =
    {
        "useFilter", "useRootFilter", "minCutoff", "beta", "twistRatio",
        "applyHead", "gameHeadFaceWeight", "rootScale", "rootDeadZone", "rootSmoothTime",
    };
    // tracking 항목은 새 필드가 생겨도 빠지지 않게 제외 목록 방식으로 그린다
    private static readonly HashSet<string> TrackingExcluded = new() { "m_Script", "mode", "controller", "gameHeadFaceWeight" };

    private static readonly string[] PlanarOnly =
    {
        "nearReach", "farReach", "nearDataWeight", "defaultElbowAngle", "highElbowAngle", "highReach",
    };
    private static readonly string[] HingeOnly =
    {
        "fingerRootBack", "fingerRootMaxBend", "fingerSpread", "fingerMidMaxBend", "fingerTipMaxBend",
        "fingerMidBendGain", "fingerTipBendGain",
    };
    private static readonly string[] HeadOnly =
    {
        "neckWeight", "neckShiftWeight", "neckShiftMaxAngle", "neckShiftBodyWeight", "neckShiftDeadZone",
        "neckShiftSmoothTime", "neckShiftTurnLength", "neckShiftTiltLength", "gameHeadFaceWeight",
    };

    private static Dictionary<string, Func<SerializedObject, bool>> visibleIf;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty mode = serializedObject.FindProperty("mode");
        EditorGUILayout.PropertyField(mode);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("controller"));
        if (mode.enumValueIndex == (int)ECharacterMode.game)
        {
            EditorGUILayout.HelpBox("동작·무기·이동 키는 컨트롤러에서 정합니다. 무기 목록은 CharacterPreset에 있습니다.", MessageType.None);
            foreach (string name in GameFields)
            {
                if (IsVisible(name))
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
            }
        }
        else
        {
            SerializedProperty it = serializedObject.GetIterator();
            for (bool enter = true; it.NextVisible(enter); enter = false)
            {
                if (!TrackingExcluded.Contains(it.name) && IsVisible(it.name))
                    EditorGUILayout.PropertyField(it, true);
            }
        }
        serializedObject.ApplyModifiedProperties();
    }

    private bool IsVisible(string name)
    {
        visibleIf ??= BuildConditions();
        return !visibleIf.TryGetValue(name, out var condition) || condition(serializedObject);
    }

    private static Dictionary<string, Func<SerializedObject, bool>> BuildConditions()
    {
        var map = new Dictionary<string, Func<SerializedObject, bool>>
        {
            ["minCutoff"] = AnyFilter,
            ["beta"] = AnyFilter,
            ["handBeta"] = so => Bool(so, "useFilter"),
            ["armIKTarget"] = so => Bool(so, "armIK"),
            ["elbowSwivelMax"] = so => Bool(so, "armIK"),
            ["fingerMinSeg"] = so => Bool(so, "applyFingers"),
            ["fingerTipMinSeg"] = so => Bool(so, "applyFingers"),
            ["fingerHinge"] = so => Bool(so, "applyFingers"),
        };
        foreach (string name in HeadOnly)
            map[name] = so => Bool(so, "applyHead");
        foreach (string name in PlanarOnly)
            map[name] = so => Bool(so, "armIK")
                && so.FindProperty("armIKTarget").enumValueIndex == (int)MotionProfile.EArmIKTarget.planar;
        foreach (string name in HingeOnly)
            map[name] = so => Bool(so, "applyFingers") && Bool(so, "fingerHinge");
        return map;
    }

    private static bool AnyFilter(SerializedObject so) => Bool(so, "useFilter") || Bool(so, "useRootFilter");

    private static bool Bool(SerializedObject so, string name) => so.FindProperty(name).boolValue;
}
