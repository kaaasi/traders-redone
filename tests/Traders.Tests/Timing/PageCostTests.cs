using Traders.Tests.Vga;
using Traders.Vga.Layers;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the page routines 0B67 and the page flip 21FD:051F (#429, finding docs/routines/0D73_00D3_rechenzeit.md):
/// for random page set-ups (as <see cref="PageLayerTests"/>) the instructions the port charges equal those the original
/// executes outside its retrace waits (0D73:00D3 up to its retf, <see cref="DriverCostTests.WaitFreeCounter"/>), interrupts
/// masked, the test's call subtracted.
/// </summary>
public class PageCostTests
{
    private const ushort Pages = 0x0B67, Palettes = 0x21FD;

    private static void SetUpPages(LayerHarness h)
    {
        h.WriteDwordBoth(GraphicsLayers.Page0, 0xA000_0000);
        h.WriteDwordBoth(GraphicsLayers.Page1, 0xA400_0000);
        h.WriteWordBoth(GraphicsLayers.ShownPage, h.Rng.Next(3) switch { 0 => 0, 1 => 1, _ => h.Next(2, 0xFFFF) });
        h.WriteWordBoth(GraphicsLayers.DrawHidden, h.Rng.Next(3) switch { 0 => 0, 1 => 1, _ => h.Next(2, 0xFFFF) });
        h.WriteWordBoth(GraphicsLayers.DrawPageIndex, h.Next(0, 1));
        h.WriteBoth(GraphicsLayers.NoFlipWait, [(byte)(h.Rng.Next(3) == 0 ? h.Next(1, 255) : 0)]);
        h.WriteBoth(GraphicsLayers.SlowFlip, [(byte)(h.Rng.Next(3) == 0 ? h.Next(1, 255) : 0)]);
        uint[] numbers = [1, 2, 0, 3, 0x0001_0001];
        bool usual = h.Rng.Next(2) == 0;
        h.WriteDwordBoth(GraphicsLayers.PageNumbers, usual ? 1 : numbers[h.Rng.Next(numbers.Length)]);
        h.WriteDwordBoth(GraphicsLayers.PageNumbers + 4, usual ? 2 : numbers[h.Rng.Next(numbers.Length)]);
    }

    // [DIFFERENTIAL] 0B67:0196 – instruction count (and 01B5, 01D4, 0206, 016B, 028F, 0238, 0299)
    // [DIFFERENTIAL] 21FD:051F – instruction count, also as steps (FlipPagesSteps)
    // [DIFFERENTIAL] 21FD:0185 – instruction count
    [GameDataFact]
    public void Page_routines_cost_the_instructions_of_the_original()
    {
        var h = new LayerHarness(429);
        h.Original.Machine.Out8(0x21, 0xFF);
        var counter = new DriverCostTests.WaitFreeCounter(h);
        var m = h.Original.Machine;
        var overhead = new Dictionary<int, long>();
        long Overhead(int args)
        {
            if (overhead.TryGetValue(args, out long o)) return o;
            long before = m.Cpu.InstructionCount;
            h.Call(0x23CD, 0x056B, new ushort[args]);
            return overhead[args] = m.Cpu.InstructionCount - before - 17;
        }
        uint[] values = [0, 1, 2, 3, 0x0001_0001, 0x0002_0000, 0xFFFF_FFFF];
        var diffs = new List<string>();
        for (int i = 0; i < 200; i++)
        {
            if (i % 6 == 0) SetUpPages(h);
            ushort segment = Pages, offset;
            ushort[] args = [];
            Action<GraphicsLayers> port;
            switch (h.Rng.Next(10))
            {
                case 0: (offset, port) = ((ushort)0x0196, l => l.ShowPage0()); break;
                case 1: (offset, port) = ((ushort)0x01B5, l => l.ShowPage1()); break;
                case 2: (offset, port) = ((ushort)0x01D4, l => l.DrawOnShownPage()); break;
                case 3: (offset, port) = ((ushort)0x0206, l => l.DrawOnHiddenPage()); break;
                case 4: (offset, port) = ((ushort)0x016B, l => l.FlipShownPage()); break;
                case 5: (offset, port) = ((ushort)0x028F, l => l.WaitForRetrace()); break;
                case 6:
                {
                    uint draw = values[h.Rng.Next(values.Length)], show = values[h.Rng.Next(values.Length)];
                    (offset, args, port) = ((ushort)0x0238, [(ushort)draw, (ushort)(draw >> 16), (ushort)show, (ushort)(show >> 16)],
                        l => l.SelectPages(draw, show));
                    break;
                }
                case 7:
                {
                    ushort direction = h.Rng.Next(2) == 0 ? (ushort)1 : h.Next(0, 3);
                    (offset, args, port) = ((ushort)0x0299, [direction], l => l.CopyPage(direction));
                    break;
                }
                case 8:
                {
                    bool steps = h.Rng.Next(2) == 0;
                    (segment, offset, port) = (Palettes, (ushort)0x051F, l =>
                    {
                        if (steps) foreach (int _ in l.FlipPagesSteps()) { }
                        else l.FlipPages();
                    });
                    break;
                }
                default:
                {
                    ushort n = h.Next(0, 5);
                    (segment, offset, args, port) = (Palettes, (ushort)0x0185, [n, 0], l => l.WaitRetraces(n));
                    break;
                }
            }
            long o = counter.Call(segment, offset, args) - Overhead(args.Length);
            long before = h.Port.Driver.Instructions;
            port(h.Port);
            long p = h.Port.Driver.Instructions - before;
            if (o != p) diffs.Add($"{segment:X4}:{offset:X4}({string.Join(",", args.Select(a => a.ToString("X")))}) #{i}: original {o}, port {p}");
            h.AssertScreenEqual($"{segment:X4}:{offset:X4} #{i}");
        }
        Assert.True(diffs.Count == 0, string.Join("\n", diffs));
    }
}
