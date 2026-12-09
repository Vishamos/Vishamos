using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 대응표 한 줄: 종류에 맞는 칸만, 메시·블렌드셰이프 이름 드롭다운(명세 04 §1b-2, §1h-6), 값 1 포즈 기록(§1b-6).
// FaceExpression 인스펙터 안에서만 드롭다운·포즈 기록을 쓴다. 프로필 에셋을 직접 열면 이름 칸은 텍스트 입력.
[CustomPropertyDrawer(typeof(FaceExpressionProfile.Mapping))]
public class FaceExpressionMappingDrawer : PropertyDrawer
{
    private static readonly string[] CommonFields = { "kind", "sources", "inMin", "inMax" };
    private static readonly string[] BlendShapeFields = { "meshName", "target", "maxWeight" };
    private static readonly string[] BoneFields = { "target", "rotation", "position", "scale" };

    // 인스펙터를 그릴 때마다 이름을 새로 꺼내지 않게 한다. FaceExpressionEditor가 그리기 시작할 때 비운다
    private static readonly Dictionary<string, (string[] Names, GUIContent[] Options)> ShapeCache = new();
    private static (string[] Names, GUIContent[] Options)? meshCache;
    private static SkinnedMeshRenderer[] ownerRenderers;

    private static float Line => EditorGUIUtility.singleLineHeight;
    private static float Space => EditorGUIUtility.standardVerticalSpacing;
    private static float HelpHeight => Line * 2f;

    internal static void ClearCache()
    {
        ShapeCache.Clear();
        meshCache = null;
        ownerRenderers = null;
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float h = Line;
        if (!property.isExpanded)
            return h;
        bool bone = IsBone(property);
        foreach (string name in CommonFields)
            h += Space + EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name), true);
        foreach (string name in bone ? BoneFields : BlendShapeFields)
            h += Space + EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name), true);
        if (bone)
        {
            if (IsScaleZero(property))
                h += Space + HelpHeight;
            h += Space + Line;
        }
        return h;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var rect = new Rect(position.x, position.y, position.width, Line);
        property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, label, true);
        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;
            bool bone = IsBone(property);
            foreach (string name in CommonFields)
                rect = Field(rect, property.FindPropertyRelative(name));
            foreach (string name in bone ? BoneFields : BlendShapeFields)
            {
                SerializedProperty p = property.FindPropertyRelative(name);
                if (!bone && name == "meshName")
                    rect = MeshPopup(rect, p);
                else if (!bone && name == "target")
                    rect = ShapePopup(rect, property, p);
                else
                    rect = Field(rect, p);
            }
            if (bone)
                rect = PoseRecord(rect, property);
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }

    private static bool IsBone(SerializedProperty map)
    {
        return map.FindPropertyRelative("kind").enumValueIndex == (int)FaceExpression.EOutputKind.Bone;
    }

    private static bool IsScaleZero(SerializedProperty map)
    {
        return map.FindPropertyRelative("scale").vector3Value == Vector3.zero;
    }

    private static Rect Next(Rect rect, float height)
    {
        return new Rect(rect.x, rect.yMax + Space, rect.width, height);
    }

    private static Rect Field(Rect rect, SerializedProperty p)
    {
        rect = Next(rect, EditorGUI.GetPropertyHeight(p, true));
        EditorGUI.PropertyField(rect, p, true);
        return rect;
    }

    private static SkinnedMeshRenderer[] OwnerRenderers()
    {
        ownerRenderers ??= FaceExpressionEditor.Owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        return ownerRenderers;
    }

    private static (string[] Names, GUIContent[] Options) Meshes()
    {
        if (meshCache.HasValue)
            return meshCache.Value;
        var names = new List<string> { "" };
        var options = new List<GUIContent> { new GUIContent("(전체)") };
        foreach (var r in OwnerRenderers())
        {
            if (!r.sharedMesh || r.sharedMesh.blendShapeCount == 0 || names.Contains(r.name))
                continue;
            names.Add(r.name);
            options.Add(new GUIContent(r.name));
        }
        meshCache = (names.ToArray(), options.ToArray());
        return meshCache.Value;
    }

    private static (string[] Names, GUIContent[] Options) Shapes(string meshName)
    {
        if (ShapeCache.TryGetValue(meshName, out var cached))
            return cached;
        var names = new List<string>();
        foreach (var r in FaceExpressionEditor.PickRenderers(OwnerRenderers(), meshName))
        {
            Mesh mesh = r.sharedMesh;
            if (!mesh)
                continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                if (!names.Contains(name))
                    names.Add(name);
            }
        }
        var options = new GUIContent[names.Count];
        for (int i = 0; i < options.Length; i++)
            options[i] = new GUIContent(names[i]);
        cached = (names.ToArray(), options);
        ShapeCache[meshName] = cached;
        return cached;
    }

    private static Rect MeshPopup(Rect rect, SerializedProperty meshName)
    {
        if (!FaceExpressionEditor.Owner)
            return Field(rect, meshName);
        var (names, options) = Meshes();
        return Popup(rect, meshName, names, options);
    }

    private static Rect ShapePopup(Rect rect, SerializedProperty map, SerializedProperty target)
    {
        if (!FaceExpressionEditor.Owner)
            return Field(rect, target);
        var (names, options) = Shapes(map.FindPropertyRelative("meshName").stringValue);
        if (names.Length == 0)
            return Field(rect, target);
        return Popup(rect, target, names, options);
    }

    private static Rect Popup(Rect rect, SerializedProperty p, string[] names, GUIContent[] listOptions)
    {
        string current = p.stringValue;
        int index = System.Array.IndexOf(names, current);
        GUIContent[] options = listOptions;
        if (index < 0)
        {
            options = new GUIContent[names.Length + 1];
            options[0] = new GUIContent(current.Length == 0 ? "(비어 있음)" : $"{current} (목록에 없음)");
            System.Array.Copy(listOptions, 0, options, 1, listOptions.Length);
        }
        int offset = index < 0 ? 1 : 0;

        rect = Next(rect, Line);
        var label = new GUIContent(p.displayName);
        EditorGUI.BeginProperty(rect, label, p);
        int selected = index < 0 ? 0 : index;
        int chosen = EditorGUI.Popup(rect, label, selected, options);
        if (chosen != selected && chosen >= offset)
            p.stringValue = names[chosen - offset];
        EditorGUI.EndProperty();
        return rect;
    }

    private static Rect PoseRecord(Rect rect, SerializedProperty map)
    {
        if (IsScaleZero(map))
        {
            rect = Next(rect, HelpHeight);
            EditorGUI.HelpBox(EditorGUI.IndentedRect(rect), "scale이 (0,0,0)입니다. 값 1에서 뼈 크기가 0이 됩니다. 보통 (1,1,1)로 고치세요.", MessageType.Warning);
        }

        rect = Next(rect, Line);
        Rect line = EditorGUI.IndentedRect(rect);
        var button = new Rect(line.x, line.y, Mathf.Min(line.width, 150f), Line);
        var reasonRect = new Rect(button.xMax + 4f, line.y, Mathf.Max(0f, line.xMax - button.xMax - 4f), Line);

        string reason = SourceProblem(map, out Transform bone, out Transform source);
        using (new EditorGUI.DisabledScope(reason != null))
        {
            if (GUI.Button(button, "현재 포즈를 1로 기록"))
                Record(map, bone, source);
        }
        if (reason != null)
        {
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUI.LabelField(reasonRect, new GUIContent(reason, reason), EditorStyles.miniLabel);
            EditorGUI.indentLevel = indent;
        }
        return rect;
    }

    private static string SourceProblem(SerializedProperty map, out Transform bone, out Transform source)
    {
        source = null;
        bone = null;
        if (!FaceExpressionEditor.Owner)
            return "캐릭터의 FaceExpression 인스펙터에서만 기록할 수 있음";
        bone = FaceExpressionEditor.FindTransform(FaceExpressionEditor.Owner.GetComponentsInChildren<Transform>(true), map.FindPropertyRelative("target").stringValue);

        if (EditorApplication.isPlaying)
            return "플레이 중에는 기록할 수 없음";
        if (!bone)
            return "뼈를 찾을 수 없음(target 이름 확인)";
        Transform found = PrefabUtility.GetCorrespondingObjectFromOriginalSource(bone);
        if (!found || found == bone)
            return "모델 원본을 찾을 수 없음(프리팹 연결 끊김)";
        if (PrefabUtility.GetPrefabAssetType(found.gameObject) != PrefabAssetType.Model)
            return "원본이 모델(FBX)이 아님(모델에 없는 뼈)";
        source = found;
        return null;
    }

    private static void Record(SerializedProperty map, Transform bone, Transform source)
    {
        Vector3 euler = (Quaternion.Inverse(source.localRotation) * bone.localRotation).eulerAngles;
        map.FindPropertyRelative("rotation").vector3Value = new Vector3(Mathf.DeltaAngle(0f, euler.x), Mathf.DeltaAngle(0f, euler.y), Mathf.DeltaAngle(0f, euler.z));
        map.FindPropertyRelative("position").vector3Value = bone.localPosition - source.localPosition;
        Vector3 s = bone.localScale;
        Vector3 rest = source.localScale;
        if (rest.x == 0f || rest.y == 0f || rest.z == 0f)
            Debug.LogWarning($"[Expression] {source.name} 원본 scale에 0인 성분이 있어 그 축의 scale은 1로 기록합니다.");
        map.FindPropertyRelative("scale").vector3Value = new Vector3(Ratio(s.x, rest.x), Ratio(s.y, rest.y), Ratio(s.z, rest.z));
        map.serializedObject.ApplyModifiedProperties();

        Undo.RecordObject(bone, "현재 포즈를 1로 기록");
        bone.localRotation = source.localRotation;
        bone.localPosition = source.localPosition;
        bone.localScale = source.localScale;
        Undo.SetCurrentGroupName("현재 포즈를 1로 기록");
    }

    private static float Ratio(float value, float rest) => rest != 0f ? value / rest : 1f;
}
