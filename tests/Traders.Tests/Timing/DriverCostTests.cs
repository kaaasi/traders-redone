using Traders.Tests.Vga;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the driver routines (#429, finding docs/routines/0D73_00D3_rechenzeit.md): the instructions the port
/// charges for a routine (<see cref="Traders.Vga.ModeXDriver.Instructions"/>) equal those the original executes from the
/// routine's entry to its return, for the same arguments and data. The call of the test (stub and argument pushes in the
/// RefEmu) is measured once with an empty routine and subtracted.
/// </summary>
public class DriverCostTests
{
    /// <summary>Instructions of <see cref="DriverHarness.CallOriginal"/> around the routine: far call stub, pushes, retf.</summary>
    internal static long Overhead(DriverHarness h, int args)
    {
        // 23CD:056B is "jmp far [cs:04]" to 23CD:30D1 (16 instructions with its retf): 1 + 16 inside the routine
        long before = h.Original.Machine.Cpu.InstructionCount;
        h.CallOriginal(0x056B, new ushort[args]);
        return h.Original.Machine.Cpu.InstructionCount - before - 17;
    }

    /// <summary>No timer or keyboard interrupt inside a measured call (PIC mask): only the routine's own instructions count.</summary>
    internal static void MaskInterrupts(DriverHarness h) => h.Original.Machine.Out8(0x21, 0xFF);

    internal static long Original(DriverHarness h, ushort offset, params ushort[] args)
    {
        long before = h.Original.Machine.Cpu.InstructionCount;
        h.CallOriginal(offset, args);
        return h.Original.Machine.Cpu.InstructionCount - before;
    }

    internal static long Port(DriverHarness h, Action a)
    {
        long before = h.Port.Instructions;
        a();
        return h.Port.Instructions - before;
    }

    // [DIFFERENTIAL] 23CD:06E9 – instruction count of drawing the moving objects
    // [DIFFERENTIAL] 23CD:071C – instruction count of restoring them
    [GameDataFact]
    public void Moving_objects_cost_the_instructions_of_the_original()
    {
        var h = new DriverHarness(429);
        MaskInterrupts(h);
        var objects = h.SetUpObjects();
        long overhead = Overhead(h, 1);
        var diffs = new List<string>();
        for (int i = 0; i < 40; i++)
        {
            h.RandomPage();
            ushort page = (ushort)h.Rng.Next(2);
            h.MoveObjects(objects, i);
            if (h.Rng.Next(3) != 0)
            {
                long o = Original(h, 0x071C, page) - overhead;
                long p = Port(h, () => h.Port.RestoreObjects(page, objects));
                if (o != p) diffs.Add($"R{o - p}/{objects.Count(x => x.Restore[page].Valid != 0 || x.Restore[page].Plane != 0)}");
            }
            long od = Original(h, 0x06E9, page) - overhead;
            long pd = Port(h, () => h.Port.DrawObjects(page, objects));
            if (od != pd) diffs.Add($"D{od - pd}/{objects.Count(x => x.Active != 0)}");
        }
            Assert.True(diffs.Count == 0, string.Join(" ", diffs));
    }

    /// <summary>
    /// Instructions of calls in the RefEmu without the retrace waits inside them (from the entry of 0D73:00D3 to its end at
    /// 00F7, the retf excluded): the work the port charges.
    /// </summary>
    internal sealed class WaitFreeCounter
    {
        private readonly LayerHarness _h;
        private long _waiting, _entered;

        public WaitFreeCounter(LayerHarness h)
        {
            _h = h;
            ushort seg = h.Original.Segment(0x0D73);
            h.Original.Machine.AddCodeHook(seg, 0x00D3, mm => _entered = mm.Cpu.InstructionCount);
            h.Original.Machine.AddCodeHook(seg, 0x00F7, mm => _waiting += mm.Cpu.InstructionCount - _entered);
        }

        public long Call(ushort segment, ushort offset, params ushort[] args)
        {
            var m = _h.Original.Machine;
            long before = m.Cpu.InstructionCount, waited = _waiting;
            _h.Call(segment, offset, args);
            return m.Cpu.InstructionCount - before - (_waiting - waited);
        }
    }

    // [DIFFERENTIAL] 21FD:03EB – instruction count of the blend (2295:00C5 and 27C6:042E included, its retrace wait not)
    [GameDataFact]
    public void Blend_costs_the_instructions_of_the_original()
    {
        foreach (ushort mode in new ushort[] { 1, 0 })
        {
            var h = new LayerHarness(429 + mode, mode);
            MaskInterrupts(h.Driver);
            long overhead = Overhead(h.Driver, 2);
            var counter = new WaitFreeCounter(h);
            var diffs = new List<string>();
            for (int i = 0; i < 24; i++)
            {
                h.Randomize(Traders.Vga.Layers.GraphicsLayers.BasePalette, 768);
                ushort rgb = (ushort)h.Rng.Next(0x10000), steps = i switch { 0 => 0, 1 => 7, 2 => 0x20, 3 => 0xFFFF, _ => h.Next(0, 31) };
                long o = counter.Call(0x21FD, 0x03EB, rgb, steps) - overhead;
                long p = Port(h.Driver, () => h.Port.Blend(rgb, steps));
                if (o != p) diffs.Add($"mode {mode} #{i}: o {o} p {p} rgb {rgb:X4} steps {steps}");
            }
            Assert.True(diffs.Count == 0, string.Join(" ", diffs));
        }
    }
}
