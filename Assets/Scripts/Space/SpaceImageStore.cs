using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

// 배경 면 그림 폴더(명세 09 f8·f8a·f9·f13). 폴더 경로는 로그·컨트롤러로 내보내지 않는다(파일 이름, 고정 문구, 예외 종류 이름만)
public static class SpaceImageStore
{
    public const int MaxFileBytes = 50 * 1024 * 1024;
    private const int MaxSide = 8192;
    private const long MaxTotalPixels = 4096L * 4096L;
    private const int MaxNameChars = 255;
    private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg" };

    public struct ReadResult
    {
        public byte[] bytes;
        public string reason;
        public bool Ok => bytes != null;
    }

    // 폴더 구분 문자·상위 경로·허용 확장자 밖은 거부한다
    public static bool IsValidName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameChars || name == "." || name == "..")
            return false;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0)
            return false;
        if (Path.GetFileName(name) != name)
            return false;
        string ext = Path.GetExtension(name);
        foreach (string allowed in Extensions)
            if (string.Equals(ext, allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    // 메인 스레드에서 부른다(Application.dataPath)
    public static string ResolveFolder(out bool isDefault)
    {
        string configured = FileIOManager.SpaceImageFolder;
        isDefault = configured == null;
        if (!isDefault)
            return configured;
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "SpaceImages");
    }

    // 이름순. 읽지 못하면 빈 목록과 warn(명세 09 f9)
    public static List<string> ListImages()
    {
        var names = new List<string>();
        try
        {
            string folder = ResolveFolder(out bool isDefault);
            if (isDefault && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);
            foreach (string path in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(path);
                if (IsValidName(name))
                    names.Add(name);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e)
        {
            names.Clear();
            SocketManager.Report("warn", $"[공간] 그림 폴더를 읽지 못함 ({e.GetType().Name})");
        }
        return names;
    }

    // 메인 스레드 밖에서 부른다. 크기 한도는 파일 크기와 헤더로 변환 전에 확인한다
    public static ReadResult Read(string folder, string name, CancellationToken token)
    {
        if (!IsValidName(name))
            return Fail("잘못된 파일 이름");
        try
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string full = Path.GetFullPath(Path.Combine(root, name));
            string dir = Path.GetDirectoryName(full)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(dir, root, StringComparison.OrdinalIgnoreCase))
                return Fail("폴더 밖 파일");

            var info = new FileInfo(full);
            if (!info.Exists)
                return Fail("파일 없음");
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                return Fail("허용하지 않는 파일");
            if (info.Length > MaxFileBytes)
                return Fail("파일 크기 한도 초과");

            byte[] bytes = new byte[info.Length];
            using (var fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int total = 0;
                while (total < bytes.Length)
                {
                    token.ThrowIfCancellationRequested();
                    int n = fs.Read(bytes, total, Math.Min(bytes.Length - total, 1 << 20));
                    if (n <= 0)
                        break;
                    total += n;
                }
                if (total != bytes.Length)
                    return Fail("읽는 중 파일이 바뀜");
            }

            if (!TryReadSize(bytes, out int w, out int h))
                return Fail("이미지 형식 오류");
            if (!IsAllowedSize(w, h))
                return Fail("그림 크기 한도 초과");
            return new ReadResult { bytes = bytes };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            return Fail(e.GetType().Name);
        }
    }

    public static bool IsAllowedSize(int width, int height) =>
        width <= MaxSide && height <= MaxSide && (long)width * height <= MaxTotalPixels;

    private static ReadResult Fail(string reason) => new ReadResult { reason = reason };

    // PNG IHDR, JPEG SOF 헤더에서 가로·세로를 읽는다
    public static bool TryReadSize(byte[] b, out int width, out int height)
    {
        width = height = 0;
        int len = b.Length;
        if (len >= 24 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47
            && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A)
        {
            if (b[12] != 'I' || b[13] != 'H' || b[14] != 'D' || b[15] != 'R') // 첫 청크
                return false;
            width = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            height = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return width > 0 && height > 0;
        }
        if (len < 4 || b[0] != 0xFF || b[1] != 0xD8)
            return false;

        int i = 2;
        while (i + 4 <= len)
        {
            if (b[i] != 0xFF)
            {
                i++;
                continue;
            }
            byte m = b[i + 1];
            if (m == 0xFF)
            {
                i++;
                continue;
            }
            if (m == 0x00 || m == 0x01 || m == 0xD8 || (m >= 0xD0 && m <= 0xD7))
            {
                i += 2;
                continue;
            }
            if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
            {
                if (i + 9 > len)
                    return false;
                height = (b[i + 5] << 8) | b[i + 6];
                width = (b[i + 7] << 8) | b[i + 8];
                return width > 0 && height > 0;
            }
            i += 2 + ((b[i + 2] << 8) | b[i + 3]);
        }
        return false;
    }
}
