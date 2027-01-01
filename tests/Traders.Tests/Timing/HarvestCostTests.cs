using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.Tests.Harvest;
using C = Traders.Core.Field.FieldCursor;
using F = Traders.Core.Field.FieldGrid;
using H = Traders.Core.Harvest.Harvest;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the harvest 22A3:02D3 (#429 A063, rechenzeit-folge part 2): for the random states of
/// <see cref="HarvestDifferentialTests"/> the instructions the harvest's routines charge equal those the original executes from
/// entry to return (RefEmu, interrupts masked, the test's call subtracted as in <see cref="LogicCostTests.Count"/>). The
/// harness replaces the drawing routines, the output layers, sound, controls and the pause check by a far return (one
/// instruction per call subtracted); where the port charges such a routine itself (21FD:060D, 21FD:0245, 21A7:0054) its count
/// is taken off the port's side.
/// </summary>
public class HarvestCostTests
{
    private static (long Original, long Port) Measure(HarvestDifferentialTests.Harness h, ushort seg, ushort off, ushort[] args,
        Action<Dgroup, HarvestDifferentialTests.Recorder> port)
    {
        var d = new Dgroup(h.Program.DataSegment());
        var cost = new LogicCost();
        port(d, new HarvestDifferentialTests.Recorder(h) { Cost = cost });
        h.Calls.Clear();
        h.Filled = 0;
        long n = LogicCostTests.Count(h.Program, seg, off, args);
        // the replaced routines' far return each; the traced ones run in the original
        long stubs = h.Calls.Count(c => !c.StartsWith("ShowObject(") && !c.StartsWith("DrawBorder(") && !c.StartsWith("TypeLines(")) - h.Filled;
        return (n - stubs, cost.Instructions);
    }

    /// <summary>The harness with the call overhead of <see cref="LogicCostTests.Count"/> calibrated before its stubs (21FD:0245 is one).</summary>
    private static HarvestDifferentialTests.Harness NewHarness()
    {
        var p = Traders.RefEmu.OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        LogicCostTests.Count(p, 0x21FD, 0x0245, []);
        return new HarvestDifferentialTests.Harness(p);
    }

    // [DIFFERENTIAL] 22A3:04F7 – instruction count (with 22A3:0806 and 0609:21BA)
    // [DIFFERENTIAL] 22A3:062E – instruction count (with 04DA, 07C2, 082F, 0874)
    // [DIFFERENTIAL] 22A3:04B1 – instruction count (with 04F7, 04DA)
    [GameDataFact]
    public void Collection_routines_cost_the_instructions_of_the_original()
    {
        var h = NewHarness();
        var r = new Random(0x0426);
        var wrong = new List<string>();
        for (int n = 0; n < 3000; n++)
        {
            HarvestDifferentialTests.Arrange(h, r);
            var (a, b) = Measure(h, 0x22A3, 0x04F7, [], (d, rec) => H.NextField(d, rec));
            if (a != b) wrong.Add($"04F7 case {n}: original {a}, port {b}");
            HarvestDifferentialTests.Arrange(h, r);
            int pl = (sbyte)h.Program.ReadByte(F.CurrentPlayer);
            if (r.Next(8) != 0)
            {
                h.Program.WriteByte((ushort)(C.CursorX + pl), (byte)r.Next(0, 9));
                h.Program.WriteByte((ushort)(C.CursorY + pl), (byte)r.Next(0, 6));
            }
            int x = (sbyte)h.Program.ReadByte((ushort)(C.CursorX + pl)), y = (sbyte)h.Program.ReadByte((ushort)(C.CursorY + pl));
            int amount = h.Program.ReadByte((ushort)(H.Yield + x * 0x1A + y));
            if (r.Next(2) == 0) h.Program.WriteWord((ushort)(H.Counter + 2 * pl), (ushort)(amount / 2 + r.Next(-1, 2)));
            (a, b) = Measure(h, 0x22A3, 0x062E, [], (d, rec) => H.Collect(d, rec));
            if (a != b) wrong.Add($"062E case {n}: original {a}, port {b}");
            HarvestDifferentialTests.Arrange(h, r);
            (a, b) = Measure(h, 0x22A3, 0x04B1, [], (d, rec) => H.Advance(d, rec));
            if (a != b) wrong.Add($"04B1 case {n}: original {a}, port {b}");
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
    }

    // [DIFFERENTIAL] 0A69:0288 – instruction count (with 0243, 01AD and strlen 0000:42E5)
    [GameDataFact]
    public void Typewriter_costs_the_instructions_of_the_original()
    {
        var h = NewHarness();
        var r = new Random(0x0288);
        var wrong = new List<string>();
        for (int n = 0; n < 300; n++)
        {
            HarvestDifferentialTests.Arrange(h, r);
            short weather = (sbyte)h.Program.ReadByte(L.Weather);
            short lines = (short)(H.WeatherLines + weather * 12);
            short count = (short)r.Next(-1, 4), wait = (short)r.Next(-1, 7);
            var d0 = new Dgroup(h.Program.DataSegment());
            // the port charges 21FD:060D (5 + 3), 21FD:0245 (6) and the key click 21A7:0054 per character; replaced in the original
            long chars = 0, clicks = 0;
            var rec0 = new HarvestDifferentialTests.Recorder(h);
            for (int i = 0; i < count; i++)
            {
                ushort o = d0.U16((ushort)(lines + 4 * i)), s = d0.U16((ushort)(lines + 4 * i + 2));
                if (o == 0 && s == 0) continue;
                var text = rec0.FarString(o, s);
                chars += text.Length;
                clicks += text.Count(ch => ch != (byte)' ');
            }
            var (a, b) = Measure(h, 0x0A69, 0x0288, [0, 0x14, 0x140, (ushort)lines, h.Program.Dgroup, (ushort)count, 9, (ushort)wait],
                (d, rec) =>
                {
                    foreach (var _ in H.TypeLines(d, rec, 0, 0x14, 0x140, lines, count, 9, wait)) { }
                });
            b -= chars * (5 + 3 + Traders.Core.Field.Planting.PauseCheckCost) + clicks * SoundCost.Effect(d0);
            if (a != b) wrong.Add($"case {n} (count {count}, {chars} characters): original {a}, port {b}");
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");
    }
}
