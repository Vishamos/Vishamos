using UnityEditor;

// tracking 캐릭터는 게임 입력 항목을 쓰지 않으므로 숨긴다(명세 06 a5). 숨긴 칸의 저장 값은 그대로 둔다.
[CustomEditor(typeof(MotionProfile))]
public class MotionProfileEditor : Editor
{
    private static readonly string[] GameFields = { "animSets", "actions", "setKeys", "moveKeys" };
    private static readonly string[] TrackingFields = { "armIK", "personArmLength", "nearReach", "farReach", "defaultElbowAngle", "deskDrop", "deskRecover" };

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
            EditorGUILayout.HelpBox("tracking 캐릭터는 구성·동작·이동 키를 쓰지 않습니다. game으로 바꾸면 보입니다.", MessageType.None);
            foreach (string name in TrackingFields)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
        }
        serializedObject.ApplyModifiedProperties();
    }
}
