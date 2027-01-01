using System;
using System.IO;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

// 찍은 그림을 PNG로 바꿔 폴더에 쓴다. 명세 16 ph12·ph17·ph18. 폴더 경로는 로그·컨트롤러로 내보내지 않는다
public static class CharacterPhotoStore
{
    // 메인 스레드에서 부른다(Application.dataPath)
    public static string ResolveFolder(out bool isDefault)
    {
        string configured = FileIOManager.PhotoFolder;
        isDefault = configured == null;
        return configured ?? Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Photos");
    }

    public static string FileName(string characterId, string outfitId, DateTime time)
    {
        string name = $"{characterId}_{outfitId}_{time:yyyyMMdd-HHmmss}";
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    // 작업 스레드에서 부른다. pixels(선형, 미리 곱한 RGBA half)는 여기서 없앤다. 실패하면 예외 종류 이름, 성공하면 null
    public static string Save(NativeArray<ushort> pixels, int width, int height, string folder, bool createFolder, string name)
    {
        try
        {
            byte[] image;
            try
            {
                image = ToStraightSrgb(pixels);
            }
            finally
            {
                pixels.Dispose();
            }
            byte[] png = ImageConversion.EncodeArrayToPNG(image, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height);
            if (createFolder)
                Directory.CreateDirectory(folder);
            Write(folder, name, png);
            return null;
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    private static byte[] ToStraightSrgb(NativeArray<ushort> pixels)
    {
        var srgb = new byte[65536]; // half 비트 → sRGB 값
        for (int i = 0; i < srgb.Length; i++)
        {
            float v = math.f16tof32((uint)i);
            if (!(v > 0f)) // 음수·NaN
                continue;
            v = v <= 0.0031308f ? v * 12.92f : 1.055f * Mathf.Pow(Mathf.Min(v, 1f), 1f / 2.4f) - 0.055f;
            srgb[i] = (byte)(v * 255f + 0.5f);
        }

        var image = new byte[pixels.Length];
        for (int i = 0; i < image.Length; i += 4)
        {
            float alpha = math.f16tof32((uint)pixels[i + 3]);
            if (!(alpha > 0f))
                continue;
            byte a = (byte)(Mathf.Min(alpha, 1f) * 255f + 0.5f);
            if (a == 0)
                continue;
            image[i + 3] = a;
            for (int c = i; c < i + 3; c++)
            {
                uint color = pixels[c];
                image[c] = srgb[alpha < 1f ? math.f32tof16(math.f16tof32(color) / alpha) : color];
            }
        }
        return image;
    }

    // 같은 이름이 있으면 -2, -3…
    private static void Write(string folder, string name, byte[] png)
    {
        string path = Path.Combine(folder, $"{name}.png");
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"{name}-{n}.png");
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        try
        {
            stream.Write(png, 0, png.Length);
            stream.Flush();
        }
        catch
        {
            stream.Dispose();
            File.Delete(path); // 쓰다 만 그림을 남기지 않는다
            throw;
        }
    }
}
