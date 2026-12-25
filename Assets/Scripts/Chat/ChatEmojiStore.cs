using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// 이모티콘 그림 받기와 저장(명세 14 e3, VishasController 04 1.6a∼1.6d @3d4869a). 주소·코드는 로그에 남기지 않는다
public static class ChatEmojiStore
{
    private const int MaxUrlLength = 2048;
    private const string AllowedHost = "pstatic.net";
    private const int TimeoutSeconds = 10;
    private const long MaxFolderBytes = 100L * 1024 * 1024;
    private const int MaxBlockedLogs = 20;
    private const string TempExtension = ".tmp";

    private static string folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VishaSTD", "vishamos", "emoji");
    private static readonly HttpClient http = new HttpClient(
        new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly HashSet<string> blockedHosts = new HashSet<string>();

    // 메인 스레드에서 부른다
    public static bool TryParseUrl(string url, out Uri uri)
    {
        uri = null;
        if (url.Length > MaxUrlLength || !Uri.TryCreate(url, UriKind.Absolute, out Uri parsed))
            return false;
        if (parsed.Scheme == Uri.UriSchemeHttps && parsed.IsDefaultPort && parsed.UserInfo.Length == 0
            && IsAsciiHost(parsed.Host)
            && (parsed.Host == AllowedHost || parsed.Host.EndsWith("." + AllowedHost, StringComparison.Ordinal)))
        {
            uri = parsed;
            return true;
        }
        if (blockedHosts.Count < MaxBlockedLogs && blockedHosts.Add(parsed.Host))
            Debug.LogWarning($"[채팅] 허용하지 않는 이모티콘 주소를 막음: {parsed.Host}");
        return false;
    }

    private static bool IsAsciiHost(string host)
    {
        foreach (char c in host)
        {
            if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '-'))
                return false;
        }
        return true;
    }

    // 여기부터는 메인 스레드 밖에서 부른다. 실패하면 file이 null이고 reason에 고정 문구가 있다
    public static async Task<(byte[] file, string reason)> LoadAsync(string url, Uri uri, CancellationToken token)
    {
        string path = PathOf(url);
        byte[] file = ReadSaved(path);
        if (file != null)
            return (file, null);

        string reason;
        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            limit.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
            try
            {
                (file, reason) = await DownloadAsync(uri, limit.Token).ConfigureAwait(false);
            }
            catch (Exception) when (limit.IsCancellationRequested && !token.IsCancellationRequested)
            {
                return (null, "시간 초과");
            }
        }
        if (file == null)
            return (null, reason);
        if (!ChatEmojiImage.IsAllowed(file))
            return (null, "허용하지 않는 그림");
        Save(path, file);
        return (file, null);
    }

    public static void Delete(string url)
    {
        try
        {
            File.Delete(PathOf(url));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
        }
    }

    // 앱을 켤 때 한 번. 합계가 한도를 넘으면 오래 안 쓴 것부터 지운다
    public static void Trim()
    {
        try
        {
            var directory = new DirectoryInfo(folder);
            if (!directory.Exists)
                return;
            FileInfo[] files = directory.GetFiles();
            Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            long total = 0;
            foreach (FileInfo file in files)
            {
                bool unfinished = file.Extension == TempExtension;
                if (!unfinished)
                    total += file.Length;
                if (unfinished || total > MaxFolderBytes)
                    file.Delete();
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
        }
    }

    private static async Task<(byte[] file, string reason)> DownloadAsync(Uri uri, CancellationToken token)
    {
        using HttpResponseMessage response =
            await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
            return (null, $"HTTP {(int)response.StatusCode}");
        long? expected = response.Content.Headers.ContentLength;
        if (expected > ChatEmojiImage.MaxFileBytes)
            return (null, "크기 한도 초과");

        // 본문 읽기는 token을 바로 따르지 않을 수 있어 연결을 끊는다
        using CancellationTokenRegistration abort = token.Register(response.Dispose);
        using Stream body = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var received = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int count;
        while ((count = await body.ReadAsync(chunk, 0, chunk.Length, token).ConfigureAwait(false)) > 0)
        {
            if (received.Length + count > ChatEmojiImage.MaxFileBytes)
                return (null, "크기 한도 초과");
            received.Write(chunk, 0, count);
        }
        token.ThrowIfCancellationRequested(); // 취소로 끊긴 것을 다 받은 것으로 보지 않는다
        if (expected.HasValue && expected.Value != received.Length)
            return (null, "받다가 끊김");
        return (received.ToArray(), null);
    }

    // 파일 이름은 주소의 SHA-256이다. 주소·코드 글자를 경로에 쓰지 않는다
    private static string PathOf(string url)
    {
        using SHA256 sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(url));
        return Path.Combine(folder, BitConverter.ToString(hash).Replace("-", ""));
    }

    // 없거나 검사에 걸리면 null. 걸린 파일은 지운다
    private static byte[] ReadSaved(string path)
    {
        byte[] file = null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                return null;
            if (info.Length <= ChatEmojiImage.MaxFileBytes)
                file = File.ReadAllBytes(path);
            if (file != null && ChatEmojiImage.IsAllowed(file))
            {
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                return file;
            }
            file = null;
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
        }
        return file;
    }

    // 쓰다가 끊긴 파일이 남지 않게 임시 이름으로 쓰고 바꾼다. 실패해도 그림은 보인다
    private static void Save(string path, byte[] file)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + TempExtension;
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(temp, file);
            File.Move(temp, path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception inner) when (inner is IOException || inner is UnauthorizedAccessException)
            {
            }
        }
    }
}
