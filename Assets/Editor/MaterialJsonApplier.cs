using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

// 명세 05 §9: <의상>.material.json을 읽어 Vishamos/Toon 머티리얼과 텍스처 임포트 설정을 맞춘다.
public static class MaterialJsonApplier
{
    private const string MenuPath = "Assets/Vishamos/Apply Material JSON";
    private const string ShaderName = "Vishamos/Toon";
    private const int SupportedVersion = 1;
    private const int SlotCount = 8;

    private static readonly string[] MetalKeys =
    {
        "_SpecPowerSmooth", "_SpecPowerRough", "_SpecThreshold", "_SpecSoftness",
        "_SpecStrength", "_MetalDiffuseDarken", "_ReflStrength",
    };

    private enum ERole { Base, ColorMask, MetalRough, HideMask }

    [MenuItem(MenuPath, true)]
    private static bool Validate()
    {
        return GetSelectedJsonPaths().Count > 0;
    }

    [MenuItem(MenuPath)]
    private static void Apply()
    {
        foreach (string path in GetSelectedJsonPaths())
        {
            ApplyOne(path);
        }
    }

    private static List<string> GetSelectedJsonPaths()
    {
        var result = new List<string>();
        foreach (UnityEngine.Object obj in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(obj);
            if (obj is TextAsset && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(path);
            }
        }
        return result;
    }

    private static void ApplyOne(string jsonPath)
    {
        string fileName = Path.GetFileName(jsonPath);
        string folder = Path.GetDirectoryName(jsonPath).Replace('\\', '/');

        JObject root;
        try
        {
            root = JObject.Parse(File.ReadAllText(jsonPath));
        }
        catch (Exception)
        {
            Debug.LogError($"[머티리얼] {fileName}: JSON을 읽을 수 없습니다. 형식을 확인하세요.");
            return;
        }

        if ((int?)root["version"] != SupportedVersion)
        {
            Debug.LogError($"[머티리얼] {fileName}: version이 {SupportedVersion}이 아닙니다. 파일을 다시 내보내세요.");
            return;
        }
        string materialName = (string)root["material"];
        if (string.IsNullOrEmpty(materialName))
        {
            Debug.LogError($"[머티리얼] {fileName}: material 이름이 없습니다.");
            return;
        }
        if (materialName.IndexOfAny(new[] { '/', '\\' }) >= 0 || materialName.Contains(".."))
        {
            Debug.LogError($"[머티리얼] {fileName}: material 이름에 /, \\, ..을 쓸 수 없습니다. 이름만 적으세요.");
            return;
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[머티리얼] {fileName}: 셰이더 {ShaderName}을 찾을 수 없습니다.");
            return;
        }

        string matPath = $"{folder}/{materialName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        bool created = mat == null;
        if (created)
        {
            mat = new Material(shader);
        }
        else if (mat.shader != shader)
        {
            Debug.LogError($"[머티리얼] {fileName}: {materialName}.mat의 셰이더가 {ShaderName}이 아니어서 건너뜁니다.");
            return;
        }

        int textureCount = 0;
        int reimportCount = 0;
        if (root["textures"] is JObject textures)
        {
            ApplyTexture(textures, "base", "_BaseMap", ERole.Base, folder, fileName, mat, ref textureCount, ref reimportCount);
            ApplyTexture(textures, "colorMask0", "_ColorMask0", ERole.ColorMask, folder, fileName, mat, ref textureCount, ref reimportCount);
            ApplyTexture(textures, "colorMask1", "_ColorMask1", ERole.ColorMask, folder, fileName, mat, ref textureCount, ref reimportCount);
            ApplyTexture(textures, "metalRough", "_MetalRoughMap", ERole.MetalRough, folder, fileName, mat, ref textureCount, ref reimportCount);
            ApplyTexture(textures, "hideMask", null, ERole.HideMask, folder, fileName, mat, ref textureCount, ref reimportCount);
        }

        int slotCount = ApplySlots(root["slotBase"] as JArray, fileName, mat);
        int metalCount = ApplyMetal(root["metal"] as JObject, fileName, shader, mat);

        if (created)
        {
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();

        Debug.Log($"[머티리얼] {fileName}: {materialName} {(created ? "새로 만듦" : "갱신")}, 텍스처 {textureCount}, 슬롯 {slotCount}, metal {metalCount}, 다시 임포트 {reimportCount}");
    }

    private static void ApplyTexture(JObject textures, string key, string property, ERole role, string folder,
        string fileName, Material mat, ref int textureCount, ref int reimportCount)
    {
        string relative = (string)textures[key];
        if (string.IsNullOrEmpty(relative))
        {
            return;
        }

        string texPath = ResolveAssetPath(folder, relative);
        var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[머티리얼] {fileName}: 텍스처 {key}({relative})를 찾을 수 없어 건너뜁니다.");
            return;
        }

        bool changed = false;
        bool srgb = role == ERole.Base;
        if (importer.sRGBTexture != srgb)
        {
            importer.sRGBTexture = srgb;
            changed = true;
        }
        if (role == ERole.ColorMask && importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }
        if (changed)
        {
            importer.SaveAndReimport();
            reimportCount++;
        }

        if (property != null)
        {
            mat.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            textureCount++;
        }
    }

    private static string ResolveAssetPath(string folder, string relative)
    {
        string full = Path.GetFullPath(Path.Combine(folder, relative)).Replace('\\', '/');
        string projectRoot = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
        return full.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase) ? full.Substring(projectRoot.Length) : full;
    }

    private static int ApplySlots(JArray slots, string fileName, Material mat)
    {
        if (slots == null)
        {
            return 0;
        }

        int count = 0;
        foreach (JToken item in slots)
        {
            int? slot = (int?)item["slot"];
            if (slot == null || slot < 0 || slot >= SlotCount)
            {
                Debug.LogWarning($"[머티리얼] {fileName}: slotBase의 slot이 0∼{SlotCount - 1} 범위 밖이라 건너뜁니다.");
                continue;
            }

            string property = "_SlotBase" + slot;
            Color color = mat.GetColor(property);
            if (item["rgb"] is JArray rgb && rgb.Count >= 3)
            {
                color.r = (float)rgb[0] / 255f;
                color.g = (float)rgb[1] / 255f;
                color.b = (float)rgb[2] / 255f;
            }
            if (item["keepShade"] != null)
            {
                color.a = (float)item["keepShade"];
            }
            mat.SetColor(property, color);
            count++;
        }
        return count;
    }

    private static int ApplyMetal(JObject metal, string fileName, Shader shader, Material mat)
    {
        if (metal == null)
        {
            return 0;
        }

        int count = 0;
        foreach (KeyValuePair<string, JToken> pair in metal)
        {
            if (Array.IndexOf(MetalKeys, pair.Key) < 0)
            {
                Debug.LogWarning($"[머티리얼] {fileName}: metal의 {pair.Key}는 모르는 키라 건너뜁니다.");
                continue;
            }

            float value = (float)pair.Value;
            Vector2 limits = shader.GetPropertyRangeLimits(shader.FindPropertyIndex(pair.Key));
            float clamped = Mathf.Clamp(value, limits.x, limits.y);
            if (clamped != value)
            {
                Debug.LogWarning($"[머티리얼] {fileName}: {pair.Key} 값이 범위({limits.x}∼{limits.y}) 밖이라 잘라 넣습니다.");
            }
            mat.SetFloat(pair.Key, clamped);
            count++;
        }
        return count;
    }
}
