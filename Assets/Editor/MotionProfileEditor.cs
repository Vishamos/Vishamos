using UnityEditor;

// tracking은 게임 입력 중 구성 키만 쓰므로 동작·이동 키를 숨긴다(명세 06 a6). 숨긴 칸의 저장 값은 그대로 둔다.
[CustomEditor(typeof(MotionProfile))]
public class MotionProfileEditor : Editor
{
    private static readonly string[] GameFields = { "actions", "setKeys", "moveKeys" };
    // tracking 항목은 새 필드가 생겨도 빠지지 않게 제외 목록 방식으로 그린다
    private static readonly string[] TrackingExcluded = { "m_Script", "mode", "controller", "actions", "moveKeys" };

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty mode = serializedObject.FindProperty("mode");
        EditorGUILayout.PropertyField(mode);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("controller"));
        if (mode.enumValueIndex == (int)ECharacterMode.game)
        {
            foreach (string name in GameFields)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
        }
        else
        {
            EditorGUILayout.HelpBox("tracking은 동작·이동 키를 쓰지 않습니다. game으로 바꾸면 보입니다. 무기 목록은 CharacterPreset에 있습니다.", MessageType.None);
            DrawPropertiesExcluding(serializedObject, TrackingExcluded);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
