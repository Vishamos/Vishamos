using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 명세 08 c19: 플레이 모드 진입 직전과 빌드 직전에 모든 CharacterPreset의 동작 이름(레이어·상태)을 다시 모아 바뀐 것만 저장한다.
public class MotionProfileCollector : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        CollectAll();
    }

    [InitializeOnLoadMethod]
    private static void Register()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                CollectAll();
        };
    }

    private static void CollectAll()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:CharacterPreset"))
        {
            var preset = AssetDatabase.LoadAssetAtPath<CharacterPreset>(AssetDatabase.GUIDToAssetPath(guid));
            if (preset)
                Collect(preset);
        }
    }

    private static void Collect(CharacterPreset preset)
    {
        var serialized = new SerializedObject(preset);
        SerializedProperty sets = serialized.FindProperty("collectedSets");
        int count = preset.WeaponCount;

        // animator를 지원하지 않으면 이름을 모으지 않는다(명세 10 w13)
        MotionProfile motion = preset.GetMotion(ECharacterMode.game);
        var wanted = new List<(string layer, string state)>[count];
        for (int i = 0; i < count; i++)
        {
            wanted[i] = new List<(string layer, string state)>();
            if (motion && preset.TryGetController(i, motion.Controller, out RuntimeAnimatorController controller))
                wanted[i] = Gather(controller);
        }

        if (!Differs(sets, wanted))
            return;

        sets.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            SerializedProperty names = sets.GetArrayElementAtIndex(i).FindPropertyRelative("names");
            names.arraySize = wanted[i].Count;
            for (int j = 0; j < wanted[i].Count; j++)
            {
                SerializedProperty entry = names.GetArrayElementAtIndex(j);
                entry.FindPropertyRelative("layer").stringValue = wanted[i][j].layer;
                entry.FindPropertyRelative("state").stringValue = wanted[i][j].state;
            }
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(preset);
        AssetDatabase.SaveAssetIfDirty(preset);
    }

    private static bool Differs(SerializedProperty sets, List<(string layer, string state)>[] wanted)
    {
        if (sets.arraySize != wanted.Length)
            return true;
        for (int i = 0; i < wanted.Length; i++)
        {
            SerializedProperty names = sets.GetArrayElementAtIndex(i).FindPropertyRelative("names");
            if (names.arraySize != wanted[i].Count)
                return true;
            for (int j = 0; j < wanted[i].Count; j++)
            {
                SerializedProperty entry = names.GetArrayElementAtIndex(j);
                if (entry.FindPropertyRelative("layer").stringValue != wanted[i][j].layer
                    || entry.FindPropertyRelative("state").stringValue != wanted[i][j].state)
                    return true;
            }
        }
        return false;
    }

    // Override Controller는 원본 Controller의 이름을 쓴다
    private static List<(string layer, string state)> Gather(RuntimeAnimatorController controller)
    {
        var result = new List<(string layer, string state)>();
        while (controller is AnimatorOverrideController overrideController)
            controller = overrideController.runtimeAnimatorController;
        if (controller is not AnimatorController source)
            return result;

        foreach (AnimatorControllerLayer layer in source.layers)
        {
            var seen = new HashSet<string>();
            GatherStates(layer.stateMachine, layer.name, seen, result);
        }
        return result;
    }

    private static void GatherStates(AnimatorStateMachine machine, string layer, HashSet<string> seen,
        List<(string layer, string state)> result)
    {
        if (!machine)
            return;
        foreach (ChildAnimatorState child in machine.states)
            if (seen.Add(child.state.name))
                result.Add((layer, child.state.name));
        foreach (ChildAnimatorStateMachine sub in machine.stateMachines)
            GatherStates(sub.stateMachine, layer, seen, result);
    }
}
