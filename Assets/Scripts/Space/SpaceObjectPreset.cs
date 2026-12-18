using UnityEngine;

// 공간에 놓는 오브젝트 하나 = 프리팹 하나. 모든 공간이 함께 쓴다(명세 09 o1).
[CreateAssetMenu(fileName = "SpaceObjectPreset", menuName = "Vishamos/Space Object Preset")]
public class SpaceObjectPreset : ScriptableObject
{
    [Tooltip("컨트롤러 space_object_add의 값과 똑같이 적는다. 저장 키이기도 해서 바꾸면 이전 배치를 못 씀")]
    [SerializeField] private string id;
    [Tooltip("오브젝트 프리팹. 그림을 받으려면 SpaceObjectImage를 붙인다")]
    [SerializeField] private GameObject prefab;

    public string Id => id;
    public GameObject Prefab => prefab;
}
