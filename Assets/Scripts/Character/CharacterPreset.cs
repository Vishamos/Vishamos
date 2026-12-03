using UnityEngine;

// 캐릭터 = 모델 프리팹 + 모션 구성. 에디터에서 만드는 읽기 전용 정의다(명세 08 c10·c11).
[CreateAssetMenu(fileName = "CharacterPreset", menuName = "Vishamos/Character Preset")]
public class CharacterPreset : ScriptableObject
{
    [Tooltip("컨트롤러 config.set의 character 값과 똑같이 적는다(대소문자·공백 포함). 저장 키이기도 해서 바꾸면 이전 저장값을 못 씀")]
    [SerializeField] private string id;
    [Tooltip("모델 프리팹. 비면 이 프리셋은 목록에서 빠진다")]
    [SerializeField] private GameObject model;
    [Tooltip("모션 구성. 비면 이 프리셋은 목록에서 빠진다")]
    [SerializeField] private MotionProfile motion;

    public string Id => id;
    public GameObject Model => model;
    public MotionProfile Motion => motion;
    public bool IsValid => !string.IsNullOrEmpty(id) && model && motion;
}
