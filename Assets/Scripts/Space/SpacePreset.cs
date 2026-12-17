using UnityEngine;

// 공간 하나 = 프리팹 하나. 에디터에서 만드는 읽기 전용 정의다(명세 09 s5).
[CreateAssetMenu(fileName = "SpacePreset", menuName = "Vishamos/Space Preset")]
public class SpacePreset : ScriptableObject
{
    [Tooltip("컨트롤러 config.set의 space 값과 똑같이 적는다(대소문자·공백 포함). 저장 키이기도 해서 바꾸면 이전 저장값을 못 씀")]
    [SerializeField] private string id;
    [Tooltip("공간 프리팹(루트에 SpaceRoot). 비우면 투명 공간(아무것도 만들지 않음)")]
    [SerializeField] private GameObject prefab;

    public string Id => id;
    public GameObject Prefab => prefab;
}
