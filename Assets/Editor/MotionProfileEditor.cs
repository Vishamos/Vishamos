using UnityEditor;

// 모드가 쓰는 값만 보인다(명세 06 a6, 02 m26b). 숨긴 칸의 저장 값은 그대로 둔다.
[CustomEditor(typeof(MotionProfile))]
public class MotionProfileEditor : Editor
{
    private static readonly string[] GameFields =
    {
        "useFilter", "useRootFilter", "minCutoff", "beta", "twistRatio",
        "applyHead", "gameHeadFaceWeight", "rootScale", "rootDeadZone", "rootSmoothTime",
    };
    // tracking 항목은 새 필드가 생겨도 빠지지 않게 제외 목록 방식으로 그린다
    private static readonly string[] TrackingExcluded = { "m_Script", "mode", "controller", "gameHeadFaceWeight" };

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
                EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
        }
        else
            DrawPropertiesExcluding(serializedObject, TrackingExcluded);
        serializedObject.ApplyModifiedProperties();
    }
}
