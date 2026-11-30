using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Ai;
using Xunit.Abstractions;
using A = Traders.Core.Ai.RobotLineupLayout;
using L = Traders.Core.State.DgroupLayout;
using N = Traders.Core.Robots.Lineup.Lineup;
using X = Traders.Core.Robots.Lineup.LineupLayout;

namespace Traders.Tests.Robots.Lineup;

/// <summary>
/// The lineup 0535 on data segments from a real game (multi-round probe of lane aufstellung, part 2; finding
/// docs/routines/0535_000A_aufstellung.md): the states at the entries of 0535:078A, 08ED and 000A in the robot weeks 1..4 of
/// the game recorded by <see cref="RobotLineupGame"/> (four computers, cycles 1 and 2) are replayed in the RefEmu (LoadOnly
/// with the stubs of <see cref="LineupHarness"/>) and in the port; data segment, DS:10D2 and the recorded calls must match.
/// The lineup is replayed as recorded (four computers) and with one or two players made human (control types 4 and 3, keys
/// from <see cref="LineupDifferentialTests.HumanKeys"/>, recorded on the port's side and replayed in the original). Expected
/// values come only from the RefEmu.
/// </summary>
public class LineupGameStateDifferentialTests
{
    private readonly ITestOutputHelper _out;

    public LineupGameStateDifferentialTests(ITestOutputHelper output) => _out = output;

    private const ushort Seg = LineupHarness.Seg;

    private static List<RobotLineupGame.Capture> Captures(ushort entry) =>
        [.. RobotLineupGame.Recorded.Value.Where(c => c.Segment == Seg && c.Entry == entry)];

    private static void Drain(IEnumerable<FieldWait> frames)
    {
        foreach (var _ in frames) { }
    }

    // [DIFFERENTIAL] 0535:078A
    // [DIFFERENTIAL] 0535:08ED
    [GameDataFact]
    public void Panels_of_four_robot_weeks_match_the_original()
    {
        var h = new LineupHarness();
        foreach (var (entry, port) in new (ushort, Action<Dgroup, LineupRecorder>)[]
                 {
                     (0x078A, (d, o) => Drain(N.StrengthPanels(d, o))),
                     (0x08ED, (d, o) => Drain(N.PanelValues(d, o))),
                 })
        {
            var captures = Captures(entry);
            for (int w = 1; w <= RobotLineupGame.LastWeek; w++) Assert.Contains(captures, c => c.Week == w);
            foreach (var c in captures)
            {
                string label = $"{entry:X4} week {c.Week} cycle {c.Cycle}";
                h.Load(c.Data);
                var d = new Dgroup(h.Program.DataSegment());
                var rec = new LineupRecorder();
                port(d, rec);
                h.Reset();
                h.Program.CallWithBudget(10_000_000, Seg, entry);
                LineupHarness.Compare(label, h.Program.DataSegment(), d);
                h.AssertSameCalls(label, rec);
            }
        }
    }

    /// <summary>Runs 0535:000A on both sides from <paramref name="data"/>; returns the number of passes of the loop.</summary>
    private static (int Passes, int Cells) RunWhole(LineupHarness h, string label, byte[] data, int[] humans, Random keys, int wander)
    {
        h.Load(data);
        var d = new Dgroup(h.Program.DataSegment());
        var rec = new LineupRecorder { Keys = (k, ds) => LineupDifferentialTests.HumanKeys(keys, k, wander, ds, humans) };
        int frames = 0;
        foreach (var _ in N.Run(d, rec))
            Assert.True(++frames < 400_000, $"{label}: the port's lineup does not end");
        h.Reset();
        h.Keys = k => k < rec.Pressed.Count ? rec.Pressed[k] : [];
        h.Program.CallWithBudget(4_000_000_000, Seg, 0x000A);
        h.Keys = null;
        LineupHarness.Compare(label, h.Program.DataSegment(), d);
        Assert.Equal(h.Program.ReadDword(OriginalProgram.RandomStateOffset), d.U32(L.RandomSeed));
        h.AssertSameCalls(label, rec);
        return (rec.Pressed.Count, rec.Calls.Count(c => c.StartsWith(nameof(Traders.Core.Robots.Lineup.LineupEventKind.CellTile), StringComparison.Ordinal)));
    }

    // [DIFFERENTIAL] 0535:000A
    // [DIFFERENTIAL] 0535:012B
    [GameDataFact]
    public void Lineups_of_four_robot_weeks_match_the_original()
    {
        var captures = Captures(0x000A);
        for (int w = 1; w <= RobotLineupGame.LastWeek; w++) Assert.Contains(captures, c => c.Week == w);
        Assert.Contains(captures, c => c.Cycle == 1);
        Assert.Contains(captures, c => c.Cycle == 2);
        var h = new LineupHarness();
        var r = new Random(0x000A);
        foreach (var c in captures)
        {
            var (passes, cells) = RunWhole(h, $"000A week {c.Week} cycle {c.Cycle} computers", c.Data, [], r, 0);
            _out.WriteLine($"week {c.Week} cycle {c.Cycle}: four computers, {passes} passes, {cells} cells placed");
            Assert.True(cells > 0, $"week {c.Week}: the computers placed nothing");
            for (int variant = 0; variant < 5; variant++)
            {
                var data = (byte[])c.Data.Clone();
                if (variant >= 3) // other stocks of markers, parts and blocks (the recorded game buys the same every week)
                    for (int p = 0; p < 4; p++)
                        foreach (int table in new[] { L.Robot3016, L.Robot40EC, L.Robot33DC })
                            BitConverter.GetBytes((short)(r.Next(4) == 0 ? 0 : r.Next(1, 40))).CopyTo(data, table + 2 * p);
                int[] humans = variant switch
                {
                    0 => [c.Week % 4],
                    3 => [],
                    4 => [r.Next(4)],
                    _ => [.. Enumerable.Range(0, 4).OrderBy(_ => r.Next()).Take(variant)],
                };
                for (int k = 0; k < humans.Length; k++)
                {
                    data[L.IsComputer + humans[k]] = 0;
                    data[ControlReader.ControlType + humans[k]] = (byte)(k == 0 ? 4 : 3);
                }
                int wander = r.Next(0, 600);
                (passes, cells) = RunWhole(h, $"000A week {c.Week} humans {string.Join(",", humans)} wander {wander}", data, humans,
                    new Random(r.Next()), wander);
                _out.WriteLine($"week {c.Week}: humans {string.Join(",", humans)}, {passes} passes, {cells} cells placed");
            }
        }
    }

    /// <summary>The recorded lineups start as the port expects them: all players computers, the grid filled by lane feld.</summary>
    [GameDataFact]
    public void Recorded_lineups_start_with_four_computers_on_a_filled_field()
    {
        foreach (var c in Captures(0x000A))
            for (int p = 0; p < 4; p++)
            {
                Assert.Equal(1, c.Data[L.IsComputer + p]);
                int sx = c.Data[A.StartX + p], sy = c.Data[A.StartY + p];
                Assert.Equal(1, c.Data[Traders.Core.Robots.Field.BattleFieldLayout.Grid + 26 * sx + sy] / 8);
                Assert.True(c.Data[X.Placing] <= 4);
            }
    }
}
