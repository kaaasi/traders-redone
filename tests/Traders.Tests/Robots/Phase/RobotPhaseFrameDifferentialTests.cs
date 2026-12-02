using Traders.Core.Robots.Phase;
using Xunit.Abstractions;
using H = Traders.Tests.Robots.Phase.RobotPhaseFrameHarness;

namespace Traders.Tests.Robots.Phase;

/// <summary>
/// Call 18 of the week, 1C68:000B, frame by frame against the original in real games (lane roboter part 2,
/// <see cref="RobotPhaseFrameHarness"/>): the composition of purchase, decision, fade-out, battle field, preparation and lineup
/// with the frame counter of every part, up to the entry of the battle (machine blocked there) or with the battle from the
/// oracle to the return; a week whose phase returns at once; a week in which nobody fights (call 18 complete in the port).
/// </summary>
public class RobotPhaseFrameDifferentialTests(ITestOutputHelper output)
{
    private static readonly int[] Computers = [];

    private void Log(string name, H.Result r) =>
        output.WriteLine($"{name}: retraces {r.Retraces}, fights {r.Fights}, halted {r.Halted}, draws {r.RandomCalls} " +
                         $"(16D6:0067 {r.Draws0067}), compared {r.Compared}; parts {string.Join(", ", r.Parts)}");

    /// <summary>
    /// Four computers, cycle 1, weeks 1 and 2: every week is a robot week; the port runs purchase to lineup in lockstep and halts at
    /// the entry of 0EDE:0009 with the same data segment and frame counter as the original. The weeks after the first have the
    /// original's battles behind them.
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void Computers_up_to_the_battle_match_the_original(int week)
    {
        var r = H.Run(new H.Script(H.Cycle1, week, Computers, []));
        Log($"week {week}", r);
        Assert.True(r.Fights == true && r.Halted, "nobody fights or the port did not halt before the battle");
        Assert.Equal(Enum.GetValues<RobotPhasePart>(), r.Parts.Select(p => p.Part));
        Assert.True(r.Parts[1].Frame > 100 && r.Parts[^1].Frame > r.Parts[1].Frame + 40, "purchase or lineup without frames");
    }

    /// <summary>
    /// Four computers, cycle 1, week 0: the computers buy stock but no parts yet, so nobody fights (0EDE:1826); 006B returns
    /// AL = 0 and call 18 ends after the purchase in the port, compared at its return.
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataFact]
    public void Computers_buy_without_a_battle_in_week_0()
    {
        var r = H.Run(new H.Script(H.Cycle1, 0, Computers, []));
        Log("week 0", r);
        Assert.True(r.Fights == false && r.Returned && r.Retraces > 100);
        Assert.Equal([RobotPhasePart.Purchase], r.Parts.Select(p => p.Part));
    }

    /// <summary>
    /// Player 0 human (control 4) who walks straight to the exit of the shop and in the lineup places nothing (pointer to his
    /// start cell, fire, "done"), three computers, cycle 2 in week 2: up to the entry of 0EDE:0009, where the port halts.
    /// The human fights with what he has, so the battle would need his keys (the battle from the oracle: computers only).
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataTheory]
    [InlineData(2)]
    public void Human_and_three_computers_up_to_the_battle_match_the_original(int week)
    {
        var r = H.Run(new H.Script(H.Cycle2, week, [0], []));
        Log($"week {week}", r);
        Assert.True(r.Fights == true && r.Halted, "nobody fights or the port did not halt before the battle");
        Assert.Equal(Enum.GetValues<RobotPhasePart>(), r.Parts.Select(p => p.Part));
    }

    /// <summary>
    /// Four computers, cycle 2, week 2, with the battle and its follow-up from the oracle (compared at the entry of 0EDE:0009):
    /// call 18 returns into the week loop in the frame the original does.
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataFact]
    public void Computers_with_the_battle_from_the_oracle_match_the_original()
    {
        var r = H.Run(new H.Script(H.Cycle2, 2, Computers, [], Battle: true));
        Log("week 2", r);
        Assert.True(r.Fights == true && r.Returned, "nobody fights or the call did not return");
        Assert.Equal(RobotPhasePart.Battle, r.Parts[^1].Part);
    }

    /// <summary>
    /// Four computers, cycle 2, week 2, with the port's battle 0EDE:0009 and follow-up 0535:06CE (lane kampf): call 18 in lockstep
    /// with the original to its return.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009
    // [DIFFERENTIAL] 0535:06CE
    [GameDataFact]
    public void Computers_with_the_ported_battle_match_the_original()
    {
        var r = H.Run(new H.Script(H.Cycle2, 2, Computers, [], PortBattle: true));
        Log("week 2, port", r);
        Assert.True(r.Fights == true && r.Returned, "nobody fights or the call did not return");
        Assert.Equal(RobotPhasePart.Battle, r.Parts[^1].Part);
    }

    /// <summary>
    /// The ported battle with humans (lane kampf part 2), frame by frame against the original to the return of 1C68:000B:
    /// human seats enter the field, drive and fire with seeded keys and leave after a number of frames (or Esc ends the loop),
    /// computers play by the AI. Cycle 1 and 2, one and two humans, end by everybody leaving and by Esc.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009
    // [DIFFERENTIAL] 0EDE:00F1
    // [DIFFERENTIAL] 150F:06E4
    [GameDataTheory]
    [InlineData(2, 2, new[] { 0 }, 300, 1, 4000)]
    [InlineData(1, 1, new[] { 0, 2 }, 500, 2, 4000)]
    [InlineData(2, 2, new[] { 1 }, 100000, 3, 400)]
    public void Humans_in_the_ported_battle_match_the_original(int cycle, int week, int[] humans, int frames, int seed, int esc)
    {
        // the humans buy nothing (straight to the exit), so they get a robot at the entry: parts 59 (level 5), 100 shots of
        // weapon 0 and 5 rockets – the shop's own state for a bought robot
        (int, byte[])[] robots = [.. humans.SelectMany(p => new (int, byte[])[]
        {
            (Traders.Core.State.DgroupLayout.RobotParts + 6 * p, [59, 59, 59, 59, 59, 59]),
            (Traders.Core.State.DgroupLayout.Robot376C + 4 * p, [100, 0, 0, 0]),
            (Traders.Core.State.DgroupLayout.Robot376E + 4 * p, [5, 0, 0, 0]),
        })];
        var r = H.Run(new H.Script(cycle == 1 ? H.Cycle1 : H.Cycle2, week, humans, robots, PortBattle: true,
            Fight: new H.Fighter(frames, seed, esc)));
        Log($"cycle {cycle}, week {week}, humans {string.Join(",", humans)}", r);
        Assert.True(r.Fights == true && r.Returned, "nobody fights or the call did not return");
        Assert.Equal(RobotPhasePart.Battle, r.Parts[^1].Part);
    }

    /// <summary>Cycle 2, week 1: 1C68:000B returns at once (1 mod 2 ≠ 0), no frame, no part.</summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataFact]
    public void Week_without_robot_phase_returns_at_once()
    {
        var r = H.Run(new H.Script(H.Cycle2, 1, Computers, []));
        Assert.True(r.ReturnedAtOnce && r.Retraces == 0 && r.RandomCalls == 0);
    }

    /// <summary>
    /// All four players human, all walk straight to the exit: nobody fights, 006B returns AL = 0 and call 18 ends after the
    /// purchase – the whole call in the port, compared at its return.
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataFact]
    public void Nobody_fights_and_call_18_ends_after_the_purchase()
    {
        var r = H.Run(new H.Script(H.Cycle1, 1, [0, 1, 2, 3], []));
        Log("week 1", r);
        Assert.True(r.Fights == false && r.Returned);
        Assert.Equal([RobotPhasePart.Purchase], r.Parts.Select(p => p.Part));
    }

    /// <summary>
    /// #314 (R10K-1): the draw of the purchase AI in 16D6:0067 (random(DS:3D42[p] + 1) at 16D6:0196, only for a battle level
    /// DS:40E7[p] above 3). In the games of the probes the levels stay at 3 or below in the first weeks (the battles damage the
    /// parts again), so in week 3 of the cycle-1 game – after the original's battles of weeks 1 and 2 – the parts bytes 2–5 of
    /// the computers are raised to 59 (level 5 by 150F:1B56) on both sides at the entry of 1C68:000B; the draws then happen in
    /// the game's own state and frame, in lockstep up to the battle (random state and count at every retrace).
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    // [DIFFERENTIAL] 16D6:0067
    [GameDataFact]
    public void Draw_of_the_purchase_ai_at_a_high_battle_level_matches_the_original()
    {
        (int, byte[])[] parts = [.. Enumerable.Range(0, 4).Select(p => (Traders.Core.State.DgroupLayout.RobotParts + 6 * p + 2, new byte[] { 59, 59, 59, 59 }))];
        var r = H.Run(new H.Script(H.Cycle1, 3, Computers, parts));
        Log("week 3, level 5", r);
        Assert.True(r.Draws0067 >= 4, $"16D6:0067 drew {r.Draws0067} times in the original");
        Assert.True(r.Fights == true && r.Halted);
    }

    /// <summary>Counter-test: one frame of call 18 processed twice → the lockstep fails.</summary>
    [GameDataFact]
    public void Counter_test_a_frame_processed_twice_fails()
    {
        var e = Assert.ThrowsAny<Exception>(() => H.Run(new H.Script(H.Cycle1, 0, Computers, [], Mutation: H.Mutation.DoubleFrame)));
        output.WriteLine(e.Message);
        Assert.Contains("retrace", e.Message);
    }
}
