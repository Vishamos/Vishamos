using System;
using System.Collections.Generic;
using UnityEngine;

// Face 블렌드셰이프(ARKit 52개)를 모델 블렌드셰이프나 뼈로 옮긴다. 대응표 한 줄 = 출력 하나(명세 04 §1b).
// 대응표·모음 표·시간 값은 FaceExpressionProfile 에셋에 있다(명세 04 §1h). 이 컴포넌트는 참조만 한다.
// 모델에 없는 이름은 건너뛴다(시작할 때 경고 한 줄). 추적이 끊기면 잠시 유지 후 무표정으로(머리와 같은 규칙, 명세 02 m11).
// 입 모음: uLipSync 음소 비율 × uLipSync 음량 × Face jawOpen(보정 후). 모양은 소리, 벌림은 얼굴.
//          lipSync를 비우면 Face만으로 첫 모음(A)에 jawOpen을 건다.
public class FaceExpression : MonoBehaviour
{
    public enum EOutputKind
    {
        BlendShape,
        Bone,
    }

    // 옛 프리팹 데이터 읽기용(명세 04 §1h-8). 실행에는 쓰지 않는다
    [Serializable]
    public class Mapping
    {
        public string target;
        public EFaceBlendShape[] sources;
        [Range(0f, 1f)] public float inMin;
        [Range(0f, 1f)] public float inMax;
        public EOutputKind kind;

        [Header("BlendShape")]
        public SkinnedMeshRenderer renderer;
        [Range(0f, 100f)] public float maxWeight = 100f;

        [Header("Bone (값 1 포즈, 쉬는 포즈 대비)")]
        public Transform bone;
        public Vector3 rotation;
        public Vector3 position;
        public Vector3 scale = Vector3.one;
    }

    [Serializable]
    public class Vowel
    {
        public string phoneme; // uLipSync 프로필의 음소 이름
        public string target;
        [Range(0f, 100f)] public float maxWeight = 100f;

        public Vowel(string phoneme, string target)
        {
            this.phoneme = phoneme;
            this.target = target;
        }
    }

    [SerializeField] private FaceExpressionProfile profile;
    [SerializeField] private uLipSync.uLipSync lipSync;

    // 옛 직렬화 필드: 프로필로 내보내기(명세 04 §1h-8)에만 쓴다. 옮기기를 확인한 뒤 지운다
    [HideInInspector] [SerializeField] private List<Mapping> mappings = new();
    [HideInInspector] [SerializeField] private float jawMin = 0.05f;
    [HideInInspector] [SerializeField] private float jawMax = 0.5f;
    [HideInInspector] [SerializeField] private List<Vowel> vowels = new();
    [HideInInspector] [SerializeField] private float smoothTime = 0.05f;

    private struct Slot
    {
        public SkinnedMeshRenderer Renderer;
        public int Index;
        public int Channel; // 0..rows-1 = 표정, 그 뒤 = 모음
    }

    private struct BoneSlot
    {
        public Transform Bone;
        public Quaternion RestRotation;
        public Vector3 RestPosition;
        public Vector3 RestScale;
        public int Channel;
    }

    private Slot[] slots;
    private BoneSlot[] boneSlots;
    private float[] current; // 표정 = w(0∼1), 모음 = 가중치(0∼maxWeight)
    private FaceLostFade lostFade;
    private List<FaceExpressionProfile.Mapping> rows;
    private List<FaceExpression.Vowel> vowelRows;

    private void Start()
    {
        lostFade = FaceLostFade.Find(this);
        if (!profile || profile.Mappings.Count == 0)
        {
            Debug.LogWarning("[Expression] 표정 프로필이 비어 있어 표정·모음을 적용하지 않습니다. FaceExpression에 프로필 에셋을 지정하세요.");
            return;
        }
        rows = profile.Mappings;
        vowelRows = profile.Vowels;

        var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var transforms = GetComponentsInChildren<Transform>(true);
        HashSet<Transform> humanBones = HumanBones();
        var found = new List<Slot>();
        var foundBones = new List<BoneSlot>();
        var missing = new List<string>();
        var humanoid = new List<string>();
        var duplicate = new List<string>();
        var usedShapes = new HashSet<(SkinnedMeshRenderer, int)>();
        var usedBones = new HashSet<Transform>();

        for (int m = 0; m < rows.Count; m++)
        {
            FaceExpressionProfile.Mapping map = rows[m];
            if (map.kind == EOutputKind.BlendShape)
            {
                int before = found.Count;
                string label = string.IsNullOrEmpty(map.meshName) ? map.target : $"{map.meshName}/{map.target}";
                FindSlots(PickRenderers(renderers, map.meshName), map.target, label, m, found, missing);
                bool dup = false;
                for (int i = before; i < found.Count; i++)
                    dup |= !usedShapes.Add((found[i].Renderer, found[i].Index));
                if (dup)
                    duplicate.Add(map.target);
                continue;
            }

            Transform bone = FindBone(transforms, map.target);
            if (!bone)
            {
                missing.Add(map.target);
                continue;
            }
            if (humanBones.Contains(bone))
            {
                humanoid.Add(bone.name);
                continue;
            }
            if (!usedBones.Add(bone))
                duplicate.Add(bone.name);
            foundBones.Add(new BoneSlot
            {
                Bone = bone,
                RestRotation = bone.localRotation,
                RestPosition = bone.localPosition,
                RestScale = bone.localScale,
                Channel = m,
            });
        }
        for (int v = 0; v < vowelRows.Count; v++)
        {
            int before = found.Count;
            FindSlots(renderers, vowelRows[v].target, vowelRows[v].target, rows.Count + v, found, missing);
            bool dup = false;
            for (int i = before; i < found.Count; i++)
                dup |= !usedShapes.Add((found[i].Renderer, found[i].Index));
            if (dup)
                duplicate.Add(vowelRows[v].target);
        }
        slots = found.ToArray();
        boneSlots = foundBones.ToArray();
        current = new float[rows.Count + vowelRows.Count];

        if (missing.Count > 0)
            Debug.LogWarning($"[Expression] 모델에 없는 대상 {missing.Count}개(건너뜀): {string.Join(", ", missing)}");
        if (humanoid.Count > 0)
            Debug.LogWarning($"[Expression] Humanoid에 매핑된 뼈를 쓰는 Bone 줄 {humanoid.Count}개(건너뜀, 매핑 안 된 뼈로 바꾸세요): {string.Join(", ", humanoid)}");
        if (duplicate.Count > 0)
            Debug.LogWarning($"[Expression] 같은 대상을 쓰는 줄 {duplicate.Count}개(나중 줄이 덮어씀): {string.Join(", ", duplicate)}");
    }

    private HashSet<Transform> HumanBones()
    {
        var set = new HashSet<Transform>();
        Animator animator = GetComponentInParent<Animator>();
        if (!animator)
            animator = GetComponentInChildren<Animator>(true);
        if (!animator || !animator.isHuman)
            return set;
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            Transform t = animator.GetBoneTransform((HumanBodyBones)i);
            if (t)
                set.Add(t);
        }
        return set;
    }

    private static Transform FindBone(Transform[] transforms, string name)
    {
        foreach (var t in transforms)
        {
            if (t.name == name)
                return t;
        }
        return null;
    }

    // 메시 이름이 비면 전체, 적으면 그 이름의 렌더러들(명세 04 §1h-2)
    private static SkinnedMeshRenderer[] PickRenderers(SkinnedMeshRenderer[] renderers, string meshName)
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

    private static void FindSlots(SkinnedMeshRenderer[] renderers, string target, string label, int channel, List<Slot> found, List<string> missing)
    {
        int before = found.Count;
        foreach (var r in renderers)
        {
            Mesh mesh = r.sharedMesh;
            if (!mesh)
                continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                if (name == target || name.EndsWith("." + target))
                    found.Add(new Slot { Renderer = r, Index = i, Channel = channel });
            }
        }
        if (found.Count == before)
            missing.Add(label);
    }

    private void LateUpdate()
    {
        FaceReceiveManager face = FaceReceiveManager.Instance;
        if (slots == null || !face || face.State == EReceiveState.None)
            return;

        float keep = 1f - lostFade.Return;
        float smooth = profile.SmoothTime;
        float lerp = smooth > 0f ? 1f - Mathf.Exp(-Time.deltaTime / smooth) : 1f;
        float[] shapes = face.Frame.BlendShapes;

        for (int m = 0; m < rows.Count; m++)
        {
            FaceExpressionProfile.Mapping map = rows[m];
            float v = 0f;
            foreach (var s in map.sources)
                v = Mathf.Max(v, shapes[(int)s]);
            float target = Mathf.InverseLerp(map.inMin, map.inMax, v) * keep;
            current[m] = Mathf.Lerp(current[m], target, lerp);
        }

        float open = Mathf.InverseLerp(profile.JawMin, profile.JawMax, shapes[(int)EFaceBlendShape.jawOpen]) * keep;
        var ratios = lipSync ? lipSync.result.phonemeRatios : null;
        float volume = lipSync ? lipSync.result.volume : 1f;
        for (int v = 0; v < vowelRows.Count; v++)
        {
            float ratio;
            if (ratios == null)
                ratio = v == 0 ? 1f : 0f;
            else if (!ratios.TryGetValue(vowelRows[v].phoneme, out ratio))
                ratio = 0f;
            int c = rows.Count + v;
            current[c] = Mathf.Lerp(current[c], ratio * volume * open * vowelRows[v].maxWeight, lerp);
        }

        foreach (var slot in slots)
        {
            float weight = slot.Channel < rows.Count
                ? current[slot.Channel] * rows[slot.Channel].maxWeight
                : current[slot.Channel];
            slot.Renderer.SetBlendShapeWeight(slot.Index, weight);
        }

        foreach (var b in boneSlots)
        {
            FaceExpressionProfile.Mapping map = rows[b.Channel];
            float w = current[b.Channel];
            b.Bone.localRotation = b.RestRotation * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(map.rotation), w);
            b.Bone.localPosition = b.RestPosition + map.position * w;
            b.Bone.localScale = Vector3.Lerp(b.RestScale, Vector3.Scale(b.RestScale, map.scale), w);
        }
    }
}
