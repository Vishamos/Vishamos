using UnityEngine;

// 모션 구성 에셋. 에디터에서 만드는 읽기 전용 정의라 실행 중에는 값을 쓰지 않는다(명세 08 c10·c11, 06 a5·a34·a35·a43).
[CreateAssetMenu(fileName = "MotionProfile", menuName = "Vishamos/Motion Profile")]
public class MotionProfile : ScriptableObject
{
    [Tooltip("tracking = 대화 캐릭터(Face·Body 트래킹), game = 게임 캐릭터(게임컴 입력으로 걷기·에임·동작)")]
    [SerializeField] private ECharacterMode mode = ECharacterMode.tracking;
    [Tooltip("기본 Animator Controller. 비우면 모델 프리팹의 것을 쓴다")]
    [SerializeField] private RuntimeAnimatorController controller;
    [Tooltip("무기 타입별 Animator Controller(일반 또는 Override). 타입이 빈 무기는 기본 Controller를 쓴다. 타입이 있는데 여기 없으면 쓸 수 없는 무기")]
    [SerializeField] private WeaponMotion[] weaponMotions = new WeaponMotion[0];
    [Tooltip("이 캐릭터가 쓰는 무기. 무기 번호 1 = 첫 항목, 0 = 맨손(기본 Controller, 든 것 없음). 빈 칸은 쓸 수 없는 무기")]
    [SerializeField] private WeaponData[] weapons = new WeaponData[0];
    [Tooltip("입력을 받으면 Animator 상태를 재생하는 동작 목록. 컨트롤러가 action_keys를 보내면 그 목록이 대신 쓰이고 저장된다")]
    [SerializeField] private GameInputMotion.ActionEntry[] actions = new GameInputMotion.ActionEntry[0];
    [Tooltip("입력을 받으면 구성을 바꾸는 목록. 컨트롤러가 set_keys를 보내면 그 목록이 대신 쓰이고 저장된다")]
    [SerializeField] private GameInputMotion.SetKeyEntry[] setKeys = new GameInputMotion.SetKeyEntry[0];
    [Tooltip("방향별 걷기 키. 컨트롤러가 move_keys를 보내면 그 값이 대신 쓰이고 저장된다")]
    [SerializeField] private GameInputMotion.MoveKeyMap moveKeys = new GameInputMotion.MoveKeyMap
    {
        forward = new[] { 87 }, // W
        back = new[] { 83 },    // S
        left = new[] { 65 },    // A
        right = new[] { 68 },   // D
    };

    [Header("팔 IK 테스트 (명세 02 m28∼m34). tracking 캐릭터만. 값은 매 프레임 읽으므로 플레이 중 조절 가능")]
    [Tooltip("켜면 FK 뒤에 팔을 화면 평면 투본 IK로 다시 맞춘다")]
    [SerializeField] private bool armIK = false;
    [Tooltip("사람 팔 길이(어깨→손목, m). 사람 손 위치를 캐릭터 팔 길이로 옮기는 비율의 기준")]
    [SerializeField] [Min(0.01f)] private float personArmLength = 0.55f;
    [Tooltip("손이 어깨에서 이 비율(팔 길이 대비)보다 가까우면 defaultElbowAngle")]
    [SerializeField] [Range(0f, 1f)] private float nearReach = 0.3f;
    [Tooltip("손이 어깨에서 이 비율보다 멀면 데이터 팔꿈치 각도. 사이는 섞는다")]
    [SerializeField] [Range(0f, 1f)] private float farReach = 0.8f;
    [Tooltip("손이 어깨와 가까울 때 팔꿈치 굽힘 각도(0 = 곧은 팔)")]
    [SerializeField] [Range(0f, 180f)] private float defaultElbowAngle = 90f;

    [Tooltip("손이 어깨선보다 충분히 올라갔을 때의 기본 팔꿈치 각도(명세 02 m37)")]
    [SerializeField] [Range(0f, 180f)] private float highElbowAngle = 45f;
    [Tooltip("손목이 어깨선 위로 이 비율(팔 길이 대비)만큼 올라가면 highElbowAngle")]
    [SerializeField] [Range(0.01f, 1f)] private float highReach = 0.3f;

    [Header("책상 아래 팔 (명세 02 m36). 모든 tracking 캐릭터. 0이면 끔")]
    [Tooltip("손목이 어깨보다 이 비율 × personArmLength 넘게 아래면 그 팔 전체를 놓침으로 본다")]
    [SerializeField] [Min(0f)] private float deskDrop = 0.6f;
    [Tooltip("놓친 뒤 손목이 이 비율보다 위로 올라오면 다시 잡는다")]
    [SerializeField] [Min(0f)] private float deskRecover = 0.5f;

    [Header("손가락 마디 최소 길이 (명세 02 m38). 0이면 끔")]
    [Tooltip("뿌리·중간 마디 길이가 손목→중지 뿌리 거리의 이 비율보다 짧으면 z를 늘려 맞춘다")]
    [SerializeField] [Min(0f)] private float fingerMinSeg = 0.4f;
    [Tooltip("끝마디 최소 길이 비율")]
    [SerializeField] [Min(0f)] private float fingerTipMinSeg = 0.2f;

    [System.Serializable]
    public struct WeaponMotion
    {
        public WeaponType type;
        public RuntimeAnimatorController controller;
    }

    // 명세 08 c19: 에디터가 구성(무기 번호 0 = 맨손, 1+ = weapons)마다 모아 둔 (레이어, 상태) 이름. 빌드에서는 Controller를 읽을 수 없어 저장해 둔다
    [System.Serializable]
    public class ActionName
    {
        public string layer;
        public string state;
    }

    [System.Serializable]
    public class SetActionNames
    {
        public ActionName[] names = new ActionName[0];
    }

    [HideInInspector]
    [SerializeField] private SetActionNames[] collectedSets = new SetActionNames[0];

    public ECharacterMode Mode => mode;
    public RuntimeAnimatorController Controller => controller;
    public WeaponMotion[] WeaponMotions => weaponMotions;
    public WeaponData[] Weapons => weapons;
    public int WeaponCount => 1 + weapons.Length;
    public GameInputMotion.ActionEntry[] Actions => actions;
    public GameInputMotion.SetKeyEntry[] SetKeys => setKeys;
    public GameInputMotion.MoveKeyMap MoveKeys => moveKeys;
    public SetActionNames[] CollectedSets => collectedSets;
    public bool ArmIK => armIK;
    public float PersonArmLength => personArmLength;
    public float NearReach => nearReach;
    public float FarReach => farReach;
    public float DefaultElbowAngle => defaultElbowAngle;
    public float HighElbowAngle => highElbowAngle;
    public float HighReach => highReach;
    public float DeskDrop => deskDrop;
    public float DeskRecover => deskRecover;
    public float FingerMinSeg => fingerMinSeg;
    public float FingerTipMinSeg => fingerTipMinSeg;

    // 명세 10 w5: 무기 번호 0 = 맨손, 1 이상 = weapons 순서. 같은 id가 둘이면 이름으로는 첫 항목
    public int FindWeapon(string id)
    {
        for (int i = 0; i < weapons.Length; i++)
            if (weapons[i] && weapons[i].Id == id)
                return i + 1;
        return -1;
    }

    // 0번과 빈 칸은 null
    public string GetWeaponId(int weapon)
    {
        return weapon >= 1 && weapon <= weapons.Length && weapons[weapon - 1] ? weapons[weapon - 1].Id : null;
    }

    // 명세 10 w6: 무기 번호의 Controller. 타입이 빈 무기·맨손은 fallback(기본 Controller). 쓸 수 없는 무기면 false
    public bool TryGetController(int weapon, RuntimeAnimatorController fallback, out RuntimeAnimatorController controller)
    {
        controller = fallback;
        if (weapon == 0)
            return true;
        if (weapon < 1 || weapon > weapons.Length || !weapons[weapon - 1])
            return false;
        WeaponType type = weapons[weapon - 1].Type;
        if (!type)
            return true;
        foreach (WeaponMotion motion in weaponMotions)
        {
            if (motion.type != type || !motion.controller)
                continue;
            controller = motion.controller;
            return true;
        }
        return false;
    }

    // 명세 10 w6·w7a: game은 Controller까지 찾을 수 있어야 하고, tracking은 타입을 보지 않고 칸만 본다
    public bool IsWeaponUsable(int weapon)
    {
        if (mode == ECharacterMode.game)
            return TryGetController(weapon, null, out _);
        return weapon == 0 || (weapon >= 1 && weapon <= weapons.Length && weapons[weapon - 1]);
    }

    // 명세 10 w5: 같은 id의 무기가 둘 이상이면 Unity 로그 warn 한 줄
    public void WarnDuplicateWeapons(string presetId)
    {
        var seen = new System.Collections.Generic.HashSet<string>();
        var duplicates = new System.Collections.Generic.HashSet<string>();
        foreach (WeaponData weapon in weapons)
            if (weapon && !seen.Add(weapon.Id))
                duplicates.Add(weapon.Id);
        if (duplicates.Count > 0)
            Debug.LogWarning($"[모션] {presetId}: 같은 id의 무기가 둘 이상이라 이름으로는 첫 항목만 씁니다: {string.Join(", ", duplicates)}. MotionProfile weapons의 id를 고치세요.");
    }
}
