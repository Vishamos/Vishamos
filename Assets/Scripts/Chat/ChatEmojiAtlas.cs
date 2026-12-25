using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using Object = UnityEngine.Object;

// 이모티콘 그림을 한 장에 모으고 사용자 정의 영역 글자로 등록한다(명세 14 e2·e4·e6). 메인 스레드에서만 부른다
public static class ChatEmojiAtlas
{
    private const int Side = 1024;
    private const int CellsPerRow = Side / ChatEmojiImage.CellSize;
    private const int GlyphSize = ChatEmojiImage.CellSize - ChatEmojiImage.Padding * 2;
    private const float BaselineRatio = 0.85f; // 그림 높이 중 글자 밑줄 위로 올라가는 비율
    private const char FirstPrivate = '\uE000';
    private const char LastPrivate = '\uF8FF';
    private const int MaxLoading = 4;
    private const int MaxWaiting = 100;
    private const int MaxFailed = 1000;

    private class Cell
    {
        public int index;
        public char glyph;
        public string url;
        public int users; // 이 그림을 쓰는 화면의 줄 수
        public long lastUsed;
    }

    private static readonly List<Cell> cells = new List<Cell>();
    private static readonly Dictionary<string, Cell> byUrl = new Dictionary<string, Cell>();
    private static readonly Dictionary<char, Cell> byGlyph = new Dictionary<char, Cell>();
    private static readonly HashSet<string> loading = new HashSet<string>(); // 기다리는 것 포함
    private static readonly HashSet<string> failed = new HashSet<string>(); // 앱을 다시 켤 때까지 받지 않는다
    private static readonly HashSet<string> warned = new HashSet<string>();
    private static SemaphoreSlim slots;
    private static CancellationTokenSource life;
    private static Texture2D atlas;
    private static Texture2D staging;
    private static long clock;
    private static int decodedFrame;
    private static bool unavailable;

    public static TMP_SpriteAsset SpriteAsset { get; private set; } // 첫 이모티콘이 오기 전에는 null
    public static int Version { get; private set; } // 그림이 새로 들어올 때마다 오른다

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        cells.Clear();
        byUrl.Clear();
        byGlyph.Clear();
        loading.Clear();
        failed.Clear();
        warned.Clear();
        SpriteAsset = null;
        decodedFrame = -1;
        unavailable = false;
        slots = new SemaphoreSlim(MaxLoading);
        _ = Task.Run(ChatEmojiStore.Trim);
    }

    // 그림이 준비됐으면 그 글자를 준다. 아니면 받기 시작하고 false(글자로 둔다)
    public static bool TryGetGlyph(string url, TMP_FontAsset font, out char glyph)
    {
        glyph = default;
        if (byUrl.TryGetValue(url, out Cell cell))
        {
            cell.lastUsed = ++clock;
            glyph = cell.glyph;
            return true;
        }
        if (unavailable || failed.Contains(url) || loading.Contains(url) || loading.Count >= MaxLoading + MaxWaiting
            || failed.Count >= MaxFailed)
            return false;
        if (!ChatEmojiStore.TryParseUrl(url, out Uri uri))
            return false;
        if (!SpriteAsset && !Create(font))
        {
            unavailable = true;
            return false;
        }
        loading.Add(url);
        _ = LoadAsync(url, uri, life.Token);
        return false;
    }

    // 줄이 화면에 있는 동안 그 줄의 그림 칸을 다시 쓰지 않게 잡아 둔다
    public static void Hold(string text) => AddUsers(text, 1);

    public static void Release(string text) => AddUsers(text, -1);

    private static void AddUsers(string text, int change)
    {
        foreach (char c in text)
        {
            if (c >= FirstPrivate && c <= LastPrivate && byGlyph.TryGetValue(c, out Cell cell))
                cell.users += change;
        }
    }

    // TMP의 스프라이트 셰이더는 투명 출력에서 알파가 틀려져(알파를 두 번 곱함) 쓰지 않는다.
    // Sprites/Default는 알파를 미리 곱해 내보내고, Always Included Shaders에 있어 빌드에도 들어간다
    private static bool Create(TMP_FontAsset font)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (!shader)
        {
            Debug.LogWarning("[채팅] Sprites/Default 셰이더가 없어 이모티콘을 글자로 보입니다. "
                + "Project Settings > Graphics > Always Included Shaders에 넣어 주세요");
            return false;
        }

        atlas = new Texture2D(Side, Side, TextureFormat.RGBA32, 2, false)
        {
            name = "ChatEmoji",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            mipMapBias = -0.5f, // 조금 줄어든 크기에서 흐린 밉 1로 넘어가지 않게
        };
        var empty = new byte[Side * Side * 4];
        atlas.SetPixelData(empty, 0);
        atlas.SetPixelData(empty, 1);
        atlas.Apply(false, true);
        staging = new Texture2D(ChatEmojiImage.CellSize, ChatEmojiImage.CellSize, TextureFormat.RGBA32, 2, false);

        TMP_SpriteAsset asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        asset.name = "ChatEmoji";
        // 버전이 비어 있으면 TMP가 옛 형식으로 보고 목록을 지운다. 코드로 넣을 수 있는 속성이 없다
        JsonUtility.FromJsonOverwrite("{\"m_Version\":\"1.1.0\"}", asset);
        asset.spriteSheet = atlas;
        asset.material = new Material(shader) { name = "ChatEmoji", mainTexture = atlas };

        // 폰트에 있는 글자는 그림보다 먼저 쓰이므로 건너뛴다
        for (int code = FirstPrivate; code <= LastPrivate && cells.Count < CellsPerRow * CellsPerRow; code++)
        {
            if (font.HasCharacter((char)code, true, true))
                continue;
            var cell = new Cell { index = cells.Count, glyph = (char)code };
            cells.Add(cell);
            byGlyph.Add(cell.glyph, cell);
            Vector2Int corner = Corner(cell);
            var glyph = new TMP_SpriteGlyph((uint)code,
                new GlyphMetrics(GlyphSize, GlyphSize, 1f, GlyphSize * BaselineRatio, GlyphSize + 2f),
                new GlyphRect(corner.x + ChatEmojiImage.Padding, corner.y + ChatEmojiImage.Padding, GlyphSize, GlyphSize),
                1f, 0);
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter((uint)code, asset, glyph) { name = "" });
        }
        asset.UpdateLookupTables();
        SpriteAsset = asset;

        life = CancellationTokenSource.CreateLinkedTokenSource(Application.exitCancellationToken);
#if UNITY_EDITOR
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += life.Cancel;
#endif
        return true;
    }

    private static Vector2Int Corner(Cell cell) =>
        new Vector2Int(cell.index % CellsPerRow, cell.index / CellsPerRow) * ChatEmojiImage.CellSize;

    private static async Awaitable LoadAsync(string url, Uri uri, CancellationToken token)
    {
        byte[] pixels = null;
        string reason;
        try
        {
            await slots.WaitAsync(token);
            try
            {
                (pixels, reason) = await ReadCellAsync(url, uri, token);
            }
            finally
            {
                slots.Release();
            }
        }
        catch (Exception e)
        {
            reason = e.GetType().Name;
        }
        if (token.IsCancellationRequested)
            return;

        loading.Remove(url);
        if (pixels != null)
        {
            Place(url, pixels);
            return;
        }
        if (failed.Count < MaxFailed)
            failed.Add(url);
        if (warned.Add(reason))
            Debug.LogWarning($"[채팅] 이모티콘 그림을 받지 못해 글자로 둠 ({reason})");
    }

    private static async Task<(byte[] pixels, string reason)> ReadCellAsync(string url, Uri uri, CancellationToken token)
    {
        (byte[] file, string reason) = await Task.Run(() => ChatEmojiStore.LoadAsync(url, uri, token), token);
        if (file == null)
            return (null, reason);

        byte[] pixels = null;
        if (ChatEmojiImage.IsGif(file))
            pixels = await Task.Run(() => ChatEmojiImage.FromGif(file), token);
        else
        {
            while (decodedFrame == Time.frameCount) // 한 프레임에 하나만 푼다
                await Awaitable.NextFrameAsync(token);
            decodedFrame = Time.frameCount;
            Color32[] decoded = Decode(file, out int width, out int height);
            if (decoded != null)
                pixels = await Task.Run(() => ChatEmojiImage.Shrink(
                    MemoryMarshal.AsBytes(new ReadOnlySpan<Color32>(decoded)), width, height), token);
        }
        if (pixels != null)
            return (pixels, null);
        await Task.Run(() => ChatEmojiStore.Delete(url), token);
        return (null, "풀 수 없는 그림");
    }

    private static Color32[] Decode(byte[] file, out int width, out int height)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            bool loaded = texture.LoadImage(file);
            width = texture.width;
            height = texture.height;
            return loaded && width <= ChatEmojiImage.MaxSide && height <= ChatEmojiImage.MaxSide ? texture.GetPixels32() : null;
        }
        finally
        {
            Object.Destroy(texture);
        }
    }

    // 빈 칸이나 화면에 없는 것 중 가장 오래 안 쓴 칸에 넣는다. 모두 쓰는 중이면 버리고 글자로 둔다
    private static void Place(string url, byte[] pixels)
    {
        Cell target = null;
        foreach (Cell cell in cells)
        {
            if (cell.users == 0 && (target == null || cell.lastUsed < target.lastUsed))
                target = cell;
        }
        if (target == null)
            return;
        if (target.url != null)
            byUrl.Remove(target.url);
        target.url = url;
        target.lastUsed = ++clock;
        byUrl.Add(url, target);

        staging.SetPixelData(pixels, 0);
        staging.SetPixelData(pixels, 1, ChatEmojiImage.Mip1Offset);
        staging.Apply(false);
        Vector2Int corner = Corner(target);
        const int Size = ChatEmojiImage.CellSize;
        Graphics.CopyTexture(staging, 0, 0, 0, 0, Size, Size, atlas, 0, 0, corner.x, corner.y);
        Graphics.CopyTexture(staging, 0, 1, 0, 0, Size / 2, Size / 2, atlas, 0, 1, corner.x / 2, corner.y / 2);
        Version++;
    }
}
