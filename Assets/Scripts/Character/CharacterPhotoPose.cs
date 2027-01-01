using System;
using System.Collections.Generic;
using UnityEngine;

// 방송 중인 캐릭터의 한 순간(뼈 자세·블렌드셰이프·머티리얼·무기)을 기억해 촬영용 캐릭터에 넣는다. 명세 16 ph4·ph6·ph7. 방송 캐릭터는 읽기만 한다
public class CharacterPhotoPose : IDisposable
{
    private struct Node
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
        public bool active;
    }

    private class Part
    {
        public bool enabled;
        public bool isWeapon;
        public float[] weights;
        public Material[] materials; // 찍는 중에 캐릭터가 바뀌어도 남도록 복사해 둔다(ph9)
    }

    private static readonly int baseMapId = Shader.PropertyToID("_BaseMap");

    private readonly Dictionary<string, Node> nodes = new Dictionary<string, Node>();
    private readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();

    public CharacterPreset Preset { get; }
    public CharacterPreset.Outfit Outfit { get; }
    public WeaponData LeftWeapon { get; }
    public WeaponData RightWeapon { get; }
    public bool HasView { get; }
    public Vector3 ViewPosition { get; } // 캐릭터 루트 기준 방송 카메라 위치
    public float ViewPixels { get; } // 방송 화면에서 1m 앞 1m의 픽셀 수

    public CharacterPhotoPose(GameObject character, CharacterPreset preset, CharacterPreset.Outfit outfit, Camera view)
    {
        Preset = preset;
        Outfit = outfit;
        Transform root = character.transform;
        Transform leftHeld = null;
        Transform rightHeld = null;
        if (character.TryGetComponent(out WeaponSockets sockets))
        {
            LeftWeapon = sockets.GetData(WeaponData.EWeaponHand.left);
            RightWeapon = sockets.GetData(WeaponData.EWeaponHand.right);
            GameObject left = sockets.GetHeld(WeaponData.EWeaponHand.left);
            GameObject right = sockets.GetHeld(WeaponData.EWeaponHand.right);
            leftHeld = left ? left.transform : null;
            rightHeld = right ? right.transform : null;
        }

        foreach (KeyValuePair<string, Transform> pair in CollectPaths(root))
        {
            Transform t = pair.Value;
            nodes[pair.Key] = new Node { position = t.localPosition, rotation = t.localRotation, scale = t.localScale, active = t.gameObject.activeSelf };
            if (!TryGetMesh(t, out Renderer renderer))
                continue;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i])
                    materials[i] = new Material(materials[i]);
            parts[pair.Key] = new Part
            {
                enabled = renderer.enabled,
                isWeapon = leftHeld && t.IsChildOf(leftHeld) || rightHeld && t.IsChildOf(rightHeld),
                weights = GetWeights(renderer),
                materials = materials,
            };
        }

        if (!view)
            return;
        HasView = true;
        ViewPosition = Quaternion.Inverse(root.rotation) * (view.transform.position - root.position);
        ViewPixels = view.pixelHeight * view.projectionMatrix.m11 * 0.5f;
    }

    // 만든 머티리얼은 created에 넣는다. 없애는 것은 부르는 쪽
    public void Apply(Transform root, CharacterPreset.Outfit outfit, List<Material> created)
    {
        foreach (KeyValuePair<string, Transform> pair in CollectPaths(root))
        {
            Transform t = pair.Value;
            if (nodes.TryGetValue(pair.Key, out Node node))
            {
                t.localPosition = node.position;
                t.localRotation = node.rotation;
                t.localScale = node.scale;
                t.gameObject.SetActive(node.active);
            }
            if (!TryGetMesh(t, out Renderer renderer))
                continue;
            parts.TryGetValue(pair.Key, out Part part);
            if (part != null)
            {
                renderer.enabled = part.enabled;
                SetWeights(renderer, part.weights);
            }
            renderer.sharedMaterials = CreateMaterials(renderer.sharedMaterials, part, outfit == Outfit, created);
        }
    }

    // 다른 의상의 색은 머티리얼 원래 값이다(명세 11 k4). 눈 그림과 시선(_BaseMap)은 표정이라 모든 의상에 넣는다
    private static Material[] CreateMaterials(Material[] materials, Part part, bool sameOutfit, List<Material> created)
    {
        for (int i = 0; i < materials.Length; i++)
        {
            Material live = part != null && i < part.materials.Length ? part.materials[i] : null;
            Material source = live && (sameOutfit || part.isWeapon) ? live : materials[i];
            if (!source)
                continue;
            var material = new Material(source);
            created.Add(material);
            if (live && live != source && live.HasProperty(baseMapId) && material.HasProperty(baseMapId))
            {
                material.SetTexture(baseMapId, live.GetTexture(baseMapId));
                material.SetTextureOffset(baseMapId, live.GetTextureOffset(baseMapId));
            }
            materials[i] = material;
        }
        return materials;
    }

    public static bool TryGetMesh(Transform t, out Renderer renderer)
    {
        return t.TryGetComponent(out renderer) && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer);
    }

    private static float[] GetWeights(Renderer renderer)
    {
        if (!(renderer is SkinnedMeshRenderer skin) || !skin.sharedMesh)
            return null;
        var weights = new float[skin.sharedMesh.blendShapeCount];
        for (int i = 0; i < weights.Length; i++)
            weights[i] = skin.GetBlendShapeWeight(i);
        return weights;
    }

    private static void SetWeights(Renderer renderer, float[] weights)
    {
        if (weights == null || !(renderer is SkinnedMeshRenderer skin) || !skin.sharedMesh)
            return;
        int count = Mathf.Min(weights.Length, skin.sharedMesh.blendShapeCount);
        for (int i = 0; i < count; i++)
            skin.SetBlendShapeWeight(i, weights[i]);
    }

    // 루트는 넣지 않는다(ph6). 같은 부모 아래 같은 이름은 순서대로 #을 붙여 나눈다
    private static Dictionary<string, Transform> CollectPaths(Transform root)
    {
        var paths = new Dictionary<string, Transform>();
        Collect(root, "", paths);
        return paths;
    }

    private static void Collect(Transform parent, string parentPath, Dictionary<string, Transform> paths)
    {
        foreach (Transform child in parent)
        {
            string path = $"{parentPath}/{child.name}";
            while (paths.ContainsKey(path))
                path += "#";
            paths.Add(path, child);
            Collect(child, path, paths);
        }
    }

    public void Dispose()
    {
        foreach (Part part in parts.Values)
            foreach (Material material in part.materials)
                if (material)
                    UnityEngine.Object.Destroy(material);
        parts.Clear();
    }
}
