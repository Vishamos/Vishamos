using UnityEngine;

// 캐릭터 = 모델 프리팹 + 모션 구성. 에디터에서 만드는 읽기 전용 정의다(명세 08 c10·c11).
[CreateAssetMenu(fileName = "CharacterPreset", menuName = "Vishamos/Character Preset")]
public class CharacterPreset : ScriptableObject
{
    [SerializeField] private string id; // 컨트롤러 character 값. 저장 키이기도 하므로 바꾸면 저장값이 쓰이지 않는다
    [SerializeField] private GameObject model;
    [SerializeField] private MotionProfile motion;

    public string Id => id;
    public GameObject Model => model;
    public MotionProfile Motion => motion;
    public bool IsValid => !string.IsNullOrEmpty(id) && model && motion;
}
