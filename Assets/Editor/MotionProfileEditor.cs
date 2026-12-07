using UnityEditor;

// tracking 캐릭터는 게임 입력 항목을 쓰지 않으므로 숨긴다(명세 06 a5). weapons는 대화 캐릭터도 쓴다(명세 10 w7). 숨긴 칸의 저장 값은 그대로 둔다.
[CustomEditor(typeof(MotionProfile))]
public class MotionProfileEditor : Editor
{
    private static readonly string[] GameFields = { "weaponMotions", "weapons", "actions", "setKeys", "moveKeys" };
    // tracking 항목은 새 필드가 생겨도 빠지지 않게 제외 목록 방식으로 그린다
    private static readonly string[] TrackingExcluded = { "m_Script", "mode", "controller", "weaponMotions", "weapons", "actions", "setKeys", "moveKeys" };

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
            EditorGUILayout.HelpBox("tracking 캐릭터는 무기 모션·동작·이동 키를 쓰지 않습니다. game으로 바꾸면 보입니다. weapons는 대화 캐릭터도 손에 들어 보입니다.", MessageType.None);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("weapons"), true);
            DrawPropertiesExcluding(serializedObject, TrackingExcluded);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
