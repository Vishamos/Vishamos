using UnityEngine;

// 공간 루트 오브젝트에 붙인다. 명세 09 s7: 그 공간의 캐릭터 기준점. 비우면 SpaceManager의 기본 기준점을 쓴다.
// 공간 밖 씬 오브젝트를 참조하지 않는다(s2a).
public class SpaceRoot : MonoBehaviour
{
    [SerializeField] private Transform characterPoint;

    public Transform CharacterPoint => characterPoint;
}
