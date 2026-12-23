using System.Collections.Generic;
using UnityEngine;

// 공간 프리팹 루트에 붙인다. 명세 09 s7: 그 공간의 캐릭터 기준점. 비우면 SpaceManager의 기본 기준점을 쓴다.
// 명세 09 f3: 그림을 바꿀 수 있는 면 목록. 공간 밖 씬 오브젝트를 참조하지 않는다(s2a).
public class SpaceRoot : MonoBehaviour
{
    // 명세 09 f3: left·right는 화면에서 본 방향
    public enum EFace { Back, Floor, Ceiling, Left, Right }

    // 명세 09 s11·f3: 컨트롤러에 보내는 면 id와 순서. EFace 순서와 같다
    public static readonly string[] FaceIds = { "back", "floor", "ceiling", "left", "right" };

    [System.Serializable]
    public class Face
    {
        [Tooltip("어느 면인지(Left·Right는 화면에서 본 방향)")]
        [SerializeField] private EFace face;
        [Tooltip("그 면의 Plane")]
        [SerializeField] private Renderer target;
        [Tooltip("그림을 입힐 때 쓰는 머티리얼")]
        [SerializeField] private Material imageMaterial;

        private bool KnownFace => (int)face >= 0 && (int)face < FaceIds.Length;

        public string Id => KnownFace ? FaceIds[(int)face] : null;
        public Renderer Target => target;
        public Material ImageMaterial => imageMaterial;
        public bool IsValid => KnownFace && target && imageMaterial;
    }

    // 명세 09 i8: 공간에 고정된 상호작용 오브젝트
    [System.Serializable]
    public class Interactable
    {
        [Tooltip("컨트롤러에는 앞에 @를 붙여 나간다. 영문·숫자·_·-, 1∼32자")]
        [SerializeField] private string id;
        [Tooltip("상호작용 컴포넌트(SpaceChair 등)가 붙은 이 프리팹 안의 오브젝트")]
        [SerializeField] private GameObject target;

        public string Id => id;
        public GameObject Target => target;
    }

    // 명세 09 s17a
    [System.Serializable]
    public class Lighting
    {
        [Tooltip("켜면 이 공간에 있는 동안 씬의 메인 조명과 환경광을 아래 값으로 바꾼다")]
        [SerializeField] private bool enabled;
        [SerializeField] private Color color = new Color(0.65f, 0.75f, 1f);
        [Min(0f)]
        [SerializeField] private float intensity = 0.6f;
        [Tooltip("Directional Light의 Transform Rotation과 같은 값")]
        [SerializeField] private Vector3 rotation = new Vector3(50f, -240f, 0f);
        [ColorUsage(false, true)]
        [SerializeField] private Color ambientColor = new Color(0.12f, 0.16f, 0.28f);

        public bool Enabled => enabled;
        public Color Color => color;
        public float Intensity => intensity;
        public Quaternion Rotation => Quaternion.Euler(rotation);
        public Color AmbientColor => ambientColor;
    }

    [SerializeField] private Transform characterPoint;
    [Tooltip("그림을 바꿀 수 있는 면. 비우면 이 공간은 면 수정이 없다. 면이 겹치거나 Renderer·imageMaterial이 빈 항목은 빠진다")]
    [SerializeField] private Face[] faces = new Face[0];
    [Tooltip("컨트롤러로 상호작용할 수 있는 고정 오브젝트. id가 틀리거나 겹치거나, 상호작용 컴포넌트가 없는 항목은 빠진다")]
    [SerializeField] private Interactable[] interactables = new Interactable[0];
    [SerializeField] private Lighting lighting = new Lighting();

    public Transform CharacterPoint => characterPoint;
    public Lighting SpaceLighting => lighting;

    // 쓸 수 있는 면을 FaceIds 순서로. 겹친 id는 첫 항목만(명세 09 f3)
    public List<Face> UsableFaces()
    {
        var result = new List<Face>();
        foreach (string faceId in FaceIds)
            foreach (Face face in faces)
                if (face != null && face.IsValid && face.Id == faceId)
                {
                    result.Add(face);
                    break;
                }
        return result;
    }

    // 빈 항목·겹친 항목이 있으면 warn 한 줄(명세 09 f3)
    public void WarnFaces(string spaceId)
    {
        var seen = new HashSet<string>();
        foreach (Face face in faces)
            if (face == null || !face.IsValid || !seen.Add(face.Id))
            {
                Debug.LogWarning($"[공간] {spaceId}: 면 목록에 비었거나 면이 겹친 항목이 있어 뺍니다. 프리팹 SpaceRoot의 faces를 고치세요.");
                return;
            }
    }

    // 쓸 수 있는 항목만. 빠진 항목·컴포넌트가 있으면 skipped(명세 09 i6a·i8)
    public List<Interactable> UsableInteractables(out bool skipped)
    {
        skipped = false;
        var result = new List<Interactable>();
        foreach (Interactable item in interactables)
        {
            if (item == null || !SpaceObjectSet.IsValidUid(item.Id) || result.Exists(i => i.Id == item.Id)
                || SpaceInteractions.Collect(item.Target, out bool inner).Count == 0)
            {
                skipped = true;
                continue;
            }
            skipped |= inner;
            result.Add(item);
        }
        return result;
    }

    public GameObject FindInteractable(string id)
    {
        return UsableInteractables(out _).Find(i => i.Id == id)?.Target;
    }

    public void WarnInteractables(string spaceId)
    {
        UsableInteractables(out bool skipped);
        if (skipped)
            Debug.LogWarning($"[공간] {spaceId}: 상호작용 목록에 id가 틀리거나 겹치거나 상호작용 컴포넌트가 없는 항목이 있어 뺍니다. 프리팹 SpaceRoot의 interactables와 그 오브젝트를 고치세요.");
    }
}
