using Traders.Core.Field;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.State;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.App;

/// <summary>
/// #556: whole games on the smallest field, 4 × 3, whose first week never ended: the first three players take the last places that
/// 0609:074D allows for an HQ (<see cref="HqAnywhere"/>). The start value alone makes the field. The games must run through harvests, contests,
/// reports and the end with an HQ on poorer ground and with HQs side by side; the last player is a computer or, in the first week, a human.
/// </summary>
public class SmallFieldSessionTests(ITestOutputHelper output)
{
    private const int Columns = 4, Rows = 3;

    /// <summary>Frames after which a planting phase counts as endless (the longest on this field in the sample took 2330, PR #558).</summary>
    private const int PlantingLimit = 6000;

    private static HostSession Begin(long n)
    {
        var s = new HostSession(robots: false);
        s.ToMenu(1);
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter);
        foreach (int at in new[] { L.FieldColumns, MenuLayout.EditColumns }) s.Core.Set(at, (short)Columns);
        foreach (int at in new[] { L.FieldRows, MenuLayout.EditRows }) s.Core.Set(at, (short)Rows);
        s.Start(unchecked((uint)(n * 0x1234567L)), false, MenuKeys.Enter);
        Rules(s);
        return s;
    }

    private static void Rules(HostSession s)
    {
        s.Core.Set(L.Target, 50_000);
        s.Core.Set(L.ComputerIq, (short)0);
        s.Core.Set(FieldCursor.TimeLimit, (byte)1);
    }

    private static bool Hq(Dgroup d, int x, int y) => x is >= 0 and < Columns && y is >= 0 and < Rows && d.S8(L.FieldKind + 6 * x + y) == 4;

    private static void AssertHqs(Dgroup d)
    {
        for (int p = 0; p < 4; p++)
        {
            int x = d.S8(L.HqX + p), y = d.S8(L.HqY + p);
            Assert.True(Hq(d, x, y), $"player {p} has no HQ");
            Assert.Equal((p, 3), (d.S8(L.FieldOwner + 6 * x + y), d.S8(L.FieldQuality + 6 * x + y)));
        }
    }

    /// <summary>Plays to the key wait of the end screens; returns the last week. <paramref name="atWeek"/> is called once at the report of every week.</summary>
    private static int PlayOn(HostSession s, Func<byte?>? human = null, Action<int>? atWeek = null)
    {
        int week = -1, planting = 0, reported = -1;
        for (long limit = s.Next + 1_500_000; s.Ending is null; s.Frame(human?.Invoke() is { } key ? [key] : []))
        {
            Assert.True(s.Next < limit, "the game does not end");
            Assert.Null(s.Host.Halt);
            if (s.Host.Machine.WeekMachine is not { } w) continue;
            if (w.NextStep != WeekSteps.PlantingCall || w.Week != week) planting = 0;
            week = w.Week;
            if (w.NextStep == WeekSteps.PlantingCall) Assert.True(++planting < PlantingLimit, $"the planting phase of week {week} does not end");
            if (w.NextStep != WeekSteps.HarvestCall || reported == week) continue;
            reported = week;
            atWeek?.Invoke(week);
        }
        var ending = s.Ending!;
        for (long until = s.Next + HostSession.EndLimit; ending.Polls == 0; s.Frame())
            Assert.True(s.Next < until, "the end screens do not end");
        return week;
    }

    [GameDataTheory]
    [InlineData(4824, false)]
    [InlineData(4803, true)]
    public void Game_with_too_few_places_for_an_hq_runs_to_its_end(long start, bool human)
    {
        const int Seat = 3;
        const byte Right = 0x2D, Left = 0x2C, Up = 0x10, Down = 0x1E, Fire = 0x39; // the left keys
        var s = Begin(start);
        byte[]? file = null;
        int fired = 0, tries = 0;
        bool lacking = false;

        // the human of the first week: waits until no allowed place is left, goes to the nearest free field and builds there, then leaves at the HQ
        byte? Keys()
        {
            var d = s.Core;
            if (s.Host.Machine.WeekMachine is not { Week: 0, NextStep: WeekSteps.PlantingCall })
            {
                d.Set(L.IsComputer + Seat, (byte)1);
                return null;
            }
            d.Set(L.IsComputer + Seat, (byte)0);
            d.Set(L.ControlDevice + Seat, (byte)3);
            if (s.Next % 24 >= 8) return null;
            if (d.U8(FieldCursor.Sprite + 0x1A * Seat) == 0) return Fire; // the wait loop before the field asks for it and then shows the figure
            if (d.S16(FieldCursor.MoveTimer + 2 * Seat) != 0) return null;
            if (d.U8(Planting.Mode + Seat) == 3) return Fire;
            if (d.U8(Planting.Mode + Seat) != 2 || (!lacking && HqAnywhere.AnyAllowed(d))) return null;
            lacking = true;
            short x = d.S8(FieldCursor.CursorX + Seat), y = d.S8(FieldCursor.CursorY + Seat);
            var (tx, ty) = Enumerable.Range(0, Columns * Rows).Select(c => (X: c % Columns, Y: c / Columns)).Where(c => HqAnywhere.IsFree(d, (short)c.X, (short)c.Y))
                .OrderBy(c => Math.Abs(c.X - x) + Math.Abs(c.Y - y)).First();
            if ((tx, ty) == (x, y))
            {
                if (s.Next % 24 == 0) tries++;
                return Fire;
            }
            if (tx != x) return tx > x ? Right : Left;
            return ty > y ? Down : Up;
        }

        int end = PlayOn(s, human ? Keys : null, week =>
        {
            AssertHqs(s.Core);
            if (week == 0) fired = tries;
            if (week == 2) file = SaveGame.Write(s.Core);
        });
        AssertHqs(s.Core);
        Assert.InRange(end, 10, 200);
        if (human) Assert.True(lacking && fired == 1, $"{fired} tries of the human");
        string hqs = $"HQs {string.Join(" ", Enumerable.Range(0, 4).Select(p => $"({s.Core.S8(L.HqX + p)}, {s.Core.S8(L.HqY + p)})"))}; end in week {end}";
        output.WriteLine(hqs);
        if (human) return;

        // the saved game of week 2, loaded into a fresh program, runs to its end too
        var loaded = new HostSession { SaveFile = file };
        loaded.ToMenu(1);
        loaded.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter);
        AssertHqs(loaded.Core);
        loaded.Start(0x5EED0556, dialogLast: true, MenuKeys.Enter, MenuKeys.A);
        Rules(loaded);
        int endLoaded = PlayOn(loaded);
        AssertHqs(loaded.Core);
        output.WriteLine($"loaded: end in week {endLoaded}");
    }
}
