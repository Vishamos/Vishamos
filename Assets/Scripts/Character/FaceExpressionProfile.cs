using System;
using System.Collections.Generic;
using UnityEngine;

// 표정 대응표 에셋. 여러 캐릭터가 한 에셋을 함께 쓰고 FaceExpression은 참조만 한다(명세 04 §1h).
// 오브젝트 참조를 넣지 않는다: 렌더러는 메시 이름, 뼈는 대상 이름으로 찾는다(§1h-2·1h-3).
[CreateAssetMenu(menuName = "Vishamos/Face Expression Profile", fileName = "FaceExpressionProfile")]
public class FaceExpressionProfile : ScriptableObject
{
    [Serializable]
    public class Mapping
    {
        public string target;               // 블렌드셰이프 또는 뼈 이름(명세 04 §1b-4)
        public EFaceBlendShape[] sources;   // 이 중 가장 큰 값을 쓴다
        [Range(0f, 1f)] public float inMin; // 이 값 이하 = 0
        [Range(0f, 1f)] public float inMax; // 이 값 이상 = 최대 (사람마다 1에 못 미침, Face §5)
        public FaceExpression.EOutputKind kind;

        [Header("BlendShape")]
        public string meshName;             // SkinnedMeshRenderer가 붙은 오브젝트 이름. 비우면 모든 렌더러(명세 04 §1h-2)
        [Range(0f, 100f)] public float maxWeight = 100f;

        [Header("Bone (값 1 포즈, 쉬는 포즈 대비)")]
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

    [SerializeField] private List<Mapping> mappings = DefaultMappings();

    [Header("입 모음")]
    [SerializeField] [Range(0f, 1f)] private float jawMin = 0.05f;
    [SerializeField] [Range(0f, 1f)] private float jawMax = 0.5f;
    [SerializeField] private List<FaceExpression.Vowel> vowels = new()
    {
        new("A", "A"),
        new("I", "I"),
        new("U", "U"),
        new("E", "E"),
        new("O", "O"),
    };

    [Header("시간")]
    [SerializeField] [Range(0f, 0.2f)] private float smoothTime = 0.05f;

    public List<Mapping> Mappings => mappings;
    public List<FaceExpression.Vowel> Vowels => vowels;
    public float JawMin => jawMin;
    public float JawMax => jawMax;
    public float SmoothTime => smoothTime;

    private static List<Mapping> DefaultMappings()
    {
        var list = new List<Mapping>();
        for (int i = 0; i < (int)EFaceBlendShape.max; i++)
            list.Add(new Mapping(((EFaceBlendShape)i).ToString(), 0f, 1f, (EFaceBlendShape)i));
        return list;
    }
}
