using Traders.App.Rendering;
using Traders.Assets;
using Traders.Vga;

namespace Traders.App.BugReport;

/// <summary>The picture on the screen as the host shows it: video memory, start of the page and DAC.</summary>
public readonly record struct ShownPicture(ModeXMemory Vram, int DisplayStart, byte[] Dac);

/// <summary>
/// A copy of a shown picture (#486): the 4 · 16000 bytes of the page and the DAC, copied and not converted, so that taking one costs the
/// running game some microseconds; pixels and colours are only made when a report is saved.
/// </summary>
public sealed class ReportPicture
{
    private const int PlaneBytes = FramePresenter.Width * FramePresenter.Height / 4;

    private readonly byte[] _planes = new byte[4 * PlaneBytes];
    private readonly byte[] _dac = new byte[768];

    /// <summary>Display frame and retrace of the program the picture was taken in, and the host's PIT clocks then.</summary>
    public (long Frame, long Retrace, long Clocks) At { get; private set; }

    public void Take(ShownPicture shown, (long Frame, long Retrace, long Clocks) at)
    {
        At = at;
        int start = shown.DisplayStart & 0xFFFF, first = Math.Min(PlaneBytes, ModeXMemory.PlaneSize - start);
        for (int p = 0; p < 4; p++)
        {
            var target = _planes.AsSpan(p * PlaneBytes, PlaneBytes);
            shown.Vram.Planes[p].AsSpan(start, first).CopyTo(target);
            shown.Vram.Planes[p].AsSpan(0, PlaneBytes - first).CopyTo(target[first..]); // the page runs over the end of the plane
        }
        shown.Dac.AsSpan(0, 768).CopyTo(_dac);
    }

    /// <summary>Palette numbers, row by row.</summary>
    public byte[] Indices()
    {
        var pixels = new byte[4 * PlaneBytes];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = _planes[(i & 3) * PlaneBytes + (i >> 2)];
        return pixels;
    }

    /// <summary>The colours as shown (8 bits, <see cref="FramePresenter"/>).</summary>
    public byte[] Colours() => [.. _dac.Select(v => Palette.To8Bit((byte)(v & 0x3F)))];

    /// <summary>The picture in the window's pixels.</summary>
    public uint[] Rgba()
    {
        var colours = Colours();
        return [.. Indices().Select(i => Canvas.Rgb(colours[3 * i], colours[3 * i + 1], colours[3 * i + 2]))];
    }

    public byte[] ToPng() => Png.Encode(FramePresenter.Width, FramePresenter.Height, Indices(), Colours());
}
