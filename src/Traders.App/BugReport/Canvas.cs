namespace Traders.App.BugReport;

/// <summary>
/// Pixels the bug report window is drawn on (#486), packed as MonoGame's Color with the colour multiplied by the alpha value; the
/// host lays them over the held picture. Everything outside is cut off.
/// </summary>
public sealed class Canvas(int width, int height)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public uint[] Pixels { get; } = new uint[width * height];

    /// <summary>An opaque colour.</summary>
    public static uint Rgb(int r, int g, int b) => (uint)(r | g << 8 | b << 16) | 0xFF000000u;

    public void Set(int x, int y, uint colour)
    {
        if ((uint)x < (uint)Width && (uint)y < (uint)Height) Pixels[y * Width + x] = colour;
    }

    public void Fill(int x, int y, int width, int height, uint colour)
    {
        int left = Math.Clamp(x, 0, Width), right = Math.Clamp(x + width, left, Width);
        for (int row = Math.Max(0, y); row < Math.Min(Height, y + height); row++) Pixels.AsSpan(row * Width + left, right - left).Fill(colour);
    }

    /// <summary>A frame one pixel wide along the inside of the rectangle.</summary>
    public void Frame(int x, int y, int width, int height, uint colour)
    {
        Fill(x, y, width, 1, colour);
        Fill(x, y + height - 1, width, 1, colour);
        Fill(x, y, 1, height, colour);
        Fill(x + width - 1, y, 1, height, colour);
    }

    /// <summary>One line of text, its cells starting at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void Text(int x, int y, ReadOnlySpan<char> text, uint colour)
    {
        foreach (char c in text)
        {
            var rows = PixelFont.Rows(c);
            for (int row = 0; row < PixelFont.GlyphHeight; row++)
                for (int column = 0; column < PixelFont.GlyphWidth; column++)
                    if ((rows[row] & 0x10 >> column) != 0) Set(x + column, y + row, colour);
            x += PixelFont.CellWidth;
        }
    }

    /// <summary>A picture made smaller: every pixel the mean of the pixels it covers.</summary>
    public void Picture(int x, int y, int width, int height, ReadOnlySpan<uint> rgba, int sourceWidth, int sourceHeight)
    {
        for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
            {
                int x0 = column * sourceWidth / width, x1 = Math.Max(x0 + 1, (column + 1) * sourceWidth / width);
                int y0 = row * sourceHeight / height, y1 = Math.Max(y0 + 1, (row + 1) * sourceHeight / height);
                uint r = 0, g = 0, b = 0, n = (uint)((x1 - x0) * (y1 - y0));
                for (int sy = y0; sy < y1; sy++)
                    foreach (uint p in rgba.Slice(sy * sourceWidth + x0, x1 - x0))
                    {
                        r += p & 0xFF;
                        g += p >> 8 & 0xFF;
                        b += p >> 16 & 0xFF;
                    }
                Set(x + column, y + row, Rgb((int)(r / n), (int)(g / n), (int)(b / n)));
            }
    }
}
