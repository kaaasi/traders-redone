using Traders.Tests.Vga;
using static Traders.Tests.Timing.DriverCostTests;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the drawing routines of the VGA driver 23CD (#429, finding docs/routines/0D73_00D3_rechenzeit.md): for
/// random arguments (as the differential tests of <see cref="DriverDifferentialTests"/>) the instructions the port charges
/// equal those the original executes from the jump stub the game calls (23CD:069B …) to the routine's return. Interrupts
/// are masked, the test's own call is measured once and subtracted (<see cref="DriverCostTests.Overhead"/>).
/// </summary>
public class DriverRoutineCostTests
{
    private const int Calls = 40;

    private static void Check(DriverHarness h, int args, Func<int, (string What, ushort Stub, ushort[] Args, Action Port)> call)
    {
        MaskInterrupts(h);
        long overhead = Overhead(h, args);
        var diffs = new List<string>();
        for (int i = 0; i < Calls; i++)
        {
            var (what, stub, a, port) = call(i);
            long o = Original(h, stub, a) - overhead;
            long p = Port(h, port);
            if (o != p) diffs.Add($"{what} #{i}: original {o}, port {p}");
        }
        Assert.True(diffs.Count == 0, string.Join("; ", diffs));
    }

    // [DIFFERENTIAL] 23CD:31A6 – instruction count
    [GameDataFact]
    public void FillRect_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(101);
        Check(h, 4, i =>
        {
            h.RandomPage();
            h.SetColor(h.Next(0, 255));
            ushort x = h.Next(0, 319), y = h.Next(0, 199), w = h.Next(1, 90), hh = h.Next(1, 50);
            return ($"Fill({x},{y},{w},{hh})", 0x069B, [x, y, w, hh], () => h.Port.FillRect(x, y, w, hh));
        });
    }

    // [DIFFERENTIAL] 23CD:32D8 – instruction count
    [GameDataFact]
    public void Blit_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(102);
        Check(h, 6, i =>
        {
            h.RandomPage();
            ushort w = h.Next(1, 96), hh = h.Next(1, 60);
            ushort sx = h.Next(0, 320 - w), sy = h.Next(0, 256 - hh), dx = h.Next(0, 319), dy = h.Next(0, 199);
            return ($"Blit({sx},{sy},{w},{hh},{dx},{dy})", 0x06A0, [sx, sy, w, hh, dx, dy], () => h.Port.BlitAtlasToPage(sx, sy, w, hh, dx, dy));
        });
    }

    // [DIFFERENTIAL] 23CD:3A9A – instruction count
    [GameDataFact]
    public void Fixed_blit_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(103);
        Check(h, 6, i =>
        {
            ushort units = (ushort)(1 << h.Rng.Next(3)), hh = h.Next(1, 40);
            ushort sx = h.Next(0, 320 - units * 8), sy = h.Next(0, 256 - hh), dx = h.Next(0, 300), dy = h.Next(0, 199);
            return ($"Fixed({sx},{sy},{units},{hh},{dx},{dy})", 0x06D4, [sx, sy, units, hh, dx, dy],
                () => h.Port.BlitAtlasToPageFixed(sx, sy, units, hh, dx, dy));
        });
    }

    // [DIFFERENTIAL] 23CD:3386 – instruction count
    [GameDataFact]
    public void Or_blit_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(104);
        Check(h, 6, i =>
        {
            h.RandomPage();
            ushort w = h.Next(4, 96), hh = h.Next(1, 50);
            ushort sx = h.Next(0, 320 - w), sy = h.Next(0, 256 - hh), dx = h.Next(0, 319), dy = h.Next(0, 199);
            return ($"Or({sx},{sy},{w},{hh},{dx},{dy})", 0x06AA, [sx, sy, w, hh, dx, dy], () => h.Port.OrAtlasToPage(sx, sy, w, hh, dx, dy));
        });
    }

    // [DIFFERENTIAL] 23CD:3449 – instruction count
    [GameDataFact]
    public void Atlas_copy_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(105);
        Check(h, 6, i =>
        {
            ushort w = h.Next(1, 96), hh = h.Next(1, 60);
            ushort sx = h.Next(0, 320 - w), sy = h.Next(0, 256 - hh), dx = h.Next(0, 320 - w), dy = h.Next(0, 256 - hh);
            return ($"AtlasCopy({sx},{sy},{w},{hh},{dx},{dy})", 0x06AF, [sx, sy, w, hh, dx, dy], () => h.Port.CopyAtlasToAtlas(sx, sy, w, hh, dx, dy));
        });
    }

    // [DIFFERENTIAL] 23CD:351E – instruction count
    [GameDataFact]
    public void Page_copy_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(106);
        Check(h, 6, i =>
        {
            h.RandomPage();
            ushort w = h.Next(1, 96), hh = h.Next(1, 60);
            ushort sx = h.Next(0, 319), sy = h.Next(0, 199), dx = h.Next(0, 319), dy = h.Next(0, 199);
            return ($"PageCopy({sx},{sy},{w},{hh},{dx},{dy})", 0x06B4, [sx, sy, w, hh, dx, dy], () => h.Port.CopyPageToPage(sx, sy, w, hh, dx, dy));
        });
    }

    // [DIFFERENTIAL] 23CD:328E – instruction count
    [GameDataFact]
    public void Latch_copy_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(107);
        Check(h, 6, i =>
        {
            ushort w = h.Next(1, 60), hh = h.Next(1, 40), so = h.Next(0, 0x7FFF), d = h.Next(0, 0x7FFF);
            ushort ss = h.Rng.Next(2) == 0 ? (ushort)0xA000 : (ushort)0xA400, ds = h.Rng.Next(2) == 0 ? (ushort)0xA000 : (ushort)0xA400;
            return ($"Latch({so:X4}:{ss:X4},{d:X4}:{ds:X4},{w},{hh})", 0x06B9, [so, ss, d, ds, w, hh], () => h.Port.LatchCopy(so, ss, d, ds, w, hh));
        });
    }

    // [DIFFERENTIAL] 23CD:05DD – instruction count (with 23CD:31FD per character)
    [GameDataFact]
    public void Text_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(108);
        Check(h, 2, i =>
        {
            h.RandomPage();
            ushort font = (ushort)h.Rng.Next(2);
            h.SetFont(font);
            h.SetColor(h.Next(0, 255));
            int last = font == 0 ? 91 : 102;
            var text = new byte[h.Rng.Next(0, 16)];
            for (int k = 0; k < text.Length; k++) text[k] = (byte)h.Rng.Next(32, last + 1);
            ushort x = h.Next(0, 200), y = h.Next(12, 199);
            var str = text.Append((byte)0).ToArray();
            h.Original.Machine.Mem.WriteBlock((uint)DriverHarness.ScratchSeg << 4, str);
            return ($"Text({x},{y},font {font},{text.Length} chars)", 0x05DD, [x, y, 0, DriverHarness.ScratchSeg], () => h.Port.DrawText(x, y, str));
        });
    }
    // [DIFFERENTIAL] 23CD:35DF – instruction count
    [GameDataFact]
    public void Masked_blit_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(109);
        Check(h, 8, i =>
        {
            h.RandomPage();
            ushort w = h.Next(4, 96), hh = h.Next(1, 60);
            ushort sx = h.Next(0, 320 - w), sy = h.Next(0, 256 - hh), mx = h.Next(0, 304 - w), my = h.Next(0, 200 - hh);
            ushort dx = h.Next(0, 319), dy = h.Next(0, 199);
            return ($"Masked({sx},{sy},{w},{hh},{dx},{dy},{mx},{my})", 0x06A5, [sx, sy, w, hh, dx, dy, mx, my],
                () => h.Port.MaskedBlit(sx, sy, w, hh, dx, dy, mx, my));
        });
    }

    // [DIFFERENTIAL] 23CD:3CE8 – instruction count
    [GameDataFact]
    public void Mask_fill_costs_the_instructions_of_the_original()
    {
        var h = new DriverHarness(110);
        Check(h, 7, i =>
        {
            h.RandomPage();
            ushort w = h.Next(4, 96), hh = h.Next(1, 60);
            ushort mx = h.Next(0, 304 - w), my = h.Next(0, 200 - hh), dx = h.Next(0, 319), dy = h.Next(0, 199), c = h.Next(0, 255);
            return ($"MaskFill({mx},{my},{w},{hh},{dx},{dy},{c})", 0x06E3, [mx, my, w, hh, dx, dy, c], () => h.Port.MaskFill(mx, my, w, hh, dx, dy, c));
        });
    }

    // [DIFFERENTIAL] 23CD:373B – instruction count
    // [DIFFERENTIAL] 23CD:3764 – instruction count
    [GameDataFact]
    public void Pixels_cost_the_instructions_of_the_original()
    {
        var h = new DriverHarness(111);
        Check(h, 3, i =>
        {
            ushort x = h.Next(0, 319), y = h.Next(0, 199), c = h.Next(0, 255);
            return ($"SetPixel({x},{y})", 0x06D9, [x, y, c], () => h.Port.SetPixel(x, y, c));
        });
        Check(h, 2, i =>
        {
            ushort x = h.Next(0, 319), y = h.Next(0, 199);
            return ($"GetPixel({x},{y})", 0x06DE, [x, y], () => h.Port.GetPixel(x, y));
        });
    }

    // [DIFFERENTIAL] 23CD:05C3 – instruction count
    // [DIFFERENTIAL] 23CD:05B6 – instruction count
    // [DIFFERENTIAL] 23CD:05D0 – instruction count
    // [DIFFERENTIAL] 23CD:311A – instruction count
    // [DIFFERENTIAL] 23CD:30E9 – instruction count
    [GameDataFact]
    public void State_setters_cost_the_instructions_of_the_original()
    {
        var h = new DriverHarness(112);
        Check(h, 1, i =>
        {
            ushort v = (ushort)h.Rng.Next(2);
            return (i % 3) switch
            {
                0 => ("Color", (ushort)0x05C3, [v], () => h.Port.Color = v),
                1 => ("Font", (ushort)0x05B6, [v], () => h.Port.Font = v),
                _ => ("Pattern", (ushort)0x05D0, [v], () => h.Port.LinePattern = v),
            };
        });
        Check(h, 2, i =>
        {
            ushort seg = h.Rng.Next(2) == 0 ? (ushort)0xA000 : (ushort)0xA400;
            return i % 2 == 0
                ? ("Page", (ushort)0x0570, [0, seg], () => h.Port.SetDrawPage(0, seg))
                : ("Start", (ushort)0x0575, [0, seg], () => h.Port.SetDisplayStart(0, seg));
        });
    }
    // [DIFFERENTIAL] 23CD:06BE – instruction count (23CD:378B solid, 23CD:38F2 patterned)
    [GameDataFact]
    public void Lines_cost_the_instructions_of_the_original()
    {
        var h = new DriverHarness(113);
        Check(h, 4, i =>
        {
            h.RandomPage();
            h.SetLinePattern(i % 2 == 0 ? (ushort)0xFFFF : h.Next(0, 0xFFFE));
            ushort x1 = h.Next(0, 319), y1 = h.Next(0, 199), x2 = h.Next(0, 319), y2 = h.Next(0, 199);
            switch (i % 8)
            {
                case 2 or 3: x2 = x1; break;
                case 4 or 5: y2 = y1; break;
                case 6: y2 = (ushort)Math.Clamp(y1 + x2 - x1, 0, 199); break;
            }
            return ($"Line({x1},{y1},{x2},{y2}) pattern {h.Port.LinePattern:X4}", 0x06BE, [x1, y1, x2, y2], () => h.Port.DrawLine(x1, y1, x2, y2));
        });
    }
}
