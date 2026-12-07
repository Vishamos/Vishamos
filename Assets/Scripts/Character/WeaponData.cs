using UnityEngine;

// 무기 에셋. 컨트롤러에 보이고 고르는 이름, 모션 타입, 손에 드는 것 목록(명세 10 w2). 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(08 c11)
[CreateAssetMenu(fileName = "WeaponData", menuName = "Vishamos/Weapon Data")]
public class WeaponData : ScriptableObject
{
    public enum EWeaponHand { left, right }

    [System.Serializable]
    public struct WeaponPart
    {
        [Tooltip("손에 들 프리팹. 루트를 쥐는 위치로 둔다")]
        public GameObject prefab;
        [Tooltip("이 프리팹을 드는 손")]
        public EWeaponHand hand;
    }

    [Tooltip("컨트롤러에 보이고 고르는 무기 이름. 비우면 에셋 이름")]
    [SerializeField] private string id;
    [Tooltip("모션 타입. 같은 타입의 무기는 MotionProfile weaponMotions의 Controller 하나를 같이 쓴다. 비우면 기본 Controller")]
    [SerializeField] private WeaponType type;
    [Tooltip("손에 드는 것. 비우면 손은 비고 모션만 바뀐다(맨손 격투, 마법). 손마다 항목 하나")]
    [SerializeField] private WeaponPart[] parts = new WeaponPart[0];

    public string Id => string.IsNullOrEmpty(id) ? name : id;
    public WeaponType Type => type;
    public WeaponPart[] Parts => parts;
}
