using Traders.Core;
using Traders.Core.Robots.Field;
using Traders.Core.State;
using Traders.Presentation.Robots;
using Traders.Tests.Field;
using Traders.Tests.Robots;
using Traders.Tests.Robots.Field;
using Traders.Vga;
using Traders.Vga.Layers;

namespace Traders.Tests.Presentation.Robots;

/// <summary>
/// The picture of the battle field 1E7E:0004 against the original: both sides start from the snapshot at the entry of 0004
/// in four robot weeks of a running game (<see cref="RobotFieldStates"/>). The original runs on to 150F:012E; the port builds
/// the field in the core (<see cref="BattleField.Build"/>) and plays the commands through <see cref="FieldScene"/> on the
/// snapshot's VRAM, atlas, driver registers and DAC (<see cref="FieldSceneHarness.DriverFrom"/>). 0004 has no retrace wait,
/// so its one frame ends at its return: there the command list (pointer, count, entries), all four VRAM planes, the
/// display start and the DAC must be equal.
/// </summary>
public class FieldSceneDifferentialTests
{
    private const int ListStart = GraphicsLayers.ListPointer, ListLength = 6 + 100 * GraphicsLayers.EntrySize;

    private sealed record Picture(byte[][] Planes, ushort Start, byte[] Dac, byte[] List);

    private static Picture Port(int k, Func<IReadOnlyList<FieldCommand>, IEnumerable<FieldCommand>>? mutate = null)
    {
        var o = RobotFieldStates.Resume(k);
        var driver = FieldSceneHarness.DriverFrom(o);
        var dac = new VgaDac();
        o.Machine.Vga.Dac.CopyTo(dac.Registers, 0);
        var layers = new GraphicsLayers(driver, o.DataSegment(), dac, new RetraceCounter())
            { DataSegment = o.Dgroup, OtherMemory = new FieldSceneHarness.MachineMemory(o.Machine.Mem) };
        var core = new Dgroup(o.DataSegment()[..DgroupLayout.Size]);
        var random = new OriginalRandom(new RecordedClock([]), core.U32(DgroupLayout.RandomSeed));
        var commands = new List<FieldCommand>();
        PortTimeLimit.Run(() => BattleField.Build(core, random, commands), "1E7E:0004"); // abort guard (#312)
        new FieldScene(layers).Play(mutate is null ? commands : mutate(commands));
        return new Picture(driver.Vram.Planes.Select(p => (byte[])p.Clone()).ToArray(), driver.DisplayStart,
            (byte[])dac.Registers.Clone(), layers.Ds.AsSpan(ListStart, ListLength).ToArray());
    }

    private static Picture Original(int k)
    {
        var o = RobotFieldStates.Resume(k);
        Assert.True(o.RunToRoutine(0x150F, 0x012E, 60), "150F:012E not reached");
        var vga = o.Machine.Vga;
        return new Picture(vga.Planes.Select(p => (byte[])p.Clone()).ToArray(), (ushort)vga.StartAddress, (byte[])vga.Dac.Clone(),
            o.Machine.Mem.ReadBlock(o.Dgroup, (ushort)ListStart, ListLength));
    }

    private static string? Difference(Picture original, Picture port)
    {
        int l = original.List.AsSpan().CommonPrefixLength(port.List);
        if (l < original.List.Length) return $"command list DS:{ListStart + l:X4} original {original.List[l]:X2} port {port.List[l]:X2}";
        if (original.Start != port.Start) return $"display start original {original.Start:X4} port {port.Start:X4}";
        for (int p = 0; p < 4; p++)
        {
            int i = original.Planes[p].AsSpan().CommonPrefixLength(port.Planes[p]);
            if (i < original.Planes[p].Length)
                return $"plane {p} offset {i:X4} (page {i / 0x4000}, x {i % 0x4000 % 80 * 4 + p}, y {i % 0x4000 / 80}) " +
                       $"original {original.Planes[p][i]:X2} port {port.Planes[p][i]:X2}";
        }
        int d = original.Dac.AsSpan().CommonPrefixLength(port.Dac);
        return d < original.Dac.Length ? $"DAC {d / 3}.{d % 3} original {original.Dac[d]:X2} port {port.Dac[d]:X2}" : null;
    }

    [GameDataFact]
    public void Field_picture_of_four_robot_weeks_is_pixel_exact()
    {
        for (int k = 0; k < RobotFieldStates.Weeks; k++)
        {
            var original = Original(k);
            var port = Port(k);
            string? diff = Difference(original, port);
            Assert.True(diff is null, $"robot week {k}: {diff}");
        }
    }

    /// <summary>Counter-check: one visible cell left out or the page copied from the other page make the picture differ.</summary>
    [GameDataFact]
    public void A_missing_or_swapped_command_changes_the_picture()
    {
        var original = Original(0);
        // the last cell before the robots' list (an obstacle or an edge, drawn after everything below it)
        Assert.NotNull(Difference(original, Port(0, c =>
        {
            int robots = c.Select((x, i) => (x, i)).Last(t => t.x.Kind == FieldCommandKind.ClearList).i;
            int drop = c.Select((x, i) => (x, i)).Last(t => t.i < robots && t.x.Kind == FieldCommandKind.Blit8).i;
            return c.Where((_, i) => i != drop);
        })));
        // the page copy 0A96:0C3F from the other page
        Assert.NotNull(Difference(original, Port(0, c => c.Select(x =>
            x.Kind == FieldCommandKind.CopyGamePage ? x with { A = (ushort)(x.A ^ 1) } : x))));
    }
}
