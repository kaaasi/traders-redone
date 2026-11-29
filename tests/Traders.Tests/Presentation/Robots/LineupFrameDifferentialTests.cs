using Traders.Core.Input;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;
using H = Traders.Tests.Presentation.Robots.LineupFrameHarness;

namespace Traders.Tests.Presentation.Robots;

/// <summary>
/// The lineup 0535 frame by frame against the original (R10 lane aufstellung, part 3; finding
/// docs/routines/0535_000A_aufstellung.md): data segment, frame counter, random calls and picture (VRAM planes, DAC, CRTC start)
/// at every retrace of the strength panels 0535:078A, the panel values 0535:08ED and the lineup 0535:000A in robot weeks with
/// cycle 1 and 2, with four computers and with human players (<see cref="LineupFrameHarness"/>). Expected values come only
/// from the RefEmu.
/// </summary>
public class LineupFrameDifferentialTests
{
    private readonly ITestOutputHelper _out;

    public LineupFrameDifferentialTests(ITestOutputHelper output) => _out = output;

    private void Report(string label, H.Result r) =>
        _out.WriteLine($"{label}: {r.Retraces} retraces, {r.PicturesCompared} pictures compared ({r.DistinctPictures} distinct), " +
                       $"{r.CellsPlaced} cells placed, {r.HumanKeyChanges} key changes");

    // [DIFFERENTIAL] 0535:078A
    // [DIFFERENTIAL] 0535:07CA
    // [DIFFERENTIAL] 0535:08ED
    // [DIFFERENTIAL] 0EDE:1EA8
    // [DIFFERENTIAL] 0EDE:1F3F
    [GameDataFact]
    public void Panels_match_the_original_frame_by_frame()
    {
        foreach (int week in H.Weeks)
            foreach (ushort entry in new ushort[] { 0x078A, 0x08ED })
            {
                var r = H.Run(new H.Script(entry, week, [], []));
                Report($"{entry:X4} week {week}", r);
                Assert.True(r.Retraces >= 2, "21FD:060D flips");
            }
    }

    // [DIFFERENTIAL] 0535:000A
    // [DIFFERENTIAL] 0535:012B
    // [DIFFERENTIAL] 0535:0B8D
    [GameDataFact]
    public void Lineup_of_four_computers_matches_the_original_frame_by_frame()
    {
        foreach (int week in H.Weeks)
            foreach (byte? weather in new byte?[] { null, (byte)(week == 1 ? 3 : 5) }) // 0535:0B8D: weather colours 3 and 5
            {
                var r = H.Run(new H.Script(0x000A, week, [], weather is { } w ? [(L.Weather, [w])] : []));
                Report($"000A week {week} computers weather {weather?.ToString() ?? "as played"}", r);
                Assert.True(r.CellsPlaced > 0, "the computers placed nothing");
                Assert.True(r.DistinctPictures > 10, "the picture hardly changed");
            }
    }

    // [DIFFERENTIAL] 0535:000A
    // [DIFFERENTIAL] 0535:012B
    // [DIFFERENTIAL] 0535:041F
    [GameDataFact]
    public void Lineup_with_humans_matches_the_original_frame_by_frame()
    {
        var stocks = new (int, byte[])[]
        {
            (L.Robot3016, [3, 0, 0, 0, 12, 0, 1, 0]), (L.Robot40EC, [5, 0, 0, 0, 2, 0, 30, 0]), (L.Robot33DC, [2, 0, 7, 0, 0, 0, 1, 0]),
        };
        H.Script[] scripts =
        [
            new(0x000A, 1, [(0, 4)], [], Wander: 300, Seed: 1),
            new(0x000A, 2, [(2, 4), (1, 3)], stocks, Wander: 600, Seed: 2),
            new(0x000A, 1, [(3, 3), (0, 4)], stocks, Wander: 200, Seed: 3),
        ];
        foreach (var s in scripts)
        {
            var r = H.Run(s);
            Report($"000A week {s.Week} humans {string.Join(",", s.Humans.Select(h => $"{h.Player}/{h.Control}"))}", r);
            Assert.True(r.HumanKeyChanges > 10, "the humans pressed hardly any keys");
        }
    }

    /// <summary>The comparison catches a flip left out, the objects not drawn, a wrong colour and a frame too many.</summary>
    [GameDataFact]
    public void Mutations_of_the_port_are_caught()
    {
        foreach (var (entry, mutation) in new (ushort, H.Mutation)[]
                 {
                     (0x000A, H.Mutation.SkipFlip), (0x078A, H.Mutation.PanelColour), (0x08ED, H.Mutation.ExtraFrame),
                     (0x000A, H.Mutation.SkipObjects),
                 })
        {
            Xunit.Sdk.XunitException? e = null;
            try
            {
                H.Run(new H.Script(entry, 1, [], []), mutation);
            }
            catch (Xunit.Sdk.XunitException x)
            {
                e = x;
            }
            Assert.True(e is not null, $"{entry:X4} {mutation}: not caught");
            _out.WriteLine($"{entry:X4} {mutation}: {e.Message.Split('\n')[0]}");
        }
    }
}
