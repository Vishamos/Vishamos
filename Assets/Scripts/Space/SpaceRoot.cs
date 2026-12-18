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

    [SerializeField] private Transform characterPoint;
    [Tooltip("그림을 바꿀 수 있는 면. 비우면 이 공간은 면 수정이 없다. 면이 겹치거나 Renderer·imageMaterial이 빈 항목은 빠진다")]
    [SerializeField] private Face[] faces = new Face[0];

    public Transform CharacterPoint => characterPoint;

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
}
