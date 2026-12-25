using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Traders.App.BugReport;

/// <summary>
/// Writes a palette picture as PNG (ISO/IEC 15948, colour type 3, 8 bits, no filter) with nothing but the class library (#486). The
/// pixels stay palette numbers, the palette holds the 8-bit colours the window shows, so the file is the displayed picture unchanged.
/// </summary>
public static class Png
{
    private static readonly uint[] CrcTable = [.. Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int bit = 0; bit < 8; bit++) c = (c & 1) != 0 ? 0xEDB88320u ^ c >> 1 : c >> 1;
        return c;
    })];

    /// <param name="indices">Palette numbers, row by row.</param>
    /// <param name="palette">256 colours, 3 bytes each (red, green, blue).</param>
    public static byte[] Encode(int width, int height, ReadOnlySpan<byte> indices, ReadOnlySpan<byte> palette)
    {
        if (indices.Length != width * height) throw new ArgumentException("Need width · height pixels.", nameof(indices));
        if (palette.Length != 768) throw new ArgumentException("Need 256 colours.", nameof(palette));
        var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;
        header[9] = 3;
        header[10..].Clear();
        Chunk(file, "IHDR", header);
        Chunk(file, "PLTE", palette);
        var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            for (int y = 0; y < height; y++)
            {
                zlib.WriteByte(0);
                zlib.Write(indices.Slice(y * width, width));
            }
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    private static void Chunk(Stream file, string type, ReadOnlySpan<byte> data)
    {
        var name = Encoding.ASCII.GetBytes(type);
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        file.Write(word);
        file.Write(name);
        file.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(word, ~Crc(Crc(uint.MaxValue, name), data));
        file.Write(word);
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data) crc = CrcTable[(byte)(crc ^ b)] ^ crc >> 8;
        return crc;
    }
}
