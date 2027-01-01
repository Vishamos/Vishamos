using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 그리기만 남긴 촬영용 캐릭터 하나. 명세 16 ph5·ph15·ph19
public class CharacterPhotoModel : IDisposable
{
    private const string ToonShaderName = "Vishamos/Toon";
    private const float OutlineMaxDistance = 10f; // VishaToon.shader의 OutlineMaxDistance와 같은 값

    private static readonly int outlineWidthId = Shader.PropertyToID("_OutlineWidth");
    private static readonly int rimPixelWidthId = Shader.PropertyToID("_RimPixelWidth");

    private readonly GameObject holder;
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<Material> materials = new List<Material>();

    public Vector3 Origin => holder.transform.position;

    public CharacterPhotoModel(CharacterPhotoPose pose, CharacterPreset.Outfit outfit, Vector3 origin, int layer)
    {
        holder = new GameObject("CharacterPhotoHolder");
        try
        {
            holder.SetActive(false);
            holder.transform.position = origin;
            Transform root = UnityEngine.Object.Instantiate(pose.Preset.Model, holder.transform).transform;
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            // 기준 자세 경고는 방송 캐릭터를 만들 때 이미 냈다
            materials.AddRange(OutfitAttacher.Attach(root.gameObject, pose.Preset.Id, outfit, float.PositiveInfinity).Keys);
            if (root.TryGetComponent(out WeaponSockets sockets))
            {
                AttachWeapon(sockets.GetSocket(WeaponData.EWeaponHand.left), pose.LeftWeapon);
                AttachWeapon(sockets.GetSocket(WeaponData.EWeaponHand.right), pose.RightWeapon);
            }
            Strip(root.gameObject);
            pose.Apply(root, outfit, materials);

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!CharacterPhotoPose.TryGetMesh(t, out Renderer renderer))
                    continue;
                t.gameObject.layer = layer;
                renderer.forceRenderingOff = true; // 찍는 동안만 푼다
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (renderer is SkinnedMeshRenderer skin)
                    skin.forceMatrixRecalculationPerRender = true;
                renderers.Add(renderer);
            }
            holder.SetActive(true);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    // 위치·회전·크기(왼손 반전 포함)는 자세를 넣을 때 방송 캐릭터의 값으로 들어간다
    private static void AttachWeapon(Transform socket, WeaponData data)
    {
        if (socket && data && data.Prefab)
            UnityEngine.Object.Instantiate(data.Prefab, socket, false);
    }

    // 켜기 전에 없애면 Awake·OnEnable·OnDestroy가 불리지 않는다
    private static void Strip(GameObject root)
    {
        var remaining = new List<Component>();
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
            if (c && !(c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer || c is LODGroup))
                remaining.Add(c);

        // 다른 컴포넌트가 필요로 하는 것은 그 컴포넌트를 없앤 뒤에 없앤다
        int before;
        do
        {
            before = remaining.Count;
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                if (remaining[i] && IsRequired(remaining[i], remaining))
                    continue;
                if (remaining[i])
                    UnityEngine.Object.DestroyImmediate(remaining[i]);
                remaining.RemoveAt(i);
            }
        } while (remaining.Count > 0 && remaining.Count < before);
        if (remaining.Count > 0)
            throw new CharacterPhotoException("동작 컴포넌트를 없애지 못함");
    }

    private static bool IsRequired(Component target, List<Component> others)
    {
        foreach (Component other in others)
        {
            if (!other || other == target || other.gameObject != target.gameObject)
                continue;
            // 엔진 컴포넌트끼리의 관계는 특성으로 알 수 없다
            if (target is Rigidbody && other is Joint || target is ParticleSystemRenderer && other is ParticleSystem)
                return true;
            foreach (RequireComponent r in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if (Matches(r.m_Type0, target) || Matches(r.m_Type1, target) || Matches(r.m_Type2, target))
                    return true;
        }
        return false;
    }

    private static bool Matches(Type type, Component target) => type != null && type.IsInstanceOfType(target);

    // 보이는 메시의 모든 점(Origin 기준)
    public List<Vector3> CollectPoints()
    {
        var points = new List<Vector3>();
        var vertices = new List<Vector3>();
        var baked = new Mesh();
        try
        {
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    if (!skin.sharedMesh)
                        continue;
                    skin.BakeMesh(baked, true);
                    mesh = baked;
                }
                else
                {
                    mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (!mesh)
                        continue;
                }

                if (mesh.isReadable)
                    mesh.GetVertices(vertices);
                else
                    GetCorners(mesh.bounds, vertices);
                Matrix4x4 matrix = renderer.transform.localToWorldMatrix;
                Vector3 origin = Origin;
                foreach (Vector3 v in vertices)
                    points.Add(matrix.MultiplyPoint3x4(v) - origin);
            }
        }
        finally
        {
            UnityEngine.Object.Destroy(baked);
        }
        return points;
    }

    private static void GetCorners(Bounds bounds, List<Vector3> into)
    {
        into.Clear();
        for (int i = 0; i < 8; i++)
            into.Add(bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
    }

    // 명세 16 ph15. 거리는 카메라에서 캐릭터 가운데까지, pixels는 1m 앞 1m의 픽셀 수
    public void MatchLineWidth(float viewDistance, float viewPixels, float photoDistance, float photoPixels)
    {
        float outline = Mathf.Min(viewDistance, OutlineMaxDistance) / Mathf.Min(photoDistance, OutlineMaxDistance);
        float rim = photoPixels / photoDistance / (viewPixels / viewDistance);
        foreach (Material material in materials)
        {
            if (!material || !material.shader || material.shader.name != ToonShaderName)
                continue;
            material.SetFloat(outlineWidthId, material.GetFloat(outlineWidthId) * outline);
            material.SetFloat(rimPixelWidthId, material.GetFloat(rimPixelWidthId) * rim);
        }
    }

    public void SetVisible(bool visible)
    {
        foreach (Renderer renderer in renderers)
            if (renderer)
                renderer.forceRenderingOff = !visible;
    }

    public void Dispose()
    {
        if (holder)
        {
            holder.SetActive(false);
            UnityEngine.Object.Destroy(holder);
        }
        foreach (Material material in materials)
            if (material)
                UnityEngine.Object.Destroy(material);
        materials.Clear();
    }
}

// Message는 로그와 컨트롤러로 나가는 고정 문구(명세 16 ph16)
public class CharacterPhotoException : Exception
{
    public CharacterPhotoException(string message) : base(message) { }
}
