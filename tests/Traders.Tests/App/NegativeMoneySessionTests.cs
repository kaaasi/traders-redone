using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.State;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// #537, #541: games in debt or with very high cash on the host with its computing time (every count of a division included), the robot battle on: at the start of
/// every phase of every week all players' cash is set to the next amounts of a list. No oracle – the comparison with the original is in
/// <see cref="HostWholeGameFrameDifferentialTests"/> and <c>NegativeMoneyDifferentialTests</c>; here the
/// game must run through whatever phase the debt meets: no exception, no halt, no phase that does not end, a picture in every frame.
/// </summary>
public class NegativeMoneySessionTests(ITestOutputHelper output)
{
    private static readonly byte[] HumanCycle = [0x4D, 0x52, 0x4D, 0x52, 0x50, 0x52, 0x4B, 0x52, 0x50, 0x52, 0x48, 0x52];

    /// <summary>−1, small and large debts, the zero divisors of budget (−2500), minimum price (−7430) and report (small wealth), extremes.</summary>
    private static readonly int[] Debts =
        [-1, -7430, -2500, -37, -180, -7400, -2450, -900, -2532, -7457, -5000, -12_000, -40_000, -65_536, -1_000_000, -2_000_000_000, int.MinValue];

    /// <summary>#541: the limits of 16 bits, amounts at which each of the original's words wrapped, up to 500 million, and debts between them.</summary>
    private static readonly int[] High =
        [32_767, 32_768, 100_000_000, 65_535, 65_536, -1, 163_840, 327_680, 1_100_000, 2_300_000, -70_000, 2_800_000, 4_000_000, 22_000_000, 107_500_000, 500_000_000, 100_000_000];

    [GameDataTheory]
    [InlineData(false, 1, "debts")]
    [InlineData(true, 1, "debts")]
    [InlineData(true, 5, "debts")]
    [InlineData(false, 1, "debts, ordinary target")]
    [InlineData(false, 1, "high")]
    [InlineData(true, 3, "high")]
    public void Weeks_in_debt_or_with_very_high_cash_run_through(bool human, int stride, string kind)
    {
        bool high = kind == "high";
        int[] amounts = high ? High : kind == "debts" ? Debts : [.. Debts.Where(x => x > -2_000_000_000), -500_000_000];
        const int EndWeek = 4;
        var s = new HostSession(robots: true, computingTime: true);
        s.ToMenu(1);
        if (human) s.Keys(MenuKeys.F1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter); // level 4: robot battle, oil, gems
        s.Start(0x5EED0537, dialogLast: false, human ? [MenuKeys.Enter, MenuKeys.Enter] : [MenuKeys.Enter]);

        int next = 0, negative = 0;
        var phases = new HashSet<(int Week, int Step)>();
        var pictures = new HashSet<ulong>();
        for (long start = s.Next, limit = start + 400_000; s.Ending is null; )
        {
            Assert.True(s.Next < limit, $"week {s.Host.Machine.WeekMachine?.Week}, call {s.Host.Machine.WeekMachine?.NextStep} does not end");
            Assert.Null(s.Host.Halt);
            if (s.Host.Machine.WeekMachine is { } w)
            {
                // out of reach until the end week; debts down to −500 million: an ordinary target, which a negative wealth does not
                // reach (#541). Below that the sum of the four players' cash leaves 32 bits.
                if (w.Week < EndWeek) s.Core.Set(DgroupLayout.Target, amounts == Debts || amounts == High ? int.MaxValue : 50_000);
                if (phases.Add((w.Week, w.NextStep)))
                    for (int p = 0; p < 4; p++) s.Core.Set(DgroupLayout.Cash + 4 * p, amounts[(next += stride) % amounts.Length]);
                // the keys would never lead a human out of the robot shop: a computer from the harvest to the end of call 18
                if (human) s.Core.Set(DgroupLayout.IsComputer, (byte)(w.NextStep is >= WeekSteps.HarvestCall and <= WeekSteps.RobotCall ? 1 : 0));
                if (s.Core.S32(DgroupLayout.Cash) < 0) negative++;
            }
            long i = s.Next - start;
            byte[] keys = s.GameKeys(EndWeek, human ? _ => i % 35 >= 6 ? null : i / 35 % 40 == 39 ? (byte)0x01 : HumanCycle[i / 35 % HumanCycle.Length] : null);
            s.Frame(keys);
            if (i % 10 == 0) pictures.Add(Hash(s.Picture()));
        }
        output.WriteLine($"{phases.Count} phases, {negative} frames with a negative cash of player 1, {pictures.Count} different pictures");
        Assert.All(new[] { WeekSteps.ReportCall, WeekSteps.PlantingCall, WeekSteps.HarvestCall, WeekSteps.TradeCall, WeekSteps.PurchaseCall },
            step => Assert.All(Enumerable.Range(0, EndWeek), week => Assert.Contains((week, step), phases)));
        Assert.True((high || negative > 10_000) && pictures.Count > 1000, $"{negative} frames, {pictures.Count} pictures");

        // the end screens and the report after them with the debt, up to their key wait
        var ending = s.Ending!;
        for (long until = s.Next + HostSession.EndLimit; ending.Polls == 0; s.Frame())
            Assert.True(s.Next < until, "the end screens do not end");
    }

    private static ulong Hash(uint[] pixels)
    {
        ulong h = 14695981039346656037;
        foreach (uint x in pixels) h = unchecked((h ^ x) * 1099511628211);
        return h;
    }
}
