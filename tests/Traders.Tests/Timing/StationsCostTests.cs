using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.State;
using Traders.Core.Stations;
using Traders.Tests.Rules;
using Traders.Tests.Stations;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Stations.StationsLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the stations phase 1B03:0009 (#429 A063, spur rechenzeit-phasen part 1): for the random states of
/// <see cref="StationsDifferentialTests"/> the instructions a routine of 1B03 charges (<see cref="StationPhase.Cost"/>) equal
/// those the original executes from its entry to its return (RefEmu, hardware interrupts masked, the call overhead measured).
/// The harness replaces the output calls by a far return (one instruction each, not counted); the port's charges for those
/// routines (the typewriter 0A69, the own instructions of 21FD:060D and 21FD:0245, the bodies of 21A7:0054, 21AF:022B/00CA and
/// 21FD:026C, <see cref="StationPhase.StubInstructions"/>) are not counted either. 21AF:0412/045E, 0E9E:000E, 0E31:023D,
/// 0609:10D2, LDIV and random() run in the original and are charged by the port. The routines that read the drawn page (1178,
/// 08ED, 0BE7) are checked on the time axis (<see cref="ComputingTimeDifferentialTests"/>).
/// </summary>
public sealed class StationsCostTests
{
    private static StationsHarness? _harness;
    private static readonly object Lock = new();

    private static StationsHarness H()
    {
        lock (Lock) return _harness ??= new StationsHarness(cost: true);
    }

    private static (IEnumerable<FieldWait>?, Func<int>?) Act(Action a) => (null, () => { a(); return 0; });

    private static Dgroup State(Inputs r, bool humans = true) => StationsDifferentialTests.Fill(H().Initial(), r, humans);

    private static void Check(List<string> wrong, Dgroup d, ushort off, ushort[] args,
        Func<StationPhase, (IEnumerable<FieldWait>?, Func<int>?)> port, string label, Func<int, IReadOnlyCollection<byte>>? keys = null)
    {
        var (a, b) = H().Cost(d, off, args, port, keys);
        if (a != b) wrong.Add($"{off:X4} {label}: original {a}, port {b}");
    }

    private static void AssertNone(List<string> wrong) =>
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts differ: {string.Join("; ", wrong.Take(10))}");

    /// <summary>The start of the phase: the station values, the objects, new stations with 0E31:023D, marks, pirates, cursors.</summary>
    // [DIFFERENTIAL] 1B03:0079 – instruction count
    // [DIFFERENTIAL] 1B03:148B – instruction count (with 21AF:0412)
    // [DIFFERENTIAL] 1B03:0101 – instruction count (with 0E31:023D and 13EE)
    // [DIFFERENTIAL] 0E31:023D – instruction count
    // [DIFFERENTIAL] 1B03:0153 – instruction count
    // [DIFFERENTIAL] 1B03:01C3 – instruction count (with 1257, 128D, 1345)
    // [DIFFERENTIAL] 1B03:0201 – instruction count (with 1617, 0548, 141D)
    [GameDataFact]
    public void Start_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        var r = new Inputs(0x1B03);
        foreach (short mode in new short[] { 0, 1, 2, 0x63 })
        {
            var d0 = State(r);
            d0.Set(Planting.CardMode, mode);
            Check(wrong, d0, 0x148B, [], ph => Act(ph.SetUpObjects), $"objects, display mode {mode}");
        }
        int renewed = 0;
        for (int i = 0; i < 300; i++)
        {
            Check(wrong, State(r), 0x0079, [], ph => Act(ph.DrawStationValues), $"state {i}");
            var d = State(r);
            if (H().RunOriginal(d, 0x0101, []).Calls.Count > 0) renewed++;
            Check(wrong, d, 0x0101, [], ph => (ph.NewStations(), null), $"state {i}");
            Check(wrong, State(r), 0x0153, [], ph => (ph.DrawStationMarks(), null), $"state {i}");
            Check(wrong, State(r), 0x01C3, [], ph => (ph.PlacePirates(), null), $"state {i}");
            Check(wrong, State(r), 0x0201, [], ph => (ph.PlaceCursors(), null), $"state {i}");
        }
        AssertNone(wrong);
        Assert.True(renewed >= 20, $"only {renewed} renewals");
    }

    /// <summary>The choice: cursor steps, taking, the computers' choice, the whole loop 02C0 and 00D4 with human keys.</summary>
    // [DIFFERENTIAL] 1B03:0413 – instruction count
    // [DIFFERENTIAL] 1B03:04D4 – instruction count
    // [DIFFERENTIAL] 1B03:0632 – instruction count
    // [DIFFERENTIAL] 1B03:05E7 – instruction count
    // [DIFFERENTIAL] 1B03:02C0 – instruction count (with 12D7, 131B, 0E9E:000E)
    // [DIFFERENTIAL] 1B03:00D4 – instruction count (with 15D7)
    [GameDataFact]
    public void Choice_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        var r = new Inputs(0x02C0);
        for (int i = 0; i < 400; i++)
        {
            var d = State(r);
            d.Set(L.ActivePlayer, (sbyte)r.Range(0, 3));
            short step = (short)(r.Chance(50) ? 1 : -1);
            if (r.Chance(15)) d.Set(S.Cursor + 2 * d.S8(L.ActivePlayer), (short)(step == 1 ? 11 : 0));
            Check(wrong, d, 0x0413, [(ushort)step], ph => Act(() => ph.MoveCursor(step)), $"state {i}, step {step}");
            d = State(r);
            d.Set(L.ActivePlayer, (sbyte)r.Range(0, 3));
            Check(wrong, d, 0x04D4, [], ph => Act(ph.TakeStation), $"state {i}");
            d = State(r);
            d.Set(L.ActivePlayer, (sbyte)r.Range(0, 3));
            Check(wrong, d, 0x0632, [], ph => (null, () => ph.BestStation()), $"state {i}");
            Check(wrong, State(r), 0x05E7, [], ph => Act(ph.SetComputerControls), $"state {i}");
        }
        for (int i = 0; i < 24; i++)
        {
            var d = State(r, humans: i % 3 != 0);
            for (int s = 0; s < 12; s++) d.Set(S.Taken + s, (byte)0);
            for (int p = 0; p < 4; p++)
            {
                short st = d.S16(L.Station + 2 * p);
                if (st != -1) d.Set(S.Taken + st, (byte)1);
                d.Set(ControlReader.MoveDelay + 4 * p, 0);
                d.Set(ControlReader.FireDelay + 4 * p, 0);
            }
            Check(wrong, d, 0x02C0, [], ph => (ph.Choose(), null), $"loop {i}", StationsDifferentialTests.ChoiceKeys(i));
            d = State(r, humans: i % 2 == 0);
            for (int p = 0; p < 4; p++)
            {
                d.Set(ControlReader.MoveDelay + 4 * p, 0);
                d.Set(ControlReader.FireDelay + 4 * p, 0);
            }
            Check(wrong, d, 0x00D4, [], ph => (ph.Selection(), null), $"selection {i}", StationsDifferentialTests.ChoiceKeys(100 + i));
        }
        AssertNone(wrong);
    }

    /// <summary>The flight without its pixel loop: reset, messages, rocket lines, schedule, position, pirates, attack, flash.</summary>
    // [DIFFERENTIAL] 1B03:0740 – instruction count
    // [DIFFERENTIAL] 1B03:0763 – instruction count (with 10EA)
    // [DIFFERENTIAL] 1B03:10EA – instruction count
    // [DIFFERENTIAL] 1B03:07C4 – instruction count (with 0D75, 1454)
    // [DIFFERENTIAL] 1B03:0849 – instruction count
    // [DIFFERENTIAL] 1B03:0CCF – instruction count
    // [DIFFERENTIAL] 1B03:0A62 – instruction count (with 131B, 1345, 128D, 139D, 13C9)
    // [DIFFERENTIAL] 1B03:0B7A – instruction count
    // [DIFFERENTIAL] 1B03:0CAC – instruction count (with 0C89)
    // [DIFFERENTIAL] 1B03:0DC0 – instruction count
    // [DIFFERENTIAL] 1B03:12D7 – instruction count
    [GameDataFact]
    public void Flight_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        var r = new Inputs(0x0705);
        Check(wrong, State(r), 0x0740, [], ph => Act(ph.ResetFlight), "reset");
        foreach (short count in new short[] { -1, 0, 1, 4, 5, 8, 11 })
        {
            var d = State(r);
            d.Set(L.ActivePlayer, (sbyte)(count & 3));
            Check(wrong, d, 0x10EA, [(ushort)S.CashBonusText, H().Dgroup, (ushort)count],
                ph => (ph.Message(S.CashBonusText, count), null), $"count {count}");
        }
        for (int i = 0; i < 400; i++)
        {
            Check(wrong, State(r), 0x0763, [], ph => (ph.OccupiedMessages(), null), $"state {i}");
            var d = State(r);
            d.Set(S.RocketTotal, (sbyte)r.Range(-3, 10));
            Check(wrong, d, 0x07C4, [], ph => (ph.PrepareRockets(), null), $"state {i}");
            d = State(r);
            int total = 0;
            for (int p = 0; p < 4; p++)
            {
                sbyte n = (sbyte)(r.Chance(20) ? 0 : r.Range(1, 13));
                d.Set(L.FieldsByKind + 4 * p + 3, n);
                d.Set(S.Launched + p, (byte)0);
                total += n;
            }
            d.Set(S.RocketTotal, (sbyte)total);
            d.Set(S.Flying, (byte)0);
            Check(wrong, d, 0x0849, [], ph => Act(ph.ScheduleLaunches), $"state {i}");
            d = State(r);
            int pl = r.Range(0, 3);
            d.Set(L.ActivePlayer, (sbyte)pl);
            d.Set(L.Station + 2 * pl, (short)r.Range(0, 11));
            short x = d.S16(S.StationX + 2 * d.S16(L.Station + 2 * pl));
            short target = (short)(r.Chance(10) ? x + 8 : r.Range(10, 308));
            short progress = (short)(r.Chance(10) ? (r.Chance(50) ? 0 : 0x59) : r.Range(0, 0x59));
            Check(wrong, d, 0x0CCF, [(ushort)target, (ushort)progress], ph => Act(() => ph.RocketPosition(target, progress)),
                $"state {i}, target {target}, progress {progress}");
            Check(wrong, State(r), 0x0A62, [], ph => Act(ph.PirateStep), $"state {i}");
            d = State(r);
            d.Set(L.ActivePlayer, (sbyte)r.Range(0, 3));
            d.Set(S.RocketY, (short)(r.Chance(20) ? 0xBE + r.Range(0, 1) : r.Range(0, 199)));
            Check(wrong, d, 0x0B7A, [], ph => Act(ph.AttackDecision), $"state {i}");
            d = State(r);
            for (int p = 0; p < 4; p++)
                if (r.Chance(40)) d.Set(S.Lost + p, d.S8(L.FieldsByKind + 4 * p + 3));
            Check(wrong, d, 0x0DC0, [], ph => (ph.AllLostMessages(), null), $"state {i}");
            short period = (short)r.Range(-1, 12);
            Check(wrong, State(r), 0x12D7, [(ushort)period], ph => Act(() => ph.AnimateLights(period)), $"state {i}");
            if (i < 40)
            {
                d = State(r);
                Check(wrong, d, 0x0C89, [], ph => (ph.FlashStep(), null), $"step {i}");
                Check(wrong, d, 0x0CAC, [], ph => (ph.FlashOut(), null), $"out {i}");
            }
        }
        AssertNone(wrong);
    }

    /// <summary>The end: lost rocket fields with 0609:10D2 and the bonuses with LDIV and the messages.</summary>
    // [DIFFERENTIAL] 1B03:0E11 – instruction count (with 0609:10D2)
    // [DIFFERENTIAL] 1B03:0EA9 – instruction count (with 10EA and LDIV 0000:4F89)
    [GameDataFact]
    public void End_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        var r = new Inputs(0x0EA9);
        for (int i = 0; i < 300; i++)
            Check(wrong, State(r), 0x0E11, [], ph => Act(ph.RemoveLostFields), $"state {i}");
        for (int i = 0; i < 1200; i++)
        {
            var d = State(r);
            if (r.Chance(30)) d.Set(L.Cash + 4 * r.Range(0, 3), r.Chance(50) ? 1000 : 999);
            for (int p = 0; p < 4; p++)
            {
                if (r.Chance(50)) d.Set(L.Oil + 2 * p, (short)r.Range(17, 40));
                if (r.Chance(50)) d.Set(L.GemCredit + 2 * p, (short)r.Range(1700, 2000));
            }
            Check(wrong, d, 0x0EA9, [], ph => (ph.Bonuses(), null), $"state {i}");
        }
        AssertNone(wrong);
    }
}
