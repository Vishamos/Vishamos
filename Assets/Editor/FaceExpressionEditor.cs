using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 프로필 참조 칸과 그 아래 프로필 내용 편집, 자동 찾기(명세 04 §1b-5).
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
                EditorGUILayout.HelpBox("표정 프로필이 비어 있습니다. 비어 있으면 표정·모음이 적용되지 않습니다. 프로필 에셋을 지정하세요(만들기: Create > Vishamos > Face Expression Profile).", MessageType.Warning);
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
