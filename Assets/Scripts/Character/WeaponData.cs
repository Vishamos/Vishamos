using UnityEngine;

// 무기 에셋. 컨트롤러에 보이고 고르는 이름, 손에 드는 프리팹, 주무기·보조무기 구분, 주무기일 때의 Controller(명세 10 w2·w28·w31). 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(08 c11)
[CreateAssetMenu(fileName = "WeaponData", menuName = "Vishamos/Weapon Data")]
public class WeaponData : ScriptableObject
{
    public enum EWeaponHand { left, right }

    public enum EWeaponSlot { main, sub, both }

    [Tooltip("컨트롤러에 보이고 고르는 무기 이름. 비우면 에셋 이름")]
    [SerializeField] private string id;
    [Tooltip("손에 들 프리팹. 루트를 쥐는 위치로 둔다. 비우면 손은 비고 모션만 바뀐다(맨손 격투, 마법)")]
    [SerializeField] private GameObject prefab;
    [Tooltip("장착 구분. main = 주무기만, sub = 보조무기만, both = 둘 다(주무기와 보조무기로 동시에도 들 수 있음)")]
    [SerializeField] private EWeaponSlot slot = EWeaponSlot.main;
    [Header("주무기로 들 때만 쓴다. 보조무기로 들 때는 prefab만 쓴다")]
    [Tooltip("주무기를 드는 손. 보조무기는 반대 손에 붙는다")]
    [SerializeField] private EWeaponHand mainHand = EWeaponHand.right;
    [Tooltip("보조무기를 함께 들 수 있는지. 끄면(양손검 등) 함께 고른 보조무기는 붙지 않는다")]
    [SerializeField] private bool allowSub = true;
    [Tooltip("주무기로 들 때 쓸 Animator Controller(일반 또는 Override). 비우면 기본 Controller")]
    [SerializeField] private RuntimeAnimatorController controller;
    [Tooltip("주무기로 든 동안 자세 레이어에서 유지할 상태 이름(명세 06 a48-2). 비우면 자세 없음")]
    [SerializeField] private string poseState;

    public string Id => string.IsNullOrEmpty(id) ? name : id;
    public GameObject Prefab => prefab;
    public EWeaponSlot Slot => slot;
    public EWeaponHand MainHand => mainHand;
    public bool AllowSub => allowSub;
    public RuntimeAnimatorController Controller => controller;
    public string PoseState => poseState;
    public bool CanMain => slot != EWeaponSlot.sub;
    public bool CanSub => slot != EWeaponSlot.main;
}
