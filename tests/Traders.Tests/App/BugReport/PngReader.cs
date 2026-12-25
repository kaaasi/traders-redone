using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Traders.Tests.App.BugReport;

/// <summary>Reads a palette PNG as the specification has it, checksums included; shares nothing with the writer of the host.</summary>
internal static class PngReader
{
    public static (int Width, int Height, byte[] Indices, byte[] Palette) Read(byte[] file)
    {
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], file[..8]);
        int width = 0, height = 0, at = 8;
        byte[] palette = [];
        var data = new MemoryStream();
        var names = new List<string>();
        while (at < file.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            string name = Encoding.ASCII.GetString(file, at + 4, 4);
            var content = file.AsSpan(at + 8, length);
            Assert.Equal(Crc(file.AsSpan(at + 4, length + 4)), BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at + 8 + length)));
            names.Add(name);
            if (name == "IHDR")
            {
                (width, height) = (BinaryPrimitives.ReadInt32BigEndian(content), BinaryPrimitives.ReadInt32BigEndian(content[4..]));
                Assert.Equal([8, 3, 0, 0, 0], content[8..].ToArray()); // 8 bits, palette, deflate, adaptive filter, not interlaced
            }
            else if (name == "PLTE") palette = content.ToArray();
            else if (name == "IDAT") data.Write(content);
            at += length + 12;
        }
        Assert.Equal(["IHDR", "PLTE", "IDAT", "IEND"], names.Distinct());
        data.Position = 0;
        using var zlib = new ZLibStream(data, CompressionMode.Decompress);
        var raw = new MemoryStream();
        zlib.CopyTo(raw);
        Assert.Equal((width + 1) * height, raw.Length);
        var indices = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            Assert.Equal(0, raw.GetBuffer()[y * (width + 1)]); // no filter
            Array.Copy(raw.GetBuffer(), y * (width + 1) + 1, indices, y * width, width);
        }
        return (width, height, indices, palette);
    }

    /// <summary>The colours of the pixels, packed as the window's.</summary>
    public static uint[] Colours(byte[] file)
    {
        var (_, _, indices, palette) = Read(file);
        return [.. indices.Select(i => palette[3 * i] | (uint)palette[3 * i + 1] << 8 | (uint)palette[3 * i + 2] << 16 | 0xFF000000u)];
    }

    /// <summary>CRC-32 bit by bit.</summary>
    private static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }
}
