// GIF의 첫 장면만 푼다(명세 14 e5). 길이·위치·색 번호가 하나라도 틀리면 실패다
public static class GifFirstFrame
{
    private const int HeaderBytes = 13;
    private const int MaxCodes = 4096;
    private const int MaxCodeBits = 12;
    private static readonly int[] PassStart = { 0, 4, 2, 1 };
    private static readonly int[] PassStep = { 8, 8, 4, 2 };

    public static bool TryReadSize(byte[] b, out int width, out int height)
    {
        width = height = 0;
        if (b.Length < HeaderBytes || b[0] != 'G' || b[1] != 'I' || b[2] != 'F' || b[3] != '8'
            || b[4] != '7' && b[4] != '9' || b[5] != 'a')
            return false;
        width = ReadUInt16(b, 6);
        height = ReadUInt16(b, 8);
        return width > 0 && height > 0;
    }

    // RGBA, 아래 줄부터(Unity 텍스처 순서). 첫 장면이 덮지 않은 곳은 투명이다
    public static bool TryDecode(byte[] b, int maxSide, out byte[] rgba, out int width, out int height)
    {
        rgba = null;
        if (!TryReadSize(b, out width, out height) || width > maxSide || height > maxSide)
            return false;

        int pos = HeaderBytes;
        int palette = 0;
        int colors = 0;
        if (!ReadPalette(b, b[10], ref pos, ref palette, ref colors))
            return false;

        int transparent = -1;
        while (pos + 1 < b.Length)
        {
            byte block = b[pos++];
            if (block == 0x2C)
                return TryDecodeImage(b, pos, palette, colors, transparent, width, height, out rgba);
            if (block != 0x21)
                return false;
            if (b[pos++] == 0xF9) // Graphic Control Extension
            {
                if (pos + 5 > b.Length || b[pos] != 4)
                    return false;
                transparent = (b[pos + 1] & 1) != 0 ? b[pos + 4] : -1;
            }
            if (!SkipBlocks(b, ref pos))
                return false;
        }
        return false;
    }

    private static bool TryDecodeImage(byte[] b, int pos, int palette, int colors, int transparent,
        int width, int height, out byte[] rgba)
    {
        rgba = null;
        if (pos + 9 > b.Length)
            return false;
        int left = ReadUInt16(b, pos);
        int top = ReadUInt16(b, pos + 2);
        int w = ReadUInt16(b, pos + 4);
        int h = ReadUInt16(b, pos + 6);
        byte flags = b[pos + 8];
        pos += 9;
        if (w == 0 || h == 0 || left + w > width || top + h > height)
            return false;
        if (!ReadPalette(b, flags, ref pos, ref palette, ref colors) || colors == 0 || pos >= b.Length)
            return false;

        int minBits = b[pos++];
        int end = pos;
        if (minBits < 2 || minBits > 8 || !SkipBlocks(b, ref end)) // 아래에서 pos는 여기서 확인한 end를 넘지 않는다
            return false;

        var pixels = new byte[width * height * 4];
        var prefix = new ushort[MaxCodes];
        var suffix = new byte[MaxCodes];
        var stack = new byte[MaxCodes + 1];
        int clear = 1 << minBits;
        int bits = minBits + 1;
        int next = clear + 2;
        int previous = -1;
        byte first = 0;
        int held = 0;
        int heldBits = 0;
        int blockLeft = 0;

        bool interlaced = (flags & 0x40) != 0;
        int pass = 0;
        int x = 0;
        int y = 0;
        int remaining = w * h;
        while (remaining > 0)
        {
            while (heldBits < bits)
            {
                if (blockLeft == 0)
                {
                    blockLeft = b[pos++];
                    if (blockLeft == 0)
                        return false;
                }
                held |= b[pos++] << heldBits;
                heldBits += 8;
                blockLeft--;
            }
            int code = held & ((1 << bits) - 1);
            held >>= bits;
            heldBits -= bits;

            if (code == clear)
            {
                bits = minBits + 1;
                next = clear + 2;
                previous = -1;
                continue;
            }
            if (code == clear + 1 || code > next || previous < 0 && code > clear)
                return false;

            int depth = 0;
            int walk = code;
            if (previous >= 0 && code == next)
            {
                stack[depth++] = first;
                walk = previous;
            }
            while (walk > clear)
            {
                stack[depth++] = suffix[walk];
                walk = prefix[walk];
            }
            first = (byte)walk;
            stack[depth++] = first;

            if (previous >= 0 && next < MaxCodes)
            {
                prefix[next] = (ushort)previous;
                suffix[next] = first;
                next++;
                if (next == 1 << bits && bits < MaxCodeBits)
                    bits++;
            }
            previous = code;

            while (depth > 0 && remaining > 0)
            {
                int color = stack[--depth];
                if (color != transparent)
                {
                    if (color >= colors)
                        return false;
                    int to = ((height - 1 - top - y) * width + left + x) * 4;
                    int from = palette + color * 3;
                    pixels[to] = b[from];
                    pixels[to + 1] = b[from + 1];
                    pixels[to + 2] = b[from + 2];
                    pixels[to + 3] = 255;
                }
                remaining--;
                if (++x < w)
                    continue;
                x = 0;
                y += interlaced ? PassStep[pass] : 1;
                while (interlaced && y >= h && pass < PassStart.Length - 1)
                    y = PassStart[++pass];
            }
        }
        rgba = pixels;
        return true;
    }

    private static bool ReadPalette(byte[] b, byte flags, ref int pos, ref int palette, ref int colors)
    {
        if ((flags & 0x80) == 0)
            return true;
        palette = pos;
        colors = 2 << (flags & 7);
        pos += colors * 3;
        return pos <= b.Length;
    }

    private static bool SkipBlocks(byte[] b, ref int pos)
    {
        while (pos < b.Length)
        {
            int length = b[pos++];
            if (length == 0)
                return true;
            pos += length;
        }
        return false;
    }

    private static int ReadUInt16(byte[] b, int pos) => b[pos] | b[pos + 1] << 8;
}
