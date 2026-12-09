using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 프로필 참조 칸과 그 아래 프로필 내용 편집, 자동 찾기(명세 04 §1b-5), 프로필로 내보내기(§1h-8).
// 같은 대상 판정은 실행 쪽 이름 찾기(§1b-4)와 같은 규칙.
[CustomEditor(typeof(FaceExpression))]
public class FaceExpressionEditor : Editor
{
    // 인스펙터를 그리는 동안만 값이 있다. 드로어가 이 캐릭터의 렌더러·뼈로 목록을 만든다(명세 04 §1h-6)
    internal static FaceExpression Owner;

    private SerializedObject profileObject;

    private void OnDisable()
    {
        profileObject?.Dispose();
        profileObject = null;
    }

    public override void OnInspectorGUI()
    {
        Owner = (FaceExpression)target;
        FaceExpressionMappingDrawer.ClearCache();
        try
        {
            DrawDefaultInspector();
            var profile = serializedObject.FindProperty("profile").objectReferenceValue as FaceExpressionProfile;
            if (!profile)
            {
                EditorGUILayout.HelpBox("표정 프로필이 비어 있습니다. 비어 있으면 표정·모음이 적용되지 않습니다. 컨텍스트 메뉴 '프로필로 내보내기'나 프로필 에셋을 지정하세요.", MessageType.Warning);
                return;
            }
            if (profileObject == null || profileObject.targetObject != profile)
            {
                profileObject?.Dispose();
                profileObject = new SerializedObject(profile);
            }
            if (GUILayout.Button("자동 찾기 (ARKit 52개)"))
                AutoFind(profileObject);
            profileObject.Update();
            DrawPropertiesExcluding(profileObject, "m_Script");
            profileObject.ApplyModifiedProperties();
        }
        finally
        {
            Owner = null;
        }
    }

    [MenuItem("CONTEXT/FaceExpression/프로필로 내보내기")]
    private static void ExportProfile(MenuCommand command)
    {
        var owner = (FaceExpression)command.context;
        string path = EditorUtility.SaveFilePanelInProject("표정 프로필로 내보내기", "FaceExpressionProfile", "asset", "저장 위치를 고르세요.");
        if (string.IsNullOrEmpty(path))
            return;

        var profile = CreateInstance<FaceExpressionProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var source = new SerializedObject(owner);
        var dest = new SerializedObject(profile);
        SerializedProperty from = source.FindProperty("mappings");
        SerializedProperty to = dest.FindProperty("mappings");
        to.arraySize = from.arraySize;
        for (int m = 0; m < from.arraySize; m++)
            CopyRow(from.GetArrayElementAtIndex(m), to.GetArrayElementAtIndex(m));

        from = source.FindProperty("vowels");
        to = dest.FindProperty("vowels");
        to.arraySize = from.arraySize;
        for (int v = 0; v < from.arraySize; v++)
        {
            SerializedProperty a = from.GetArrayElementAtIndex(v);
            SerializedProperty b = to.GetArrayElementAtIndex(v);
            b.FindPropertyRelative("phoneme").stringValue = a.FindPropertyRelative("phoneme").stringValue;
            b.FindPropertyRelative("target").stringValue = a.FindPropertyRelative("target").stringValue;
            b.FindPropertyRelative("maxWeight").floatValue = a.FindPropertyRelative("maxWeight").floatValue;
        }
        dest.FindProperty("jawMin").floatValue = source.FindProperty("jawMin").floatValue;
        dest.FindProperty("jawMax").floatValue = source.FindProperty("jawMax").floatValue;
        dest.FindProperty("smoothTime").floatValue = source.FindProperty("smoothTime").floatValue;
        dest.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(owner, "표정 프로필 지정");
        source.FindProperty("profile").objectReferenceValue = profile;
        source.ApplyModifiedProperties();
        Debug.Log($"[Expression] 프로필로 내보냄: {path} (대응표 {dest.FindProperty("mappings").arraySize}줄)");
    }

    private static void CopyRow(SerializedProperty a, SerializedProperty b)
    {
        string target = a.FindPropertyRelative("target").stringValue;
        var renderer = a.FindPropertyRelative("renderer").objectReferenceValue as SkinnedMeshRenderer;
        var bone = a.FindPropertyRelative("bone").objectReferenceValue as Transform;
        bool isBone = a.FindPropertyRelative("kind").enumValueIndex == (int)FaceExpression.EOutputKind.Bone;
        // BlendShape 줄에 남은 옛 뼈 참조는 쓰지 않는 값이라 무시한다
        if (isBone && bone && bone.name != target)
        {
            Debug.Log($"[Expression] 내보내기: 대상 이름 '{target}'을 뼈 이름 '{bone.name}'으로 바꿈");
            target = bone.name;
        }
        b.FindPropertyRelative("target").stringValue = target;
        SerializedProperty fromSources = a.FindPropertyRelative("sources");
        SerializedProperty toSources = b.FindPropertyRelative("sources");
        toSources.arraySize = fromSources.arraySize;
        for (int i = 0; i < fromSources.arraySize; i++)
            toSources.GetArrayElementAtIndex(i).intValue = fromSources.GetArrayElementAtIndex(i).intValue;
        b.FindPropertyRelative("inMin").floatValue = a.FindPropertyRelative("inMin").floatValue;
        b.FindPropertyRelative("inMax").floatValue = a.FindPropertyRelative("inMax").floatValue;
        b.FindPropertyRelative("kind").enumValueIndex = a.FindPropertyRelative("kind").enumValueIndex;
        b.FindPropertyRelative("meshName").stringValue = !isBone && renderer ? renderer.name : "";
        b.FindPropertyRelative("maxWeight").floatValue = a.FindPropertyRelative("maxWeight").floatValue;
        b.FindPropertyRelative("rotation").vector3Value = a.FindPropertyRelative("rotation").vector3Value;
        b.FindPropertyRelative("position").vector3Value = a.FindPropertyRelative("position").vector3Value;
        b.FindPropertyRelative("scale").vector3Value = a.FindPropertyRelative("scale").vector3Value;
    }

    private void AutoFind(SerializedObject profileObject)
    {
        var owner = (FaceExpression)target;
        var renderers = owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var transforms = owner.GetComponentsInChildren<Transform>(true);
        profileObject.Update();
        SerializedProperty mappings = profileObject.FindProperty("mappings");

        var usedShapes = new HashSet<(SkinnedMeshRenderer, int)>();
        var usedBones = new HashSet<Transform>();
        for (int m = 0; m < mappings.arraySize; m++)
        {
            SerializedProperty map = mappings.GetArrayElementAtIndex(m);
            string name = map.FindPropertyRelative("target").stringValue;
            if (map.FindPropertyRelative("kind").enumValueIndex == (int)FaceExpression.EOutputKind.Bone)
            {
                usedBones.Add(FindTransform(transforms, name));
                continue;
            }
            foreach (var shape in FindShapes(PickRenderers(renderers, map.FindPropertyRelative("meshName").stringValue), name))
                usedShapes.Add(shape);
        }

        int added = 0;
        int removed = 0;
        for (int i = 0; i < (int)EFaceBlendShape.max; i++)
        {
            var source = (EFaceBlendShape)i;
            string name = source.ToString();
            var shapes = FindShapes(renderers, name);
            if (shapes.Count > 0)
            {
                foreach (var (renderer, index) in shapes)
                {
                    if (usedShapes.Contains((renderer, index)))
                        continue;
                    string shapeName = renderer.sharedMesh.GetBlendShapeName(index);
                    Add(mappings, source, FaceExpression.EOutputKind.BlendShape, shapeName, renderer.name);
                    foreach (var shape in FindShapes(PickRenderers(renderers, renderer.name), shapeName))
                        usedShapes.Add(shape);
                    added++;
                }
                continue;
            }
            Transform bone = FindTransform(transforms, name);
            if (bone && usedBones.Add(bone))
            {
                removed += RemoveUnfoundShapeRows(mappings, renderers, name);
                Add(mappings, source, FaceExpression.EOutputKind.Bone, name, "");
                added++;
            }
        }

        profileObject.ApplyModifiedProperties();
        Debug.Log($"[Expression] 자동 찾기: 추가 {added}개, 뼈 줄로 바꾼 BlendShape 줄 {removed}개 삭제");
    }

    // 뼈 줄로 대신하는 이름의 BlendShape 줄은 모델에 없는 대상이라 실행 때 경고만 낸다(명세 04 §1b-5)
    private static int RemoveUnfoundShapeRows(SerializedProperty mappings, SkinnedMeshRenderer[] renderers, string name)
    {
        int removed = 0;
        for (int m = mappings.arraySize - 1; m >= 0; m--)
        {
            SerializedProperty map = mappings.GetArrayElementAtIndex(m);
            if (map.FindPropertyRelative("kind").enumValueIndex != (int)FaceExpression.EOutputKind.BlendShape
                || map.FindPropertyRelative("target").stringValue != name)
                continue;
            if (FindShapes(PickRenderers(renderers, map.FindPropertyRelative("meshName").stringValue), name).Count > 0)
                continue;
            mappings.DeleteArrayElementAtIndex(m);
            removed++;
        }
        return removed;
    }

    private static void Add(SerializedProperty mappings, EFaceBlendShape source, FaceExpression.EOutputKind kind, string name, string meshName)
    {
        int n = mappings.arraySize;
        mappings.arraySize = n + 1;
        SerializedProperty map = mappings.GetArrayElementAtIndex(n);
        map.FindPropertyRelative("target").stringValue = name;
        SerializedProperty sources = map.FindPropertyRelative("sources");
        sources.arraySize = 1;
        sources.GetArrayElementAtIndex(0).intValue = (int)source;
        map.FindPropertyRelative("inMin").floatValue = 0f;
        map.FindPropertyRelative("inMax").floatValue = 1f;
        map.FindPropertyRelative("kind").enumValueIndex = (int)kind;
        map.FindPropertyRelative("meshName").stringValue = meshName;
        map.FindPropertyRelative("maxWeight").floatValue = 100f;
        map.FindPropertyRelative("rotation").vector3Value = Vector3.zero;
        map.FindPropertyRelative("position").vector3Value = Vector3.zero;
        map.FindPropertyRelative("scale").vector3Value = Vector3.one;
    }

    internal static SkinnedMeshRenderer[] PickRenderers(SkinnedMeshRenderer[] renderers, string meshName)
    {
        if (string.IsNullOrEmpty(meshName))
            return renderers;
        var picked = new List<SkinnedMeshRenderer>();
        foreach (var r in renderers)
        {
            if (r.name == meshName)
                picked.Add(r);
        }
        return picked.ToArray();
    }

    private static List<(SkinnedMeshRenderer, int)> FindShapes(SkinnedMeshRenderer[] renderers, string target)
    {
        var found = new List<(SkinnedMeshRenderer, int)>();
        foreach (var r in renderers)
        {
            Mesh mesh = r.sharedMesh;
            if (!mesh)
                continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                if (name == target || name.EndsWith("." + target))
                    found.Add((r, i));
            }
        }
        return found;
    }

    internal static Transform FindTransform(Transform[] transforms, string name)
    {
        foreach (var t in transforms)
        {
            if (t.name == name)
                return t;
        }
        return null;
    }
}
