using System;
using System.Collections.Generic;
using UnityEngine;

// Face 블렌드셰이프(ARKit 52개)를 모델 블렌드셰이프나 뼈로 옮긴다. 대응표 한 줄 = 출력 하나(명세 04 §1b).
// 기본값은 표준: ARKit 52개를 같은 이름의 블렌드셰이프에 1:1(범위 0∼1), 모음은 음소 이름과 같은 블렌드셰이프(명세 03 §3).
// 모델에 없는 이름은 건너뛴다(시작할 때 경고 한 줄). 추적이 끊기면 잠시 유지 후 무표정으로(머리와 같은 규칙, plan_review 3-5).
// 입 모음: uLipSync 음소 비율 × uLipSync 음량 × Face jawOpen(보정 후). 모양은 소리, 벌림은 얼굴.
//          lipSync를 비우면 Face만으로 첫 모음(A)에 jawOpen을 건다.
public class FaceExpression : MonoBehaviour
{
    public enum EOutputKind
    {
        BlendShape,
        Bone,
    }

    [Serializable]
    public class Mapping
    {
        public string target;               // 블렌드셰이프 또는 뼈 이름. 참조가 비면 이 이름으로 찾는다(명세 04 §1b-4)
        public EFaceBlendShape[] sources;   // 이 중 가장 큰 값을 쓴다
        [Range(0f, 1f)] public float inMin; // 이 값 이하 = 0
        [Range(0f, 1f)] public float inMax; // 이 값 이상 = 최대 (사람마다 1에 못 미침, Face §5)
        public EOutputKind kind;

        [Header("BlendShape")]
        public SkinnedMeshRenderer renderer;
        [Range(0f, 100f)] public float maxWeight = 100f;

        [Header("Bone (값 1 포즈, 쉬는 포즈 대비)")]
        public Transform bone;
        public Vector3 rotation;            // 로컬 오일러 각(도)
        public Vector3 position;            // 로컬 이동(m)
        public Vector3 scale = Vector3.one; // 크기 배율

        public Mapping()
        {
        }

        public Mapping(string target, float inMin, float inMax, params EFaceBlendShape[] sources)
        {
            this.target = target;
            this.sources = sources;
            this.inMin = inMin;
            this.inMax = inMax;
        }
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

    [SerializeField] private List<Mapping> mappings = DefaultMappings();

    [Header("입 모음")]
    [SerializeField] private uLipSync.uLipSync lipSync;
    [SerializeField] [Range(0f, 1f)] private float jawMin = 0.05f;
    [SerializeField] [Range(0f, 1f)] private float jawMax = 0.5f;
    [SerializeField] private List<Vowel> vowels = new()
    {
        new("A", "A"),
        new("I", "I"),
        new("U", "U"),
        new("E", "E"),
        new("O", "O"),
    };

    [Header("시간")]
    [SerializeField] [Range(0f, 0.2f)] private float smoothTime = 0.05f;
    [SerializeField] [Min(0f)] private float holdTime = 0.5f;
    [SerializeField] [Min(0.01f)] private float returnDuration = 0.5f;

    private struct Slot
    {
        public SkinnedMeshRenderer Renderer;
        public int Index;
        public int Channel; // 0..mappings-1 = 표정, 그 뒤 = 모음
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
    private float lostTime;
    private float returnWeight;

    private static List<Mapping> DefaultMappings()
    {
        var list = new List<Mapping>();
        for (int i = 0; i < (int)EFaceBlendShape.max; i++)
            list.Add(new Mapping(((EFaceBlendShape)i).ToString(), 0f, 1f, (EFaceBlendShape)i));
        return list;
    }

    private void Start()
    {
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

        for (int m = 0; m < mappings.Count; m++)
        {
            Mapping map = mappings[m];
            if (map.kind == EOutputKind.BlendShape)
            {
                int before = found.Count;
                FindSlots(map.renderer ? new[] { map.renderer } : renderers, map.target, m, found, missing);
                bool dup = false;
                for (int i = before; i < found.Count; i++)
                    dup |= !usedShapes.Add((found[i].Renderer, found[i].Index));
                if (dup)
                    duplicate.Add(map.target);
                continue;
            }

            Transform bone = map.bone ? map.bone : FindBone(transforms, map.target);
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
        for (int v = 0; v < vowels.Count; v++)
            FindSlots(renderers, vowels[v].target, mappings.Count + v, found, missing);
        slots = found.ToArray();
        boneSlots = foundBones.ToArray();
        current = new float[mappings.Count + vowels.Count];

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

    private static void FindSlots(SkinnedMeshRenderer[] renderers, string target, int channel, List<Slot> found, List<string> missing)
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
            missing.Add(target);
    }

    private void LateUpdate()
    {
        FaceReceiver face = FaceReceiver.Instance;
        if (slots == null || !face || face.State == EReceiveState.None)
            return;

        bool tracking = face.State == EReceiveState.Receiving && face.Frame.Tracking;
        if (tracking)
        {
            lostTime = 0f;
            returnWeight = Mathf.MoveTowards(returnWeight, 0f, Time.deltaTime / returnDuration);
        }
        else
        {
            lostTime += Time.deltaTime;
            if (lostTime > holdTime)
                returnWeight = Mathf.MoveTowards(returnWeight, 1f, Time.deltaTime / returnDuration);
        }

        float keep = 1f - Mathf.SmoothStep(0f, 1f, returnWeight);
        float lerp = smoothTime > 0f ? 1f - Mathf.Exp(-Time.deltaTime / smoothTime) : 1f;
        float[] shapes = face.Frame.BlendShapes;

        for (int m = 0; m < mappings.Count; m++)
        {
            Mapping map = mappings[m];
            float v = 0f;
            foreach (var s in map.sources)
                v = Mathf.Max(v, shapes[(int)s]);
            float target = Mathf.InverseLerp(map.inMin, map.inMax, v) * keep;
            current[m] = Mathf.Lerp(current[m], target, lerp);
        }

        float open = Mathf.InverseLerp(jawMin, jawMax, shapes[(int)EFaceBlendShape.jawOpen]) * keep;
        var ratios = lipSync ? lipSync.result.phonemeRatios : null;
        float volume = lipSync ? lipSync.result.volume : 1f;
        for (int v = 0; v < vowels.Count; v++)
        {
            float ratio;
            if (ratios == null)
                ratio = v == 0 ? 1f : 0f;
            else if (!ratios.TryGetValue(vowels[v].phoneme, out ratio))
                ratio = 0f;
            int c = mappings.Count + v;
            current[c] = Mathf.Lerp(current[c], ratio * volume * open * vowels[v].maxWeight, lerp);
        }

        foreach (var slot in slots)
        {
            float weight = slot.Channel < mappings.Count
                ? current[slot.Channel] * mappings[slot.Channel].maxWeight
                : current[slot.Channel];
            slot.Renderer.SetBlendShapeWeight(slot.Index, weight);
        }

        foreach (var b in boneSlots)
        {
            Mapping map = mappings[b.Channel];
            float w = current[b.Channel];
            b.Bone.localRotation = b.RestRotation * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(map.rotation), w);
            b.Bone.localPosition = b.RestPosition + map.position * w;
            b.Bone.localScale = Vector3.Lerp(b.RestScale, Vector3.Scale(b.RestScale, map.scale), w);
        }
    }
}
