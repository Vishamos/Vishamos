using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

// 컨트롤러 키 eye로 눈 머티리얼의 _BaseMap 텍스처만 바꾼다(Tiling/Offset은 그대로). 명세 11 k13·k22∼k24·k26.
// 배치: 눈 대상이 EyeGazeUvDriver와 다를 때만 기본 모델 프리팹에 붙인다. 없으면 CharacterManager가 캐릭터를 만들 때 붙인다. 방송 화면에 아무것도 띄우지 않는다(안전 규칙 1).
public class EyeTextureSet : MonoBehaviour
{
    [System.Serializable]
    private struct Target
    {
        public Renderer renderer;
        [Min(0)] public int materialIndex;
    }

    private static readonly int baseMapId = Shader.PropertyToID("_BaseMap");

    [SerializeField] private Target[] targets; // 비면 같은 프리팹의 EyeGazeUvDriver 대상

    private Material[] materials;
    private Texture[] originals;
    private string currentId;

    private CharacterPreset preset;
    private bool warnedNoTarget;

    // 컴포넌트가 없는 의상도 eye가 동작하게 한다(k13)
    public static EyeTextureSet Attach(GameObject model, CharacterPreset preset)
    {
        EyeTextureSet set = model.GetComponent<EyeTextureSet>();
        if (!set)
            set = model.AddComponent<EyeTextureSet>();
        set.preset = preset;
        return set;
    }

    // 처음 바꿀 때 인스턴스로 바꾸고 원래 텍스처를 기억한다. EyeGazeUvDriver·CharacterColor와 같은 인스턴스(renderer.materials)를 쓴다
    private void EnsureInstances()
    {
        if (materials != null)
            return;
        var list = new List<Material>();
        if (targets != null && targets.Length > 0)
        {
            foreach (Target target in targets)
                AddMaterial(list, target.renderer, target.materialIndex);
        }
        else
        {
            foreach (EyeGazeUvDriver driver in GetComponentsInChildren<EyeGazeUvDriver>(true))
                AddMaterial(list, driver.TargetRenderer, driver.MaterialIndex);
        }
        materials = list.ToArray();
        originals = new Texture[materials.Length];
        for (int i = 0; i < materials.Length; i++)
            originals[i] = materials[i].GetTexture(baseMapId);
    }

    private void AddMaterial(List<Material> list, Renderer renderer, int index)
    {
        if (!renderer)
        {
            Debug.LogWarning($"[눈] {name}: 대상 Renderer가 비어 있음. EyeTextureSet의 Targets를 고치세요");
            return;
        }
        Material[] instances = renderer.materials;
        if (index < 0 || index >= instances.Length || !instances[index].HasProperty(baseMapId))
        {
            Debug.LogWarning($"[눈] {renderer.name}: 머티리얼 슬롯 {index}이 없거나 _BaseMap이 없음. Targets를 고치세요");
            return;
        }
        list.Add(instances[index]);
    }

    private bool Set(string id)
    {
        Texture texture = id != null ? preset.FindEyeTexture(id) : null;
        if (id != null && !texture)
            return false;
        if (materials == null && id == null)
        {
            currentId = null;
            return true;
        }
        EnsureInstances();
        if (materials.Length == 0 && id != null && !warnedNoTarget)
        {
            warnedNoTarget = true;
            Debug.LogWarning($"[눈] {name}: 눈 대상이 없어 eye를 화면에 적용하지 못함. 기본 모델 프리팹에 EyeGazeUvDriver나 EyeTextureSet 대상을 지정하세요");
        }
        for (int i = 0; i < materials.Length; i++)
            if (materials[i])
                materials[i].SetTexture(baseMapId, id != null ? texture : originals[i]);
        currentId = id;
        return true;
    }

    private void OnDestroy()
    {
        if (materials == null)
            return;
        foreach (Material material in materials)
            if (material)
                Destroy(material);
    }

    // 명세 11 k22·k23·k24. 캐릭터가 있을 때만 받고, 값은 저장하지 않는다(Handled)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterConfigKeys()
    {
        SocketManager.RegisterConfigKey("eye", value =>
        {
            if (!CharacterManager.Instance)
                return CharacterManager.NoManager(nameof(CharacterManager), "eye");
            if (!CharacterManager.HasCharacter)
            {
                SocketManager.Report("warn", "[설정] 캐릭터가 없어 eye를 처리하지 못함");
                return SocketManager.EConfigResult.Handled;
            }
            string id = null;
            if (value.Type == JTokenType.String)
                id = (string)value;
            else if (value.Type != JTokenType.Null)
                return SocketManager.EConfigResult.Invalid;
            EyeTextureSet target = CharacterManager.CurrentEye;
            if (!target)
                return id == null ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
            return target.Set(id) ? SocketManager.EConfigResult.Handled : SocketManager.EConfigResult.Invalid;
        }, () =>
        {
            if (!CharacterManager.HasCharacter)
                return null;
            EyeTextureSet target = CharacterManager.CurrentEye;
            string id = target ? target.currentId : null;
            return id != null ? (JToken)id : JValue.CreateNull();
        }, order: SocketManager.ColorConfigOrder);
    }
}
