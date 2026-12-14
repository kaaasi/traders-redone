using Traders.Core;
using Traders.Core.Phases;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Combat.Moves;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Robots.Combat.Helpers;
using Traders.Tests.Robots.Combat.Hits;
using Traders.Tests.Robots.Combat.Moves;
using Traders.Tests.Timing;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat;

/// <summary>
/// Computing time of the battle step 0EDE:00F1 (#429, A063): the moves 016D/0224 and the shots, hits and mines 0BEF, 0FA1, 1D26,
/// 189C with all their routines charge the instructions the original executes (RefEmu, interrupts masked, the test's call
/// subtracted as in <see cref="LogicCostTests.Count"/>). The output routines the output layers count (the list routines of 0A96,
/// the text 0A69:0090 and the pixel read 23CD:06DE, which returns 0 here) are stubbed and subtracted per call; the sound call
/// 21A7:0054 is stubbed as well and its body (<see cref="Traders.Core.Sound.SoundCost"/>, partly [APPROX]) taken off the port per
/// call, so the game code is compared exactly.
/// </summary>
public class BattleStepCostTests(ITestOutputHelper output)
{
    private static readonly (ushort Seg, ushort Off)[] Outputs =
    [
        (0x0A96, 0x04D7), (0x0A96, 0x013B), (0x0A96, 0x0311), (0x0A96, 0x03FB), (0x0A96, 0x0481), (0x0A96, 0x057A),
        (0x0A96, 0x05FB), (0x0A96, 0x02D6), (0x0A96, 0x0525), (0x0A69, 0x0090), (0x21A7, 0x0054),
    ];

    /// <summary>The output routines <see cref="CombatHitsHarness"/> stubs and counts in its calls already.</summary>
    private static readonly (ushort Seg, ushort Off)[] HitsHarnessStubs =
    [
        (0x21A7, 0x0054), (0x0A96, 0x04D7), (0x0A96, 0x0311), (0x0A96, 0x013B), (0x0A69, 0x0090), (0x0A96, 0x0525),
        (0x0A96, 0x057A), (0x0A96, 0x05FB),
    ];

    /// <summary>
    /// Stubs the output routines (far return, 1 instruction) and 23CD:06DE (xor ax, ax; far return: 2); returns the instructions
    /// of the stubs run (without those of <see cref="HitsHarnessStubs"/> when <paramref name="hits"/>: the harness counts them).
    /// </summary>
    private static Func<long> Stub(OriginalProgram p, bool hits)
    {
        long n = 0;
        foreach (var (seg, off) in Outputs)
        {
            if (!hits || !HitsHarnessStubs.Contains((seg, off))) p.Machine.AddCodeHook(p.Segment(seg), off, _ => n++);
            p.Machine.Mem.Write8(p.Segment(seg), off, 0xCB);
        }
        p.Machine.AddCodeHook(p.Segment(0x23CD), 0x06DE, _ => n += 2);
        p.Machine.Mem.Write8(p.Segment(0x23CD), 0x06DE, 0x31);
        p.Machine.Mem.Write8(p.Segment(0x23CD), 0x06DF, 0xC0);
        p.Machine.Mem.Write8(p.Segment(0x23CD), 0x06E0, 0xCB);
        return () => n;
    }

    private static Dictionary<ushort, int> Reached(OriginalProgram p, ushort segment, params ushort[] entries)
    {
        var reached = new Dictionary<ushort, int>();
        foreach (ushort e in entries)
        {
            ushort at = e;
            p.Machine.AddCodeHook(p.Segment(segment), at, _ => reached[at] = reached.GetValueOrDefault(at) + 1);
        }
        return reached;
    }

    private void AssertReached(Dictionary<ushort, int> reached, ushort segment, ushort[] entries, int minimum)
    {
        output.WriteLine(string.Join(", ", entries.Select(e => $"{segment:X4}:{e:X4} {reached.GetValueOrDefault(e)}")));
        foreach (ushort e in entries)
            Assert.True(reached.GetValueOrDefault(e) >= minimum, $"{segment:X4}:{e:X4} reached {reached.GetValueOrDefault(e)} times");
    }

    private static readonly ushort[] MoveRoutines =
        [0x016D, 0x0224, 0x16D2, 0x0623, 0x06B0, 0x073E, 0x091F, 0x1CD1, 0x0548, 0x0A37, 0x09EA, 0x1AAC, 0x1851, 0x1DB2, 0x225F, 0x1FC3];

    /// <summary>
    /// The moves 0EDE:016D (mode 10h) and 0224 (mode 0Fh) on the random battle states of <see cref="CombatMovesDifferentialTests"/>:
    /// the work of the original from its entry to its return equals the port's. Counter-check (local): 59 → 58 for the cell test
    /// of 073E, or 17 → 16 for a spark of 1FC3, turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:016D – instruction count (with 16D2, 0623, 06B0, 073E, 091F, 09C3, 1CD1, 0548, 0A37, 09EA, 1E7E:09FD,
    // 1AAC, 1D67, 1DB2, 1DCF, 1C68:0E87, 1DFF, 1F78, 1FC3, 2284, 22CF, 2333, 2346, 235F, 1851, 0322, 1826, 0489, 150F:1B56,
    // 1E7E:08D3, 21AF:0412, 21AF:045E, 21FD:01BA)
    // [DIFFERENTIAL] 0EDE:0224 – instruction count (with 0535:0AE1, 0535:0B3F, 0535:095C, 225F, 1DB2)
    [GameDataFact]
    public void Moves_cost_the_instructions_of_the_original()
    {
        var h = new CombatHelpersHarness();
        var p = h.Original;
        p.Machine.Out8(0x21, 0xFF);
        var stubs = Stub(p, false);
        var reached = Reached(p, 0x0EDE, MoveRoutines);
        for (int n = 0; n < 1200; n++)
        {
            var r = new Random(0x016D + n);
            h.Begin(r, (o, q) =>
            {
                CombatMovesDifferentialTests.Arrange(o, q);
                if (n % 7 == 1) Wreck(o, q);
            });
            bool waiting = n % 3 == 0;
            long effect = Traders.Core.Sound.SoundCost.Effect(h.D), s0 = stubs();
            long original = LogicCostTests.Count(p, 0x0EDE, waiting ? (ushort)0x0224 : (ushort)0x016D, []) - (stubs() - s0);
            var cost = new LogicCost();
            if (waiting) CombatMoves.WaitMove(h.D, h.Commands, cost);
            else CombatMoves.FieldMove(h.D, h.Random, h.Commands, cost);
            long port = cost.Instructions - effect * h.Commands.Count(c => c.Kind == CombatCommandKind.Sound);
            Assert.True(original == port, $"{(waiting ? "0224" : "016D")} case {n}: original {original}, port {port}");
        }
        AssertReached(reached, 0x0EDE, MoveRoutines, 10);
    }

    /// <summary>The current robot loses its last part in this move: damage pending at a frame of the damage clock, no part of 10 or more.</summary>
    private static void Wreck(OriginalProgram o, Random r)
    {
        int p = r.Next(4);
        o.WriteByte(L.ActivePlayer, (byte)p);
        o.WriteByte((ushort)(L.RobotPhaseMode + p), 0x10);
        o.WriteWord(L.BattleCountdown, (ushort)(6 * r.Next(0, 100)));
        o.WriteByte((ushort)(L.HitFlash + p), 1);
        o.WriteByte((ushort)(L.Robot37A6 + p), (byte)r.Next(1, 40));
        for (int i = 0; i < 6; i++) o.WriteByte((ushort)(L.RobotParts + 6 * p + i), (byte)(i == r.Next(6) ? r.Next(10, 14) : r.Next(10)));
    }

    /// <summary>The mine clock of p one frame before its points: the explosion (ticks − 7), the marker (− 8), the next mine (0).</summary>
    private static void MineClock(Dgroup d, Random r)
    {
        short p = d.S8(L.ActivePlayer);
        if (p is < 0 or > 3) return;
        sbyte type = unchecked((sbyte)(d.U8(L.RobotType + p) + 1));
        short ticks = d.S16(Traders.Core.Robots.Combat.Hits.HitsLayout.MineTicks + 2 * type);
        int timer = Traders.Core.Robots.Combat.Hits.HitsLayout.MineTimer + 2 * p;
        switch (r.Next(4))
        {
            case 0: d.Set(timer, (short)(ticks - 6)); break;
            case 1: d.Set(timer, (short)(ticks - 7)); break;
            case 2: d.Set(timer, (short)1); break;
        }
    }

    private static readonly ushort[] HitRoutines =
        [0x0BEF, 0x0C0D, 0x0DC7, 0x0FA1, 0x1007, 0x1039, 0x11DA, 0x12E8, 0x136C, 0x141A, 0x167B, 0x1D26, 0x189C, 0x1B83];

    /// <summary>
    /// The shot 0EDE:0BEF, the explosion 0FA1, the cooldown 1D26 and the mines 189C on the random states of
    /// <see cref="CombatHitsDifferentialTests"/> (half of them with a hit cell in reach of the shot): the work of the original
    /// equals the port's. Counter-check (local): 52 → 51 for the reach test of 1039, or 21 → 20 for taking up the shooter in
    /// 150F:1774, turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0BEF – instruction count (with 0C0D, 0DC7, 1007, 1039, 11DA, 12E8, 136C, 141A, 167B, 09C3, 235F, 1851,
    // 150F:1774, 150F:1736, 1E7E:083F, 1E7E:08D3, 1E7E:08F1, 1E7E:0E21, LXMUL 0000:4F4E, LDIV 0000:4F89, 21FD:01BA)
    // [DIFFERENTIAL] 0EDE:0FA1 – instruction count (with 23AA)
    // [DIFFERENTIAL] 0EDE:1D26 – instruction count (with 1D67)
    // [DIFFERENTIAL] 0EDE:189C – instruction count (with 1B83, 1AAC, 1E7E:088D, 1E7E:08B5, 1E7E:0E21)
    [GameDataFact]
    public void Hits_cost_the_instructions_of_the_original()
    {
        var h = new CombatHitsHarness();
        var p = h.P;
        p.Machine.Out8(0x21, 0xFF);
        var stubs = Stub(p, true);
        var reached = Reached(p, 0x0EDE, HitRoutines);
        ushort[] entries = [0x0BEF, 0x0FA1, 0x1D26, 0x189C];
        for (int n = 0; n < 2400; n++)
        {
            var r = new Random(0x0BEF + n);
            var d = CombatHitsDifferentialTests.Arrange(h, r);
            ushort entry = entries[n % entries.Length];
            if (entry == 0x0BEF && r.Next(3) != 0) AimAtCell(d, r);
            if (entry == 0x189C) MineClock(d, r);
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), d.Bytes.AsSpan(0, 0x10000).ToArray());
            h.Calls.Clear();
            long s0 = stubs();
            long original = LogicCostTests.Count(p, 0x0EDE, entry, []) - h.Calls.Count - (stubs() - s0);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var random = new OriginalRandom(new RecordedClock([]), ported.U32(L.RandomSeed));
            var cost = new LogicCost();
            long effect = Traders.Core.Sound.SoundCost.Effect(ported), sounds = 0;
            cost.SoundIssued = () => sounds++;
            var commands = new List<HitCommand>();
            switch (entry)
            {
                case 0x0BEF: CombatHits.Fly(ported, random, commands, cost); break;
                case 0x0FA1: CombatHits.FadeExplosion(ported, cost); break;
                case 0x1D26: CombatHits.CountDownCooldown(ported, cost); break;
                default: CombatHits.Mines(ported, random, commands, cost); break;
            }
            long port = cost.Instructions - effect * sounds;
            Assert.True(original == port, $"{entry:X4} case {n}: original {original}, port {port}");
        }
        AssertReached(reached, 0x0EDE, HitRoutines, 10);
    }

    /// <summary>
    /// A flying straight shot of p with steps and range left, on a hit cell (kind 2, 4, 5, 7, 8, 10 or 3, with a robot on it for
    /// kind 5 and a marker for kind 4) or near a robot; the mine clock at its points in a third of the cases.
    /// </summary>
    private static void AimAtCell(Dgroup d, Random r)
    {
        short p = d.S8(L.ActivePlayer);
        if (p is < 0 or > 3) return;
        d.Set(L.ShotWeapon + p, (byte)0);
        d.Set(L.RocketFlying + p, (byte)1);
        d.Set(L.ShotSteps + 2 * p, (short)r.Next(0, 20));
        d.Set(L.ShotRange + 2 * p, (short)r.Next(0, 4));
        d.Set(L.ShotDirection + 2 * p, (short)r.Next(16));
        d.Set(Traders.Core.Robots.Combat.Hits.HitsLayout.LastCellX + p, (byte)0xFF);
        int x = r.Next(26), y = r.Next(1, 25);
        d.Set(L.ShotX10 + 2 * p, (short)((8 * x + 50) * 10 + r.Next(80)));
        d.Set(L.ShotY10 + 2 * p, (short)((8 * y - 9) * 10 + r.Next(80)));
        int kind = new[] { 2, 4, 5, 5, 7, 8, 10, 3 }[r.Next(8)];
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (x + dx is >= 0 and < 26 && y + dy is >= 0 and < 26)
                    d.Set(Traders.Core.Robots.Field.BattleFieldLayout.Grid + 26 * (x + dx) + y + dy, (byte)((kind << 3) | 1 | (r.Next(4) << 1)));
        int q = r.Next(4);
        d.Set(Traders.Core.Robots.Field.BattleFieldLayout.RobotX + q, (byte)(x - r.Next(2)));
        d.Set(Traders.Core.Robots.Field.BattleFieldLayout.RobotY + q, (byte)(y - r.Next(2)));
        if (kind == 4)
        {
            d.Set(Traders.Core.Robots.Lineup.LineupLayout.MarkerX + 7 * q + r.Next(7), (byte)x);
            d.Set(Traders.Core.Robots.Lineup.LineupLayout.MarkerY + 7 * q + r.Next(7), (byte)y);
        }
        if (r.Next(3) == 0) // a robot at the shot (1039)
        {
            d.Set(L.RobotPhaseMode + q, (byte)0x10);
            d.Set(L.RobotX10 + 2 * q, (short)(d.S16(L.ShotX10 + 2 * p) + r.Next(-40, 41)));
            d.Set(L.RobotY10 + 2 * q, (short)(d.S16(L.ShotY10 + 2 * p) + r.Next(-40, 41)));
        }
    }

    /// <summary>
    /// The battle step 0EDE:00F1 for all four players on the states of <see cref="CombatHitsDifferentialTests"/> with the moves'
    /// randomisation of <see cref="CombatMovesDifferentialTests"/> on top: the work of the original equals the port's
    /// (<see cref="Battle.MovesAndHits"/>). Counter-check (local): 7 → 6 for the shot state test of 00F1 turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:00F1 – instruction count (with 016D, 0224, 0BEF, 0FA1, 1D26, 189C and their routines)
    [GameDataFact]
    public void Battle_step_costs_the_instructions_of_the_original()
    {
        var h = new CombatHitsHarness();
        var p = h.P;
        p.Machine.Out8(0x21, 0xFF);
        var stubs = Stub(p, true);
        for (int n = 0; n < 600; n++)
        {
            var r = new Random(0x00F1 + n);
            var d = CombatHitsDifferentialTests.Arrange(h, r);
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), d.Bytes.AsSpan(0, 0x10000).ToArray());
            CombatMovesDifferentialTests.Arrange(p, r);
            p.WriteWord(Traders.Core.Robots.Combat.Moves.CombatMovesLayout.LeaveText + 2, 0);
            var ported = new Dgroup(p.DataSegment());
            h.Calls.Clear();
            long s0 = stubs();
            long original = LogicCostTests.Count(p, 0x0EDE, 0x00F1, []) - h.Calls.Count - (stubs() - s0);
            var random = new OriginalRandom(new RecordedClock([]), ported.U32(L.RandomSeed));
            var cost = new LogicCost();
            long effect = Traders.Core.Sound.SoundCost.Effect(ported), sounds = 0;
            cost.SoundIssued = () => sounds++;
            Battle.MovesAndHits(ported, random, new CombatHost(null, null, null, null, cost));
            long port = cost.Instructions - effect * sounds;
            Assert.True(original == port, $"00F1 case {n}: original {original}, port {port}");
        }
    }

    /// <summary>
    /// The end of the battle: the loot 0EDE:1C2D (stocks near the limit 3E7h) and the pieces 0535:06CE (random grids with every
    /// kind) on the states of <see cref="CombatHitsDifferentialTests"/>: the work of the original equals the port's.
    /// Counter-check (local): 13 → 12 for adding a part in 06CE turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:1C2D – instruction count
    // [DIFFERENTIAL] 0535:06CE – instruction count (with 0EDE:09C3)
    [GameDataFact]
    public void Battle_end_costs_the_instructions_of_the_original()
    {
        var h = new CombatHitsHarness();
        var p = h.P;
        p.Machine.Out8(0x21, 0xFF);
        int capped = 0;
        for (int n = 0; n < 400; n++)
        {
            var r = new Random(0x1C2D + n);
            var d = CombatHitsDifferentialTests.Arrange(h, r);
            short pl = d.S8(L.ActivePlayer);
            for (int w = 0; w < 4; w++)
            {
                d.Set(L.Stock + 8 * pl + 2 * w, (short)(r.Next(3) == 0 ? r.Next(-200, 1200) : r.Next(900, 1000)));
                d.Set(L.Robot3D22 + 8 * pl + 2 * w, (short)r.Next(-50, 150));
            }
            for (int i = 0; i < 26 * 26; i++)
                d.Set(Traders.Core.Robots.Field.BattleFieldLayout.Grid + i, (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(14) << 3));
            bool loot = n % 2 == 0;
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), d.Bytes.AsSpan(0, 0x10000).ToArray());
            long original = loot ? LogicCostTests.Count(p, 0x0EDE, 0x1C2D, []) : LogicCostTests.Count(p, 0x0535, 0x06CE, []);
            var ported = new Dgroup((byte[])d.Bytes.Clone());
            var cost = new LogicCost();
            if (loot) Battle.Payout(ported, cost);
            else Battle.CountPieces(ported, cost);
            Assert.True(original == cost.Instructions, $"{(loot ? "1C2D" : "06CE")} case {n}: original {original}, port {cost.Instructions}");
            if (loot && Enumerable.Range(0, 4).Any(w => ported.S16(L.Stock + 8 * pl + 2 * w) == 999)) capped++;
        }
        Assert.True(capped > 20, $"only {capped} cases at the limit");
    }
}
