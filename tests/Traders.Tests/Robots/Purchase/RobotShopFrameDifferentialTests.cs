using Traders.Core.State;
using Xunit.Abstractions;
using Xunit.Sdk;
using H = Traders.Tests.Robots.Purchase.RobotShopFrameHarness;

namespace Traders.Tests.Robots.Purchase;

/// <summary>
/// The robot purchase 1C68:00A5 with 1C68:006B frame by frame against the original (<see cref="RobotShopFrameHarness"/>) in
/// the default game with ROBOT BATTLE on, cycle 1: the computers alone in four robot weeks (multi-round probe), a strong computer
/// whose plan draws a random number, a human buying a type, stock and parts until his money runs short, a human leaving at once,
/// a human at the stock limit who steps left past the first item. Counter-tests: a frame processed twice, a human's press taken twice. The second game (cycle 2,
/// IQ DIM, two humans) is in <see cref="RobotShopCycle2DifferentialTests"/>.
/// </summary>
public class RobotShopFrameDifferentialTests(ITestOutputHelper output)
{
    /// <summary>A type (9), stock (1, 2, 4), parts (13, 20), then stock again; the money (at least 500) runs short on the way.</summary>
    internal static readonly H.Wish[] Shopping = [new(9), new(1), new(1), new(13), new(2), new(20), new(4), new(1)];

    internal static void Report(ITestOutputHelper output, H.Result r)
    {
        output.WriteLine($"{r.Retraces} retraces, {r.Passes} passes, {r.RandomCalls} draws, fights {r.Fights}, {r.Events.Count} output calls");
        foreach (var line in r.Log) output.WriteLine(line);
    }

    // [DIFFERENTIAL] 1C68:00A5
    // [DIFFERENTIAL] 1C68:00FC
    // [DIFFERENTIAL] 1C68:04A9
    // [DIFFERENTIAL] 1C68:0515
    // [DIFFERENTIAL] 1C68:0681
    // [DIFFERENTIAL] 1C68:0812
    // [DIFFERENTIAL] 1C68:099D
    // [DIFFERENTIAL] 1C68:1824
    // [DIFFERENTIAL] 1C68:14B9
    // [DIFFERENTIAL] 1C68:14D7
    // [DIFFERENTIAL] 1C68:152E
    // [DIFFERENTIAL] 1C68:15BB
    // [DIFFERENTIAL] 1C68:1617
    // [DIFFERENTIAL] 1C68:16F4
    // [DIFFERENTIAL] 1C68:177F
    // [DIFFERENTIAL] 1C68:17FE
    // [DIFFERENTIAL] 1C68:0B51
    // [DIFFERENTIAL] 1C68:0B75
    [GameDataTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Computers_alone_match_the_original_in_four_robot_weeks(int week)
    {
        var r = H.Run(new H.Script(H.Cycle1, week, [], []));
        Report(output, r);
        Assert.True(r.Passes > 100, $"only {r.Passes} passes");
        if (week > 0) AssertRobotsGrew(H.Cycle1, week - 1, week);
    }

    /// <summary>Multi-round probe: the robots (parts, fields 19–25) at the purchase entry differ from the robot week before.</summary>
    internal static void AssertRobotsGrew(H.Game game, int before, int week)
    {
        static byte[] Robots(byte[] ds) => [.. ds.AsSpan(DgroupLayout.RobotParts, 24), .. ds.AsSpan(DgroupLayout.Robot376C, 32)];
        Assert.False(Robots(H.EntryState(game, before)).SequenceEqual(Robots(H.EntryState(game, week))),
            $"the robots at the purchase of week {week} are those of week {before}");
    }

    // [DIFFERENTIAL] 1C68:00A5
    [GameDataFact]
    public void A_strong_computer_draws_in_the_plan_and_matches_the_original()
    {
        // battle level of player 1 from its parts (95 each, 150F:1B56): 16D6:0067 draws random(Rank + 1)
        var r = H.Run(new H.Script(H.Cycle1, 3, [], [(DgroupLayout.RobotParts + 6, [95, 95, 95, 95, 95, 95]),
            (DgroupLayout.Robot376C + 4, [20, 0])]));
        Report(output, r);
        Assert.True(r.RandomCalls > 0, "no draw");
    }

    // [DIFFERENTIAL] 1C68:00FC
    // [DIFFERENTIAL] 1C68:04A9
    // [DIFFERENTIAL] 1C68:0515
    // [DIFFERENTIAL] 1C68:0681
    // [DIFFERENTIAL] 1C68:0812
    // [DIFFERENTIAL] 1C68:099D
    [GameDataFact]
    public void A_human_buying_until_the_money_runs_short_matches_the_original()
    {
        var r = H.Run(new H.Script(H.Cycle1, 0, [new H.Seat(0, Shopping)], []));
        Report(output, r);
        Assert.Contains(r.Events, e => e.StartsWith("1C68:0E87(")); // a part bought (099D)
        Assert.Contains(r.Events, e => e.StartsWith("1C68:0FE9(")); // a type bought
    }

    // [DIFFERENTIAL] 1C68:0515
    // [DIFFERENTIAL] 1C68:0681
    [GameDataFact]
    public void A_human_leaving_at_once_matches_the_original()
    {
        var r = H.Run(new H.Script(H.Cycle1, 1, [new H.Seat(1, [])], []));
        Report(output, r);
    }

    // [DIFFERENTIAL] 1C68:0681
    // [DIFFERENTIAL] 1C68:0812
    [GameDataFact]
    public void A_human_at_the_stock_limit_and_stepping_left_past_the_first_item_matches_the_original()
    {
        // item 1 of player 2 (robot field 19, DS:376C + 8) at FFFFh: 0812 refuses it (unsigned compare with the limit DS:08A2)
        var r = H.Run(new H.Script(H.Cycle1, 2, [new H.Seat(2, [new(1), new(1), new(3, Left: 1), new(2, Left: 2)])],
            [(DgroupLayout.Robot376C + 8, [0xFF, 0xFF])]));
        Report(output, r);
        Assert.Equal(0xFFFF, new Dgroup(r.DataSegment).U16(DgroupLayout.Robot376C + 8));
    }

    // [DIFFERENTIAL] 1C68:0812
    [GameDataFact]
    public void A_human_buying_up_to_the_stock_limit_and_once_more_matches_the_original()
    {
        // item 1 of player 2 (DS:376C + 8) one below its limit DS:08A2 + 2: the first purchase reaches the limit, the second one
        // is refused by 0812 (stock at the limit, unsigned compare); a port that refuses only above the limit buys again
        int limit = new Dgroup(H.EntryState(H.Cycle1, 2)).U16(DgroupLayout.RobotItemLimit + 2);
        Assert.InRange(limit, 1, 0xFFFE);
        var r = H.Run(new H.Script(H.Cycle1, 2, [new H.Seat(2, [new(1), new(1)])],
            [(DgroupLayout.Robot376C + 8, [(byte)((limit - 1) & 0xFF), (byte)((limit - 1) >> 8)])]));
        Report(output, r);
        Assert.Equal(limit, new Dgroup(r.DataSegment).U16(DgroupLayout.Robot376C + 8)); // not limit + 1
    }

    [GameDataFact]
    public void A_frame_processed_twice_is_detected()
    {
        Assert.ThrowsAny<XunitException>(() => H.Run(new H.Script(H.Cycle1, 1, [new H.Seat(1, [])], []), H.Mutation.DoubleFrame));
    }

    [GameDataFact]
    public void A_press_of_the_human_taken_twice_is_detected()
    {
        Assert.ThrowsAny<XunitException>(() =>
            H.Run(new H.Script(H.Cycle1, 0, [new H.Seat(0, [new(1), new(1)])], []), H.Mutation.HumanInputTwice));
    }

    /// <summary>The bytes left out of the comparison never hold purchase state, the random state or the sound flag (R9 rule).</summary>
    [Fact]
    public void The_owned_bytes_hold_no_purchase_state()
    {
        (int Offset, int Length, string Name)[] kept =
        [
            (DgroupLayout.RandomSeed, 4, "random state"), (DgroupLayout.ActivePlayer, 1, "player loop"),
            (DgroupLayout.RobotBudget, 16, "budget"), (DgroupLayout.RobotPrice, 16, "price"), (DgroupLayout.RobotShop, 4, "shop"),
            (DgroupLayout.RobotItem, 4, "item"), (DgroupLayout.RobotType, 4, "type"), (DgroupLayout.RobotStep, 4, "step"),
            (DgroupLayout.RobotStock, 64, "stock"), (DgroupLayout.RobotPlayersDone, 2, "players done"),
            (DgroupLayout.RobotDrawPlayer, 2, "panel player"), (DgroupLayout.RobotWalkSound, 1, "walking sound"),
            (DgroupLayout.RobotAnimation, 10, "animations"), (DgroupLayout.MoveDelay, 16, "move delay"),
            (DgroupLayout.FireDelay, 16, "fire delay"), (DgroupLayout.RobotPhaseMode, 4, "mode"), (DgroupLayout.RobotParts, 24, "parts"),
            (DgroupLayout.RobotFights, 4, "fights"), (0x37C3, 4, "control bits"), (0x09C8, 2, "picture loaded last"),
            // core parts of the pointer objects: +0 active, +2 layer, +14h x, +16h y, +18h frame (+4…+13h are the output's pointers)
            .. Enumerable.Range(0, 8).SelectMany(i => new[]
            {
                (DgroupLayout.ObjectRecords + i * DgroupLayout.ObjectStride, 4, $"object {i} active and layer"),
                (DgroupLayout.ObjectX + i * DgroupLayout.ObjectStride, 6, $"object {i} x, y, frame"),
            }),
        ];
        foreach (var (o, len, owner) in H.Owned)
            foreach (var (k, klen, name) in kept)
                Assert.False(o < k + klen && k < o + len, $"{name} (DS:{k:X4}) lies in the owned bytes of {owner}");
    }
}

/// <summary>
/// The second game of the multi-round probe: cycle 2 (robot weeks 0, 2, 4, 6), computers with IQ DIM, two humans (players 0 and
/// 3) buying in every robot week (<see cref="RobotShopFrameHarness"/>).
/// </summary>
public class RobotShopCycle2DifferentialTests(ITestOutputHelper output)
{
    // [DIFFERENTIAL] 1C68:00A5
    // [DIFFERENTIAL] 1C68:00FC
    // [DIFFERENTIAL] 1C68:0812
    [GameDataTheory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void Two_humans_and_dim_computers_match_the_original_in_four_robot_weeks(int week)
    {
        H.Wish[] other = [new(12), new(5), new(10), new(1)];
        var r = H.Run(new H.Script(H.Cycle2Dim, week,
            [new H.Seat(0, RobotShopFrameDifferentialTests.Shopping), new H.Seat(3, other, Letters: true)], []));
        RobotShopFrameDifferentialTests.Report(output, r);
        if (week > 0) RobotShopFrameDifferentialTests.AssertRobotsGrew(H.Cycle2Dim, week - 2, week);
    }
}
