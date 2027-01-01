using Traders.Core.Field;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.State;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// #554: a whole game of four computers up to 50,000 whose contest in week 50 never ended: the third player has won a free field, and
/// its figure stepped to and fro between its HQ and the field beside it. Above its HQ and below the HQ across the corner lie two free
/// fields equally good; from each of the two places the other one is nearer, and both ways are blocked by an HQ. The state comes from
/// the start value and the course of the game alone.
/// </summary>
public class EndlessContestSessionTests(ITestOutputHelper output)
{
    private const int ContestCall = 30, ContestWeek = 50, Winner = 2;

    /// <summary>The longest contests in the games of the sample take about 3000 frames.</summary>
    private const int ContestLimit = 5000;

    [GameDataFact]
    public void The_contest_of_week_50_ends_and_the_game_goes_on_to_its_end()
    {
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter);
        s.Start(unchecked((uint)(200L * 0x1234567)), false, MenuKeys.Enter);
        s.Core.Set(DgroupLayout.Target, 50_000);

        int frames = 0, week = 0;
        byte[]? before = null, after = null;
        for (long limit = s.Next + 2_000_000; s.Ending is null; s.Frame())
        {
            Assert.True(s.Next < limit, "the game does not end");
            Assert.Null(s.Host.Halt);
            if (s.Host.Machine.WeekMachine is not { } w) continue;
            week = w.Week;
            if (w.NextStep != ContestCall)
            {
                if (before is not null) after ??= (byte[])s.Core.Bytes.Clone();
                continue;
            }
            if (w.Week != ContestWeek) continue;
            before ??= (byte[])s.Core.Bytes.Clone();
            Assert.True(++frames < ContestLimit, $"the contest of week {ContestWeek} does not end");
        }

        // the winner got one of the two best fields, nobody else anything
        Assert.NotNull(before);
        Assert.NotNull(after);
        int[] changed = [.. Enumerable.Range(0, 54).Where(c => before[FieldGrid.Owner + c] != after[FieldGrid.Owner + c])];
        int taken = Assert.Single(changed);
        Assert.Contains(taken, new[] { 3 * 6 + 1, 4 * 6 + 5 });
        Assert.Equal((0xFF, Winner), (before[FieldGrid.Owner + taken], after[FieldGrid.Owner + taken]));
        Assert.Equal(before[FieldGrid.FreeFields] - 1, after[FieldGrid.FreeFields]);

        // weeks later the game ends by itself, and its end screens reach their key wait
        Assert.InRange(week, ContestWeek + 3, ContestWeek + 50);
        var ending = s.Ending!;
        for (long until = s.Next + HostSession.EndLimit; ending.Polls == 0; s.Frame())
            Assert.True(s.Next < until, "the end screens do not end");
        output.WriteLine($"contest of week {ContestWeek}: {frames} frames; end of the game in week {week}");
    }

    /// <summary>The same walk in the planting phase without oil consumption: the first player's figure in week 2 never went home.</summary>
    [GameDataFact]
    public void Planting_without_oil_consumption_ends_and_the_game_goes_on_to_its_end()
    {
        const int PlantingLimit = 10_000, HangingWeek = 2; // the longest planting phases of the sample take about 5600 frames
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter);
        s.Start(unchecked((uint)(3130L * 0x1234567)), false, MenuKeys.Enter);
        s.Core.Set(DgroupLayout.Target, 10_000);
        s.Core.Set(DgroupLayout.ComputerIq, (short)2);
        s.Core.Set(FieldCursor.TimeLimit, (byte)0);

        int frames = 0, week = 0, hanging = 0;
        for (long limit = s.Next + 1_000_000, step = -1; s.Ending is null; s.Frame())
        {
            Assert.True(s.Next < limit, "the game does not end");
            Assert.Null(s.Host.Halt);
            if (s.Host.Machine.WeekMachine is not { } w) continue;
            if (w.NextStep != step) frames = 0;
            (step, week) = (w.NextStep, w.Week);
            if (step != WeekSteps.PlantingCall) continue;
            Assert.True(++frames < PlantingLimit, $"the planting phase of week {week} does not end");
            if (week == HangingWeek) hanging = frames;
        }
        Assert.InRange(hanging, 1, PlantingLimit);
        Assert.InRange(week, HangingWeek + 4, 100);
        output.WriteLine($"planting of week {HangingWeek}: {hanging} frames; end of the game in week {week}");
    }
}
