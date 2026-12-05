using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 자동 찾기 버튼(명세 04 §1b-5). 같은 대상 판정은 실행 쪽 이름 찾기(§1b-4)와 같은 규칙.
[CustomEditor(typeof(FaceExpression))]
public class FaceExpressionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (GUILayout.Button("자동 찾기 (ARKit 52개)"))
            AutoFind();
        DrawDefaultInspector();
    }

    private void AutoFind()
    {
        var owner = (FaceExpression)target;
        var renderers = owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var transforms = owner.GetComponentsInChildren<Transform>(true);
        serializedObject.Update();
        SerializedProperty mappings = serializedObject.FindProperty("mappings");

        var usedShapes = new HashSet<(SkinnedMeshRenderer, int)>();
        var usedBones = new HashSet<Transform>();
        for (int m = 0; m < mappings.arraySize; m++)
        {
            SerializedProperty map = mappings.GetArrayElementAtIndex(m);
            string name = map.FindPropertyRelative("target").stringValue;
            if (map.FindPropertyRelative("kind").enumValueIndex == (int)FaceExpression.EOutputKind.Bone)
            {
                var bone = map.FindPropertyRelative("bone").objectReferenceValue as Transform;
                usedBones.Add(bone ? bone : FindTransform(transforms, name));
                continue;
            }
            var renderer = map.FindPropertyRelative("renderer").objectReferenceValue as SkinnedMeshRenderer;
            foreach (var shape in FindShapes(renderer ? new[] { renderer } : renderers, name))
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
                    if (!usedShapes.Add((renderer, index)))
                        continue;
                    Add(mappings, source, FaceExpression.EOutputKind.BlendShape, renderer.sharedMesh.GetBlendShapeName(index), renderer, null);
                    added++;
                }
                continue;
            }
            Transform bone = FindTransform(transforms, name);
            if (bone && usedBones.Add(bone))
            {
                removed += RemoveUnfoundShapeRows(mappings, renderers, name);
                Add(mappings, source, FaceExpression.EOutputKind.Bone, name, null, bone);
                added++;
            }
        }

        serializedObject.ApplyModifiedProperties();
        Undo.SetCurrentGroupName("표정 대응표 자동 찾기");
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
            var renderer = map.FindPropertyRelative("renderer").objectReferenceValue as SkinnedMeshRenderer;
            if (FindShapes(renderer ? new[] { renderer } : renderers, name).Count > 0)
                continue;
            mappings.DeleteArrayElementAtIndex(m);
            removed++;
        }
        return removed;
    }

    private static void Add(SerializedProperty mappings, EFaceBlendShape source, FaceExpression.EOutputKind kind, string name, SkinnedMeshRenderer renderer, Transform bone)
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
        map.FindPropertyRelative("renderer").objectReferenceValue = renderer;
        map.FindPropertyRelative("maxWeight").floatValue = 100f;
        map.FindPropertyRelative("bone").objectReferenceValue = bone;
        map.FindPropertyRelative("rotation").vector3Value = Vector3.zero;
        map.FindPropertyRelative("position").vector3Value = Vector3.zero;
        map.FindPropertyRelative("scale").vector3Value = Vector3.one;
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
