using Traders.Core.Robots.Combat;
using Xunit.Abstractions;
using H = Traders.Tests.Robots.Phase.RobotPhaseFrameHarness;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Presentation.Robots.Combat;

/// <summary>
/// The battle scene <see cref="Traders.Presentation.Robots.Combat.CombatScene"/> pixel by pixel against the original (R11 lane
/// kampf part 2; finding docs/routines/0EDE_0009_kampf.md): call 18 of a running game in lockstep with the RefEmu
/// (<see cref="H"/>) with the port's battle 0EDE:0009 and follow-up 0535:06CE; from the entry of 0EDE:0009 on the port's output
/// layers (taken from the original there) play the battle's requests, and at every retrace of the battle and at the return of
/// 1C68:000B the four VRAM planes, the DAC and the CRTC start are compared besides data segment, random state and frame counter.
/// Battles of four computers and with humans in cycle 1 and 2, every end of the loop (3488, 37C7, 2C3E last to become zero,
/// Esc). Expected values come only from the RefEmu.
/// </summary>
public class CombatSceneDifferentialTests(ITestOutputHelper output)
{
    private const byte Up = 0x48, Fire = 0x52;

    private void Log(string label, H.Result r)
    {
        var s = r.Seen!;
        output.WriteLine($"{label}: {r.Retraces} retraces, {s.Pictures} pictures ({s.Distinct} distinct), {s.Passes} passes, " +
                         $"requests {string.Join(" ", s.Requests.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"))}, end {s.EndedBy}, " +
                         $"frames with flash {s.FlashFrames}, rockets {s.RocketFrames}, field animation {s.AnimationFrames}");
        foreach (var n in s.Notes ?? []) output.WriteLine("  " + n);
    }

    /// <summary>The humans buy nothing (straight to the exit), so they get a robot at the entry: parts 59, 100 shots, 5 rockets.</summary>
    private static (int, byte[])[] Robots(int[] humans) => [.. humans.SelectMany(p => new (int, byte[])[]
    {
        (L.RobotParts + 6 * p, [59, 59, 59, 59, 59, 59]), (L.Robot376C + 4 * p, [100, 0, 5, 0]),
    })];

    /// <summary>
    /// A flash 0EDE:1D7E (bit 1 of DS:37C7, counter DS:075D = 15h) and a field animation 1E7E:0BCA (12 steps from cell (4, 4) to
    /// the right, delay 1) given to both sides as oracle states: the humans of these battles hit no robot and start no field
    /// action. The flash comes 10 frames before the human's last key, so it outlasts the robots (37C7 last).
    /// </summary>
    private static (int, int, byte[])[] FlashAndAnimation(int leave) =>
    [
        (130, L.FieldAnimFrames, [12, 0]), (130, L.FieldAnimDelay, [1, 0]), (130, L.FieldAnimX, [4, 0]), (130, L.FieldAnimY, [4, 0]),
        (130, L.FieldAnimStepX, [1]), (130, L.FieldAnimStepY, [0]),
        (leave - 10, L.BattleFlags, [2]), (leave - 10, BattleLayout.FlashCounter, [BattleLayout.FlashStart]),
    ];

    private static H.Script Case(string plan) => plan switch
    {
        // four computers: none finds a target (DS:455C = 2), the loop ends after one pass (3488)
        "computers" => new(H.Cycle2, 2, [], [], PortBattle: true, Picture: true),
        // one human drives and fires at random, Esc ends the loop
        "drive" => Humans(H.Cycle2, 2, [0], new H.Fighter(300, 1, 1500)),
        // two humans, cycle 1, at random (shots, hits on the field), Esc
        "two" => Humans(H.Cycle1, 1, [0, 2], new H.Fighter(500, 2, 1500)),
        // Esc soon after the humans entered
        "esc" => Humans(H.Cycle2, 2, [1], new H.Fighter(100000, 3, 400)),
        // two humans fire a rocket each at the other and leave at their start cells: the rockets fly on (2C3E last)
        "rockets" => Humans(H.Cycle2, 2, [0, 1], new H.Fighter(100, 4, Drive: false, FireHolds: [(110, 70), (400, 130)])),
        // one human leaves at the start cell; field animation and flash from the oracle, the flash runs last (37C7)
        "flash" => Humans(H.Cycle2, 2, [0], new H.Fighter(100, 4, Drive: false, FireHolds: [(400, 130)]), FlashAndAnimation(530)),
        _ => throw new ArgumentOutOfRangeException(nameof(plan)),
    };

    private static H.Script Humans(H.Game game, int week, int[] humans, H.Fighter fight, (int, int, byte[])[]? inject = null) =>
        new(game, week, humans, Robots(humans), PortBattle: true, Fight: fight, Picture: true, Inject: inject);

    /// <summary>
    /// The whole battle pixel by pixel to the return of 1C68:000B, with the loop's end as named (the loop condition last to
    /// become zero, or Esc DS:3D48).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009
    // [DIFFERENTIAL] 0EDE:00F1
    // [DIFFERENTIAL] 0EDE:0362
    // [DIFFERENTIAL] 0EDE:1D7E
    // [DIFFERENTIAL] 0EDE:051C
    // [DIFFERENTIAL] 1E7E:0BCA
    // [DIFFERENTIAL] 1E7E:0C87
    // [DIFFERENTIAL] 0535:06CE
    // [DIFFERENTIAL] 150F:06E4
    [GameDataTheory]
    [InlineData("computers", "3488")]
    [InlineData("drive", "3D48")]
    [InlineData("two", "3D48")]
    [InlineData("esc", "3D48")]
    [InlineData("rockets", "2C3E")]
    [InlineData("flash", "37C7")]
    public void Battle_matches_the_original_picture(string plan, string end)
    {
        var r = H.Run(Case(plan));
        Log(plan, r);
        var s = r.Seen!;
        Assert.True(r.Returned && r.Fights == true, "nobody fights or the call did not return");
        Assert.Equal(end, s.EndedBy);
        Assert.True(s.Pictures > 40, "the battle was hardly drawn");
        switch (plan)
        {
            case "two":
                Assert.True(s.Requests.GetValueOrDefault(CombatEventKind.Hits) > 0, "no hit requests");
                break;
            case "rockets":
                Assert.True(s.RocketFrames > 100, "no rockets in flight");
                break;
            case "flash":
                Assert.Equal(0x16, s.Requests.GetValueOrDefault(CombatEventKind.PaletteStep));
                Assert.True(s.Requests.GetValueOrDefault(CombatEventKind.Cells) >= 12, "no field animation");
                break;
        }
    }

    /// <summary>The comparison catches a kind of the battle's requests left out (each must turn red).</summary>
    [GameDataFact]
    public void Mutations_of_the_scene_are_caught()
    {
        foreach (var (plan, drop) in new (string, H.PictureMutation)[]
                 {
                     ("computers", H.PictureMutation.Commands), ("computers", H.PictureMutation.BothPages),
                     ("two", H.PictureMutation.Hits), ("flash", H.PictureMutation.Cells), ("flash", H.PictureMutation.PaletteStep),
                 })
        {
            Xunit.Sdk.XunitException? e = null;
            try
            {
                H.Run(Case(plan) with { Drop = drop });
            }
            catch (Xunit.Sdk.XunitException x)
            {
                e = x;
            }
            Assert.True(e is not null, $"{plan} {drop}: not caught");
            output.WriteLine($"{plan} {drop}: {e.Message.Split('\n')[0]}");
        }
    }
}
