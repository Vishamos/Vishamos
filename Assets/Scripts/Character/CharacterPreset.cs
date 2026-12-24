using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// 캐릭터(체형) = 기본 모델 프리팹 + 의상(옷 프리팹·숨김 마스크) 목록 + 무기 목록 + 움직임별 모션 구성. 에디터에서 만드는 읽기 전용 정의다(명세 08 c10·c11).
[CreateAssetMenu(fileName = "CharacterPreset", menuName = "Vishamos/Character Preset")]
public class CharacterPreset : ScriptableObject
{
    [Tooltip("컨트롤러 config.set의 character 값과 똑같이 적는다(대소문자·공백 포함). 저장 키이기도 해서 바꾸면 이전 저장값을 못 씀")]
    [SerializeField] private string id;
    [Tooltip("체형의 기본 모델 프리팹(명세 08 c10). 머리·몸·눈 메시, 뼈대, Avatar와 모델 고유 컴포넌트를 가진다. 비우면 이 프리셋은 목록에서 빠진다")]
    [SerializeField] private GameObject model;
    [Tooltip("같은 체형의 의상(명세 08 c6). 첫 항목이 처음 의상. id가 빈 항목은 빠지고, 쓸 수 있는 의상이 없으면 이 프리셋도 목록에서 빠진다")]
    [SerializeField] private Outfit[] outfits = new Outfit[0];
    [Tooltip("이 캐릭터가 쓰는 무기(주무기·보조무기 공용, 두 움직임 공용). 무기 번호 1 = 첫 항목, 0 = 맨손(기본 Controller, 든 것 없음). 빈 칸은 쓸 수 없는 무기")]
    [SerializeField] private WeaponData[] weapons = new WeaponData[0];
    [Tooltip("움직임 tracking의 모션 구성(mode가 tracking인 것). 비우면 이 움직임을 지원하지 않는다. 두 칸 모두 비면 이 프리셋은 목록에서 빠진다")]
    [SerializeField] private MotionProfile trackingMotion;
    [Tooltip("움직임 animator의 모션 구성(mode가 game인 것). 비우면 이 움직임을 지원하지 않는다. 두 칸 모두 비면 이 프리셋은 목록에서 빠진다")]
    [FormerlySerializedAs("motion")]
    [SerializeField] private MotionProfile animatorMotion;

    [Tooltip("눈 텍스처 목록(명세 11 k13). 이 체형의 모든 의상이 같이 쓴다. id나 텍스처가 빈 항목은 빠지고 같은 id는 첫 항목만 씀")]
    [SerializeField] private Eye[] eyes = new Eye[0];

    [System.Serializable]
    public class Eye
    {
        [Tooltip("컨트롤러 eye 값")]
        [SerializeField] private string id;
        [SerializeField] private Texture texture;

        public string Id => id;
        public Texture Texture => texture;
        public bool IsValid => !string.IsNullOrEmpty(id) && texture;
    }

    [System.Serializable]
    public class Outfit
    {
        [Tooltip("컨트롤러 outfit 값과 똑같이 적는다. 저장값이기도 해서 바꾸면 이전 선택을 못 씀")]
        [SerializeField] private string id;
        [Tooltip("옷 메시와 뼈대만 담은 프리팹(명세 08 c6c, 03 2d). 비우면 기본 모델 그대로")]
        [SerializeField] private GameObject clothes;
        [Tooltip("옷에 가려지는 몸을 숨길 마스크(기본 모델 UV, 명세 08 c6e). _HideMaskOn을 켠 머티리얼만 숨는다. 비우면 숨기지 않음")]
        [SerializeField] private Texture hideMask;
        [Tooltip("컨트롤러에 보이는 색 항목(명세 11 k15). 목록 순서가 보이는 순서. 같은 이름이 여럿이면 한 색으로 묶고, 이름이나 머티리얼이 빈 항목은 없는 것으로 본다")]
        [SerializeField] private ColorEntry[] colors = new ColorEntry[0];

        public string Id => id;
        public GameObject Clothes => clothes;
        public Texture HideMask => hideMask;
        public ColorEntry[] Colors => colors;
        public bool IsValid => !string.IsNullOrEmpty(id);

        // 쓸 수 있는 항목의 이름을 처음 나온 순서로, 중복 없이(명세 11 k15)
        public List<string> ColorNames()
        {
            var names = new List<string>();
            foreach (ColorEntry entry in colors)
                if (entry != null && entry.IsValid && !names.Contains(entry.Name))
                    names.Add(entry.Name);
            return names;
        }
    }

    [System.Serializable]
    public class ColorEntry
    {
        [SerializeField] private string name;
        [Tooltip("색을 바꿀 머티리얼 에셋. 기본 모델과 옷에서 이 머티리얼을 쓰는 칸이 대상(명세 11 k16)")]
        [SerializeField] private Material material;
        [Tooltip("그 머티리얼의 색 슬롯(색 맵 채널, 명세 11 k2)")]
        [Range(0, 7)]
        [SerializeField] private int slot;

        public string Name => string.IsNullOrEmpty(name) ? "" : name.Trim();
        public Material Material => material;
        public int Slot => slot;
        public bool IsValid => Name.Length > 0 && material && slot >= 0 && slot < 8;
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

    public string Id => id;
    public GameObject Model => model;
    public Outfit[] Outfits => outfits;
    public WeaponData[] Weapons => weapons;
    public int WeaponCount => 1 + weapons.Length;
    public SetActionNames[] CollectedSets => collectedSets;
    public bool IsValid => !string.IsNullOrEmpty(id) && model && FirstOutfit() != null && (Supports(ECharacterMode.tracking) || Supports(ECharacterMode.game));

    // 쓸 수 있는 의상이 없으면 null
    public Outfit FirstOutfit()
    {
        foreach (Outfit outfit in outfits)
            if (outfit.IsValid)
                return outfit;
        return null;
    }

    public Outfit FindOutfit(string outfitId)
    {
        foreach (Outfit outfit in outfits)
            if (outfit.IsValid && outfit.Id == outfitId)
                return outfit;
        return null;
    }

    public void WarnDuplicateOutfits()
    {
        foreach (Outfit outfit in outfits)
            if (outfit.IsValid && FindOutfit(outfit.Id) != outfit)
            {
                Debug.LogWarning($"[캐릭터] {id}: 같은 id의 의상이 둘 이상이라 첫 항목만 씁니다: {outfit.Id}. CharacterPreset outfits의 id를 고치세요.");
                return;
            }
    }

    public Texture FindEyeTexture(string eyeId)
    {
        foreach (Eye eye in eyes)
            if (eye.IsValid && eye.Id == eyeId)
                return eye.Texture;
        return null;
    }

    // 명세 11 k26: 유효한 id, 겹치면 첫 항목만
    public List<string> EyeIds()
    {
        var ids = new List<string>();
        foreach (Eye eye in eyes)
            if (eye.IsValid && !ids.Contains(eye.Id))
                ids.Add(eye.Id);
        return ids;
    }

    public void WarnDuplicateEyes()
    {
        var seen = new HashSet<string>();
        foreach (Eye eye in eyes)
            if (eye.IsValid && !seen.Add(eye.Id))
            {
                Debug.LogWarning($"[캐릭터] {id}: 같은 id의 눈 텍스처가 둘 이상이라 첫 항목만 씁니다: {eye.Id}. CharacterPreset eyes의 id를 고치세요.");
                return;
            }
    }

    // 칸과 모드가 다른 MotionProfile은 빈 것으로 본다(명세 08 c10)
    public MotionProfile GetMotion(ECharacterMode mode)
    {
        MotionProfile motion = mode == ECharacterMode.game ? animatorMotion : trackingMotion;
        return motion && motion.Mode == mode ? motion : null;
    }

    public bool Supports(ECharacterMode mode) => GetMotion(mode);

    public void WarnMotionMode()
    {
        if (trackingMotion && !Supports(ECharacterMode.tracking))
            Debug.LogWarning($"[캐릭터] {id}: trackingMotion에 mode가 tracking이 아닌 MotionProfile이 있어 쓰지 않습니다. CharacterPreset의 칸을 고치세요.");
        if (animatorMotion && !Supports(ECharacterMode.game))
            Debug.LogWarning($"[캐릭터] {id}: animatorMotion에 mode가 game이 아닌 MotionProfile이 있어 쓰지 않습니다. CharacterPreset의 칸을 고치세요.");
    }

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

    // 명세 06 a48-2: 주무기의 자세 상태 이름. 0번과 빈 칸은 null
    public string GetPoseState(int weapon)
    {
        return weapon >= 1 && weapon <= weapons.Length && weapons[weapon - 1] ? weapons[weapon - 1].PoseState : null;
    }

    // 명세 10 w6: 주무기로 쓸 수 있는 번호. 0(맨손)과 slot이 sub가 아닌 무기. 빈 칸은 안 됨
    public bool IsMainUsable(int weapon)
    {
        return weapon == 0 || (weapon >= 1 && weapon <= weapons.Length && weapons[weapon - 1] && weapons[weapon - 1].CanMain);
    }

    // 명세 10 w6: 보조무기로 쓸 수 있는 번호. 0 = 보조무기 없음, 그 밖에는 slot이 main이 아닌 무기
    public bool IsSubUsable(int weapon)
    {
        return weapon == 0 || (weapon >= 1 && weapon <= weapons.Length && weapons[weapon - 1] && weapons[weapon - 1].CanSub);
    }

    // 명세 10 w6: 주무기 번호의 Controller. 맨손·controller가 빈 무기는 fallback(기본 Controller). 쓸 수 없는 주무기면 false
    public bool TryGetController(int weapon, RuntimeAnimatorController fallback, out RuntimeAnimatorController controller)
    {
        controller = fallback;
        if (!IsMainUsable(weapon))
            return false;
        if (weapon >= 1 && weapons[weapon - 1].Controller)
            controller = weapons[weapon - 1].Controller;
        return true;
    }

    // 명세 10 w5: 같은 id의 무기가 둘 이상이면 Unity 로그 warn 한 줄
    public void WarnDuplicateWeapons()
    {
        var seen = new HashSet<string>();
        var duplicates = new HashSet<string>();
        foreach (WeaponData weapon in weapons)
            if (weapon && !seen.Add(weapon.Id))
                duplicates.Add(weapon.Id);
        if (duplicates.Count > 0)
            Debug.LogWarning($"[모션] {id}: 같은 id의 무기가 둘 이상이라 이름으로는 첫 항목만 씁니다: {string.Join(", ", duplicates)}. CharacterPreset weapons의 id를 고치세요.");
    }
}
