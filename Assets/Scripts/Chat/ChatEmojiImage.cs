using System;

// 이모티콘 그림 검사와 칸 크기로 줄이기(명세 14 e3·e5·e6). 메인 스레드 밖에서 부른다
public static class ChatEmojiImage
{
    public const int MaxFileBytes = 1024 * 1024;
    public const int MaxSide = 1024;
    public const int CellSize = 64;
    public const int Padding = 2; // 밉 1에서도 옆 칸과 1픽셀 떨어진다
    public const int Mip1Offset = CellSize * CellSize * 4;
    private const int Mip1Size = CellSize / 2;
    private const int CellBytes = Mip1Offset + Mip1Size * Mip1Size * 4;

    public static bool IsGif(byte[] file) => GifFirstFrame.TryReadSize(file, out _, out _);

    // 그림을 풀기 전에 크기와 머리 부분으로 확인한다
    public static bool IsAllowed(byte[] file) =>
        file.Length <= MaxFileBytes
        && (GifFirstFrame.TryReadSize(file, out int width, out int height)
            || SpaceImageStore.TryReadSize(file, out width, out height))
        && width <= MaxSide && height <= MaxSide;

    // 풀 수 없으면 null
    public static byte[] FromGif(byte[] file) =>
        GifFirstFrame.TryDecode(file, MaxSide, out byte[] rgba, out int width, out int height)
            ? Shrink(rgba, width, height)
            : null;

    // 비율을 지켜 칸 가운데에 맞춘다. 결과는 RGBA로 밉 0 뒤에 밉 1이 이어진다
    public static byte[] Shrink(ReadOnlySpan<byte> rgba, int width, int height)
    {
        const int Inner = CellSize - Padding * 2;
        float scale = (float)Inner / Math.Max(width, height);
        int w = Math.Max(1, (int)Math.Round(width * scale));
        int h = Math.Max(1, (int)Math.Round(height * scale));
        int left = (CellSize - w) / 2;
        int bottom = (CellSize - h) / 2;
        var cell = new byte[CellBytes];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                Average(rgba, width, (float)x * width / w, (float)(x + 1) * width / w, (float)y * height / h,
                    (float)(y + 1) * height / h, height, cell, ((bottom + y) * CellSize + left + x) * 4);
        }
        for (int y = 0; y < Mip1Size; y++)
        {
            for (int x = 0; x < Mip1Size; x++)
                Average(cell, CellSize, x * 2, x * 2 + 2, y * 2, y * 2 + 2, CellSize, cell, Mip1Offset + (y * Mip1Size + x) * 4);
        }
        FillTransparent(cell, 0, CellSize);
        FillTransparent(cell, Mip1Offset, Mip1Size);
        return cell;
    }

    // 투명한 픽셀의 색이 섞이지 않게 알파를 곱해 평균한다
    private static void Average(ReadOnlySpan<byte> source, int width, float x0, float x1, float y0, float y1, int height,
        byte[] target, int to)
    {
        float r = 0f, g = 0f, b = 0f, a = 0f, area = 0f;
        for (int y = (int)y0; y < y1 && y < height; y++)
        {
            float rows = Math.Min(y + 1, y1) - Math.Max(y, y0);
            for (int x = (int)x0; x < x1 && x < width; x++)
            {
                float weight = rows * (Math.Min(x + 1, x1) - Math.Max(x, x0));
                int from = (y * width + x) * 4;
                float alpha = weight * source[from + 3];
                r += alpha * source[from];
                g += alpha * source[from + 1];
                b += alpha * source[from + 2];
                a += alpha;
                area += weight;
            }
        }
        if (a <= 0f)
            return;
        target[to] = ToByte(r / a);
        target[to + 1] = ToByte(g / a);
        target[to + 2] = ToByte(b / a);
        target[to + 3] = ToByte(a / area);
    }

    // 가장자리를 섞어 읽을 때 검은 테두리가 생기지 않게 투명한 픽셀에 이웃 색을 넣는다
    private static void FillTransparent(byte[] cell, int offset, int size)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int to = offset + (y * size + x) * 4;
                if (cell[to + 3] != 0)
                    continue;
                int r = 0, g = 0, b = 0, count = 0;
                for (int ny = Math.Max(0, y - 1); ny <= y + 1 && ny < size; ny++)
                {
                    for (int nx = Math.Max(0, x - 1); nx <= x + 1 && nx < size; nx++)
                    {
                        int from = offset + (ny * size + nx) * 4;
                        if (cell[from + 3] == 0)
                            continue;
                        r += cell[from];
                        g += cell[from + 1];
                        b += cell[from + 2];
                        count++;
                    }
                }
                if (count == 0)
                    continue;
                cell[to] = (byte)(r / count);
                cell[to + 1] = (byte)(g / count);
                cell[to + 2] = (byte)(b / count);
            }
        }
    }

    private static byte ToByte(float value) => (byte)Math.Min(255f, value + 0.5f);
}
