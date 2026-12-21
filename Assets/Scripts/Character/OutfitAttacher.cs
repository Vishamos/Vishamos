using System.Collections.Generic;
using SPCR;
using UnityEngine;

// 기본 모델에 의상의 옷 프리팹을 붙이고 몸 숨김 마스크를 넣는다. 명세 08 c6c·c6d·c6e, 03 2d.
// CharacterManager가 꺼 둔 부모 아래에서(컴포넌트가 초기화되기 전에) 부른다.
public static class OutfitAttacher
{
    private const string ToonShaderName = "Vishamos/Toon";
    private static readonly int hideMaskId = Shader.PropertyToID("_HideMask");
    private static readonly string[] restPoseBones = { "Hips", "Head" };

    // 마스크를 넣으며 만든 머티리얼 인스턴스 → 원래 에셋(명세 11 k10·k16에서 씀). 마스크가 없으면 빈 사전
    public static Dictionary<Material, Material> Attach(GameObject model, string presetId, CharacterPreset.Outfit outfit, float restPoseTolerance)
    {
        var instances = new Dictionary<Material, Material>();
        Renderer[] bodyRenderers = model.GetComponentsInChildren<Renderer>(true); // 옷·무기 제외(c6e)
        string label = $"{presetId}/{outfit.Id}";
        if (outfit.Clothes)
            AttachClothes(model.transform, outfit.Clothes, label, restPoseTolerance);
        if (outfit.HideMask)
            ApplyHideMask(bodyRenderers, outfit.HideMask, instances);
        return instances;
    }

    private static void AttachClothes(Transform root, GameObject prefab, string label, float restPoseTolerance)
    {
        var bones = new Dictionary<string, Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && !bones.ContainsKey(t.name))
                bones.Add(t.name, t);

        // ①
        Transform clothes = Object.Instantiate(prefab, root).transform;
        clothes.localPosition = Vector3.zero;
        clothes.localRotation = Quaternion.identity;

        var duplicates = new HashSet<Transform>();
        var tops = new List<Transform>();
        var moves = new List<Transform>();
        Collect(clothes, false, bones, duplicates, tops, moves);

        WarnRestPose(root, duplicates, bones, label, restPoseTolerance);

        SkinnedMeshRenderer[] skins = clothes.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        SPCRJointDynamicsController[] physics = clothes.GetComponentsInChildren<SPCRJointDynamicsController>(true);
        WarnUnmovedBones(clothes, skins, duplicates, moves, label);

        // ②: 의상 전용 뼈는 부모가 중복 뼈이므로 같은 이름의 기본 모델 뼈 아래로
        foreach (Transform bone in moves)
            bone.SetParent(bones[bone.parent.name], false);

        // ③
        int missing = 0;
        foreach (SkinnedMeshRenderer skin in skins)
        {
            Transform[] list = skin.bones;
            for (int i = 0; i < list.Length; i++)
            {
                if (!list[i])
                    missing++;
                list[i] = Remap(list[i], duplicates, bones);
            }
            skin.bones = list;
            skin.rootBone = Remap(skin.rootBone, duplicates, bones);
        }
        if (missing > 0)
            Debug.LogWarning($"[캐릭터] {label}: 옷 메시의 뼈 {missing}개를 찾지 못함(첫 이름: 빈 칸). 옷 FBX를 기본 모델과 같은 아마추어에서 다시 내보내세요.");

        // ④
        foreach (SPCRJointDynamicsController controller in physics)
            RemapPhysics(controller, duplicates, bones, label);

        // ⑤
        foreach (Animator animator in clothes.GetComponentsInChildren<Animator>(true))
            Object.DestroyImmediate(animator);
        foreach (Transform top in tops)
            Object.DestroyImmediate(top.gameObject);
    }

    // 기본 모델에 같은 이름이 있는 것은 중복 뼈(메시 오브젝트는 제외), 중복 뼈의 자식 중 이름이 없는 것은 의상 전용 뼈(옮길 것)
    private static void Collect(Transform parent, bool parentIsDuplicate, Dictionary<string, Transform> bones,
        HashSet<Transform> duplicates, List<Transform> tops, List<Transform> moves)
    {
        foreach (Transform child in parent)
        {
            if (bones.ContainsKey(child.name) && !child.GetComponent<Renderer>())
            {
                duplicates.Add(child);
                if (!parentIsDuplicate)
                    tops.Add(child);
                Collect(child, true, bones, duplicates, tops, moves);
            }
            else if (parentIsDuplicate)
                moves.Add(child);
            else
                Collect(child, false, bones, duplicates, tops, moves);
        }
    }

    private static Transform Remap(Transform t, HashSet<Transform> duplicates, Dictionary<string, Transform> bones)
    {
        return t && duplicates.Contains(t) ? bones[t.name] : t;
    }

    // ②: 옷 메시가 쓰는 의상 전용 뼈인데 부모가 기본 모델에 없는 뼈
    private static void WarnUnmovedBones(Transform clothes, SkinnedMeshRenderer[] skins, HashSet<Transform> duplicates, List<Transform> moves, string label)
    {
        var moved = new HashSet<Transform>(moves);
        var unmoved = new HashSet<Transform>();
        foreach (SkinnedMeshRenderer skin in skins)
            foreach (Transform bone in skin.bones)
            {
                if (!bone || duplicates.Contains(bone))
                    continue;
                Transform t = bone;
                while (t && t != clothes && !moved.Contains(t))
                    t = t.parent;
                if (t == clothes)
                    unmoved.Add(bone);
            }
        foreach (Transform bone in unmoved)
        {
            Debug.LogWarning($"[캐릭터] {label}: 의상 전용 뼈 {unmoved.Count}개의 부모 뼈가 기본 모델에 없어 옮기지 않음(첫 이름: {bone.name}). 옷 FBX의 뼈 부모를 기본 모델 뼈로 하세요.");
            return;
        }
    }

    // 명세 08 c6d: 붙이기는 그대로 한다
    private static void WarnRestPose(Transform root, HashSet<Transform> duplicates, Dictionary<string, Transform> bones, string label, float tolerance)
    {
        foreach (Transform dup in duplicates)
        {
            if (System.Array.IndexOf(restPoseBones, dup.name) < 0)
                continue;
            Vector3 body = root.InverseTransformPoint(bones[dup.name].position);
            Vector3 cloth = root.InverseTransformPoint(dup.position);
            if (Vector3.Distance(body, cloth) > tolerance)
            {
                Debug.LogWarning($"[캐릭터] {label}: 옷 뼈대 기준 자세가 다름");
                return;
            }
        }
    }

    // ④: 지울 중복 뼈를 가리키는 참조를 같은 이름의 기본 모델 뼈(또는 그 뼈의 같은 컴포넌트)로
    private static void RemapPhysics(SPCRJointDynamicsController controller, HashSet<Transform> duplicates, Dictionary<string, Transform> bones, string label)
    {
        controller._RootTransform = Remap(controller._RootTransform, duplicates, bones);
        for (int i = 0; i < controller._PlaneLimitterTbl.Length; i++)
            controller._PlaneLimitterTbl[i] = Remap(controller._PlaneLimitterTbl[i], duplicates, bones);
        int lost = RemapComponents(controller._ColliderTbl, duplicates, bones) + RemapComponents(controller._PointGrabberTbl, duplicates, bones);
        if (lost > 0)
            Debug.LogWarning($"[캐릭터] {label}: 본 피직스 {controller.name}의 콜라이더·그래버 {lost}개가 지울 중복 뼈에 있고 기본 모델 뼈에는 없어 빠짐. 옷 프리팹에서 의상 전용 뼈나 루트로 옮기세요.");
    }

    private static int RemapComponents<T>(T[] list, HashSet<Transform> duplicates, Dictionary<string, Transform> bones) where T : Component
    {
        int lost = 0;
        for (int i = 0; i < list.Length; i++)
        {
            if (!list[i] || !duplicates.Contains(list[i].transform))
                continue;
            list[i] = bones[list[i].name].GetComponent<T>();
            if (!list[i])
                lost++;
        }
        return lost;
    }

    // 명세 08 c6e: 기본 모델 Renderer의 툰 머티리얼 칸만. 숨기는 것은 _HideMaskOn을 켠 머티리얼뿐(05 8c)
    private static void ApplyHideMask(Renderer[] renderers, Texture mask, Dictionary<Material, Material> instances)
    {
        foreach (Renderer renderer in renderers)
        {
            Material[] shared = renderer.sharedMaterials;
            bool hasToon = false;
            foreach (Material material in shared)
                hasToon |= IsToon(material);
            if (!hasToon)
                continue;
            Material[] created = renderer.materials;
            for (int i = 0; i < created.Length; i++)
            {
                if (!created[i])
                    continue;
                instances[created[i]] = shared[i];
                if (IsToon(shared[i]))
                    created[i].SetTexture(hideMaskId, mask);
            }
        }
    }

    private static bool IsToon(Material material) => material && material.shader && material.shader.name == ToonShaderName;
}
