using Traders.Core.Ai;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Xunit.Abstractions;
using L = Traders.Core.Ai.RobotPurchaseLayout;

namespace Traders.Tests.Ai;

/// <summary>
/// The purchase AI 16D6 in real games (<see cref="RobotPurchaseGame"/>): the lockstep at the call sites 1C68:00CB and
/// 1C68:0127 over four robot weeks (cycle 1, default IQ; cycle 2, IQ DIM), the multi-round probe on the state after
/// 16D6:000E per robot week, and offline variants of the captured entry states (a human seat, money short or plenty,
/// everything already bought) run in the original by a direct call (<see cref="RobotPurchaseHarness"/>). The human cannot
/// play in the RefEmu run without input (the shop loop 1C68:00FC ends only when every player has left), so the human seat
/// is covered by the offline variants. Expected values come only from the RefEmu.
/// </summary>
public class RobotPurchaseGameDifferentialTests(ITestOutputHelper output)
{
    private static void AssertLockstep(RobotPurchaseGame g, int[] weeks, ITestOutputHelper output)
    {
        output.WriteLine($"robot weeks {string.Join(",", g.RobotWeeks)}; 000E compared {g.PlanCompared}, 06F6 compared {g.ControlCompared}, " +
            $"draws per week {string.Join(",", g.PlanDraws)}");
        Assert.True(g.Differences.Count == 0, string.Join("\n", g.Differences.Take(10)));
        Assert.Equal(weeks, g.RobotWeeks);
        Assert.Equal(weeks.Length, g.PlanCompared);
        Assert.True(g.ControlCompared > 100, $"only {g.ControlCompared} calls of 06F6 compared");
    }

    /// <summary>
    /// Multi-round probe: the inputs of the AI (budget, stock, parts) and so its plans change from robot week to robot week;
    /// the compared states are not four copies of the same week.
    /// </summary>
    private static void AssertWeeksDiffer(RobotPurchaseGame g)
    {
        static byte[] Inputs(byte[] ds) => [.. ds.AsSpan(L.RobotBudget, 16), .. ds.AsSpan(DgroupLayout.RobotParts, 24), .. ds.AsSpan(L.PlanCount, 64)];
        for (int k = 1; k < g.PlanExits.Count; k++)
            Assert.False(Inputs(g.PlanExits[k - 1]).SequenceEqual(Inputs(g.PlanExits[k])), $"robot weeks {k - 1} and {k} plan the same");
    }

    // [DIFFERENTIAL] 16D6:000E
    // [DIFFERENTIAL] 16D6:06F6
    [GameDataFact]
    public void Purchase_ai_matches_the_original_over_four_robot_weeks()
    {
        var g = RobotPurchaseGame.Cycle1.Value;
        AssertLockstep(g, [0, 1, 2, 3], output);
        AssertWeeksDiffer(g);
    }

    // [DIFFERENTIAL] 16D6:000E
    // [DIFFERENTIAL] 16D6:06F6
    [GameDataFact]
    public void Purchase_ai_matches_the_original_with_cycle_2_and_dim_computers()
    {
        var g = RobotPurchaseGame.Cycle2Dim.Value;
        AssertLockstep(g, [0, 2, 4, 6], output);
        AssertWeeksDiffer(g);
    }

    private static readonly Lazy<RobotPurchaseHarness> Offline = new(() => new RobotPurchaseHarness());

    /// <summary>Variants of an entry state: name and change.</summary>
    private static readonly (string Name, Action<Dgroup, Random> Change)[] Variants =
    [
        ("as captured", (_, _) => { }),
        ("player 0 human", (d, _) => d.Set(DgroupLayout.IsComputer, (byte)0)),
        ("players 1 and 3 human", (d, _) => { d.Set(DgroupLayout.IsComputer + 1, (byte)0); d.Set(DgroupLayout.IsComputer + 3, (byte)0); }),
        ("money short", (d, r) => { for (int p = 0; p < 4; p++) d.Set(L.RobotBudget + 4 * p, r.Next(0, 120)); }),
        ("no money", (d, _) => { for (int p = 0; p < 4; p++) d.Set(L.RobotBudget + 4 * p, 0); }),
        ("money plenty", (d, r) => { for (int p = 0; p < 4; p++) d.Set(L.RobotBudget + 4 * p, r.Next(20000, 100000)); }),
        ("everything bought", (d, _) =>
        {
            for (int p = 0; p < 4; p++)
            {
                d.Set(L.RobotBudget + 4 * p, 60000);
                for (int i = 0; i < 6; i++) d.Set(DgroupLayout.RobotParts + 6 * p + i, (byte)250);
                for (int i = 0; i < 8; i++) d.Set(L.RobotStock + 16 * p + 2 * i, (ushort)0xFFFF);
                d.Set(RobotSharedLayout.OwnedUpgrade + p, (byte)3);
                d.Set(DgroupLayout.Robot376C + 4 * p, (ushort)20); // battle level from the parts, random(Rank + 1) drawn
            }
        }),
    ];

    private static IEnumerable<RobotPurchaseGame.Entry> PlanEntries() =>
        RobotPurchaseGame.Cycle1.Value.PlanEntries.Concat(RobotPurchaseGame.Cycle2Dim.Value.PlanEntries);

    // [DIFFERENTIAL] 16D6:000E
    [GameDataFact]
    public void Plan_matches_the_original_on_variants_of_game_states()
    {
        var h = Offline.Value;
        var r = new Random(0x16D6);
        int drawn = 0;
        foreach (var e in PlanEntries())
            foreach (var (name, change) in Variants)
            {
                var d = e.Copy();
                change(d, r);
                h.Compare($"000E week {e.Week} {name}", d, 0x000E, [], (x, rnd) => { RobotPurchase.Plan(x, rnd); return null; });
                drawn += h.Draws;
            }
        Assert.True(drawn > 0, "no variant drew a random number");
    }

    // [DIFFERENTIAL] 16D6:06F6
    [GameDataFact]
    public void Control_matches_the_original_on_variants_of_game_states()
    {
        var h = Offline.Value;
        var r = new Random(0x06F6);
        var samples = RobotPurchaseGame.Cycle1.Value.ControlSamples.Concat(RobotPurchaseGame.Cycle2Dim.Value.ControlSamples).ToList();
        Assert.True(samples.Count > 10, $"only {samples.Count} samples");
        foreach (var e in samples)
            for (int v = 0; v < 3; v++)
            {
                var d = e.Copy();
                if (v == 1) d.Set(DgroupLayout.IsComputer + r.Next(4), (byte)0);
                if (v == 2) d.Set(L.RobotDrawPlayer, (short)r.Next(4)); // AtShop acts only for the player drawn this frame
                h.Compare($"06F6 week {e.Week} variant {v}", d, 0x06F6, [], (x, _) => { RobotPurchase.Control(x); return null; });
            }
    }
}
