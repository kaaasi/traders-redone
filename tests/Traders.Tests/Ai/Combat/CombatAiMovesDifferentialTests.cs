using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Ai.Combat;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using static Traders.Core.Ai.Combat.CombatAiLayout;

namespace Traders.Tests.Ai.Combat;

/// <summary>
/// Differential tests of the battle start 150F:004C, the move choice 06E4 and the dispatcher 07C2 with its callees (finding
/// docs/routines/150F_0000_kampf_ki.md, part 2). Each case builds a data segment from the load image with randomised battle
/// fields (own seed per case, <c>new Random(seed + n)</c>) on top of those of part 1, runs the original by a direct far call
/// and the port on a copy, and compares the whole data segment, the random state DS:10D2, the number of draws and AL where
/// the routine returns a value. Expected values come only from the RefEmu. Counters of the inner calls (original) show that
/// the branches are reached. Coordinates stay in the field (cells 0…26, grid stride 26, plan 8×8), so the original never
/// divides by zero; the field edge (cells 0/1 and 24…26, plan 0/1 and 6/7) is drawn often.
/// </summary>
public class CombatAiMovesDifferentialTests
{
    private static readonly Lazy<CombatAiHarness> Shared = new(() => new CombatAiHarness());

    private static byte Cell(Random r) => r.Next(4) switch
    {
        0 => (byte)r.Next(0, 3),
        1 => (byte)r.Next(23, 27),
        _ => (byte)r.Next(27),
    };

    private static byte OrderSlot(Random r) => r.Next(3) == 0 ? (byte)0xFF : Cell(r);

    private static ushort Pixel(Random r, ushort near) => r.Next(4) switch
    {
        0 => near,
        1 => (ushort)(near + r.Next(-60, 61)),
        _ => (ushort)r.Next(400, 2800),
    };

    private static uint Frames(Random r) => r.Next(6) switch
    {
        0 => 0,
        1 => (uint)r.Next(1, 3),
        2 => (uint)r.Next(23, 27),
        3 => (uint)r.Next(48, 52),
        4 => 0x10000u + (uint)r.Next(3),
        _ => (uint)r.Next(),
    };

    /// <summary>
    /// The fields of part 1 (<see cref="CombatAiTargetsDifferentialTests.Arrange"/>) plus the move state of the four players,
    /// the grid, the plan, the path map, the corner cells and the battle counters. The current player is 0…3.
    /// </summary>
    internal static Dgroup Arrange(CombatAiHarness h, Random r)
    {
        var d = CombatAiTargetsDifferentialTests.Arrange(h, r);
        d.Set(DgroupLayout.ActivePlayer, (byte)r.Next(4));
        for (int i = 0; i < 4; i++)
        {
            d.Set(AttackTarget + i, r.Next(3) == 0 ? (byte)0xFF : (byte)r.Next(4));
            d.Set(ControlReader.Bits + i, (byte)r.Next(256));
            d.Set(DgroupLayout.RobotPhaseMode + i, (byte)(r.Next(3) switch { 0 => 0x0F, 1 => 0x10, _ => r.Next(256) }));
            d.Set(DgroupLayout.RobotFights + i, (byte)r.Next(2));
            d.Set(DgroupLayout.Robot43C6 + i, r.Next(3) == 0 ? OrderSlot(r) : (byte)0xFF);
            d.Set(Order43CA + i, Cell(r));
            d.Set(Order37C8 + i, r.Next(3) == 0 ? (byte)(r.Next(4) == 0 ? r.Next(256) : r.Next(16)) : (byte)0xFF);
            d.Set(Order3480 + i, r.Next(3) == 0 ? OrderSlot(r) : (byte)0xFF);
            d.Set(Order3484 + i, Cell(r));
            d.Set(Order48E4 + i, r.Next(3) == 0 ? OrderSlot(r) : (byte)0xFF);
            d.Set(Order48E8 + i, Cell(r));
            d.Set(Order37AB + i, (byte)(r.Next(5) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(DgroupLayout.Robot45C0 + i, (byte)(r.Next(5) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(Order3CCD + i, (byte)r.Next(3));
            d.Set(Order4BA4 + i, (byte)r.Next(3));
            d.Set(DgroupLayout.Robot4BBA + i, (byte)(r.Next(3) switch { 0 => 0xFF, 1 => 0, _ => r.Next(256) }));
            d.Set(Alerted + i, (byte)(r.Next(5) == 0 ? r.Next(256) : r.Next(12)));
            d.Set(ThreatFire + i, (byte)r.Next(2));
            d.Set(ThreatMove + i, (byte)r.Next(2));
            byte cx = Cell(r), cy = Cell(r);
            d.Set(DgroupLayout.RobotCellX + 2 * i, (ushort)cx);
            d.Set(DgroupLayout.RobotCellY + 2 * i, (ushort)cy);
            d.Set(DgroupLayout.RobotX10 + 2 * i, Pixel(r, (ushort)((8 * cx + 0x35) * 10)));
            d.Set(DgroupLayout.RobotY10 + 2 * i, Pixel(r, (ushort)((8 * cy - 4) * 10)));
            d.Set(DgroupLayout.RobotDirection + 2 * i, (ushort)(r.Next(6) switch { 0 => r.Next(-20, 0), 1 => r.Next(16, 40), _ => r.Next(16) }));
            d.Set(DgroupLayout.ShotState + 2 * i, (ushort)(r.Next(3) == 0 ? r.Next(3) : 0));
            d.Set(DgroupLayout.LaserCooldown + 2 * i, (ushort)(r.Next(3) == 0 ? r.Next(0x10000) : 0));
            d.Set(DgroupLayout.Robot3C98 + 4 * i, Frames(r));
            d.Set(BattleFieldLayout.StartX + i, r.Next(3) == 0 ? cx : Cell(r));
            d.Set(BattleFieldLayout.StartY + i, r.Next(3) == 0 ? cy : Cell(r));
            d.Set(CornerCellX + 2 * i, (ushort)(r.Next(3) == 0 ? cx : Cell(r)));
            d.Set(CornerCellY + 2 * i, (ushort)(r.Next(3) == 0 ? cy : Cell(r)));
            for (int k = 0; k < LineupLayout.MarkerSlots; k++) d.Set(LineupLayout.MarkerY + 7 * i + k, Cell(r));
        }
        int holes = r.Next(4) == 0 ? 0 : r.Next(100);
        for (int i = 0; i < BattleFieldLayout.PlanSize * BattleFieldLayout.PlanSize; i++)
            d.Set(BattleFieldLayout.Plan + i, (byte)(r.Next(100) < holes ? 0 : r.Next(10) == 0 ? r.Next(2, 256) : 1));
        for (int i = 0; i < BattleFieldLayout.Size * BattleFieldLayout.Stride; i++)
            d.Set(BattleFieldLayout.Grid + i, (byte)(r.Next(4) switch { 0 => 0, 1 => r.Next(48, 56), 2 => r.Next(0x60, 0x70), _ => r.Next(256) }));
        for (int i = 0; i < 64; i++)
        {
            int word = 0;
            for (int k = 0; k < 4; k++) word |= (r.Next(3) == 0 ? 8 : r.Next(8)) << (4 * k);
            d.Set(RobotBattlePreparation.PathMap + 2 * i, (ushort)word);
        }
        d.Set(DgroupLayout.BattleAlive, (byte)r.Next(256));
        d.Set(DgroupLayout.BattleCountdown, (ushort)(r.Next(3) == 0 ? 50 * r.Next(-3, 200) : r.Next(0x10000)));
        return d;
    }

    private static ushort Junk(Random r, int low) => (ushort)((r.Next(2) == 0 ? 0 : r.Next(1, 256) << 8) | (low & 0xFF));

    /// <summary>Runs <paramref name="cases"/> cases of an entry without arguments; returns the inner call counts.</summary>
    private static Dictionary<ushort, int> Run(ushort entry, int cases, Func<Dgroup, OriginalRandom, int?> port, int width = 0,
        Action<Random, Dgroup>? tweak = null)
    {
        var h = Shared.Value;
        var calls = new Dictionary<ushort, int>();
        for (int n = 0; n < cases; n++)
        {
            var r = new Random(entry + n);
            var d = Arrange(h, r);
            tweak?.Invoke(r, d);
            h.Calls.Clear();
            h.Compare($"{entry:X4} case {n}", d, entry, [], port, width);
            foreach (var (k, v) in h.Calls) calls[k] = calls.GetValueOrDefault(k) + v;
        }
        return calls;
    }

    private static void AtLeast(Dictionary<ushort, int> calls, int min, params ushort[] entries)
    {
        foreach (ushort e in entries)
            Assert.True(calls.GetValueOrDefault(e) >= min, $"150F:{e:X4} reached only {calls.GetValueOrDefault(e)} times");
    }

    // [DIFFERENTIAL] 150F:004C
    [GameDataFact]
    public void StartBattle_matches_the_original()
    {
        var h = Shared.Value;
        int common = 0, draws4 = 0;
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x004C + n);
            var d = Arrange(h, r);
            d.Set(DgroupLayout.ComputerIq, (ushort)(r.Next(6) == 0 ? r.Next(0x10000) : r.Next(4)));
            d.Set(MenuLayout.AllComputers, (byte)(r.Next(3) == 0 ? r.Next(1, 256) : 0));
            d.Set(DgroupLayout.Target, r.Next(4) == 0 ? (uint)r.Next() * 3u : (uint)(10000 * r.Next(1, 6)));
            for (int i = 0; i < 4; i++)
                d.Set(DgroupLayout.Cash + 4 * i, r.Next(3) == 0 ? r.Next(-5000, 80000) : r.Next(0, 60000));
            if (n % 5 == 0)
            {
                // every wealth exactly 9·(Target / 10), the edge of the comparison (input only: the cash is shifted by the
                // difference the wealth sum of the core reports; the expected values still come from the original)
                uint threshold = d.U32(DgroupLayout.Target) / 10 * 9 + (uint)(n % 3) - 1;
                byte keep = d.U8(DgroupLayout.ActivePlayer);
                for (int i = 0; i < 4; i++)
                {
                    d.Set(DgroupLayout.ActivePlayer, (byte)i);
                    int gap = unchecked((int)threshold - Traders.Core.Rules.Wealth.Total(d));
                    d.Set(DgroupLayout.Cash + 4 * i, unchecked(d.S32(DgroupLayout.Cash + 4 * i) + gap));
                }
                d.Set(DgroupLayout.ActivePlayer, keep);
            }
            int draws = h.Compare($"004C case {n}", d, 0x004C, [], (x, rnd) => { CombatAi.StartBattle(x, rnd); return null; });
            if (draws == 2) draws4++;
            if (h.P.ReadByte((ushort)CommonTarget) != 0xFF) common++;
        }
        Assert.True(common > 150 && draws4 > 50, $"branches: common target {common}, random(4) and random(3) {draws4}");
    }

    // [DIFFERENTIAL] 150F:06E4
    [GameDataFact]
    public void ChooseMoves_matches_the_original()
    {
        var calls = Run(0x06E4, 3000, (x, rnd) => { CombatAi.ChooseMoves(x, rnd); return null; }, tweak: (r, d) =>
        {
            for (int i = 0; i < 4; i++)
                if (r.Next(2) == 0) d.Set(DgroupLayout.IsComputer + i, (byte)1);
        });
        AtLeast(calls, 50, 0x07C2, 0x18A0, 0x0844, 0x0964, 0x09CA, 0x0C60, 0x0AB4, 0x0FD4, 0x100B);
    }

    // [DIFFERENTIAL] 150F:07C2
    [GameDataFact]
    public void Dispatch_matches_the_original()
    {
        var calls = Run(0x07C2, 3000, (x, rnd) => { CombatAi.Dispatch(x, rnd); return null; }, tweak: (r, d) =>
        {
            // thin out the order slots so that the later branches of the dispatcher are reached too
            short c = d.S8(DgroupLayout.ActivePlayer);
            foreach (int slot in new[] { DgroupLayout.Robot43C6, Order37C8, Order3480, Threat, Order48E4 })
                if (r.Next(2) == 0) d.Set(slot + c, (byte)0xFF);
        });
        AtLeast(calls, 50, 0x0844, 0x0964, 0x09CA, 0x0C60, 0x0AB4, 0x0FD4, 0x100B);
    }

    // [DIFFERENTIAL] 150F:0844
    // [DIFFERENTIAL] 150F:15F2
    [GameDataFact]
    public void FollowOrder43C6_matches_the_original()
    {
        var calls = Run(0x0844, 2000, (x, _) => { CombatAi.FollowOrder43C6(x); return null; },
            tweak: (r, d) => d.Set(DgroupLayout.Robot43C6 + d.S8(DgroupLayout.ActivePlayer), Cell(r)));
        AtLeast(calls, 300, 0x15F2);
    }

    // [DIFFERENTIAL] 150F:0964
    [GameDataFact]
    public void Turn_matches_the_original() =>
        Run(0x0964, 2000, (x, _) => { CombatAi.Turn(x); return null; }, tweak: (r, d) =>
        {
            short c = d.S8(DgroupLayout.ActivePlayer);
            if (r.Next(4) == 0) d.Set(Order37C8 + c, d.U8(DgroupLayout.RobotDirection + 2 * c));
            else if (r.Next(3) == 0) d.Set(Order37C8 + c, (byte)r.Next(0x70, 0x100)); // byte differences beyond ±127
        });

    // [DIFFERENTIAL] 150F:09CA
    // [DIFFERENTIAL] 150F:0BB6
    // [DIFFERENTIAL] 150F:1629
    // [DIFFERENTIAL] 150F:12CF
    [GameDataFact]
    public void FollowOrder3480_matches_the_original()
    {
        var calls = Run(0x09CA, 3000, (x, _) => { CombatAi.FollowOrder3480(x); return null; }, tweak: (r, d) =>
        {
            short c = d.S8(DgroupLayout.ActivePlayer);
            d.Set(Order3480 + c, Cell(r));
            if (r.Next(3) == 0)
            {
                d.Set(Order3480 + c, d.U8(DgroupLayout.RobotCellX + 2 * c));
                d.Set(Order3484 + c, d.U8(DgroupLayout.RobotCellY + 2 * c));
            }
        });
        AtLeast(calls, 100, 0x0BB6, 0x1629, 0x12CF);
    }

    // [DIFFERENTIAL] 150F:0AB4
    // [DIFFERENTIAL] 150F:15E2
    [GameDataFact]
    public void FollowOrder48E4_matches_the_original()
    {
        var calls = Run(0x0AB4, 3000, (x, _) => { CombatAi.FollowOrder48E4(x); return null; }, tweak: (r, d) =>
        {
            short c = d.S8(DgroupLayout.ActivePlayer);
            d.Set(Order48E4 + c, Cell(r));
            if (r.Next(3) == 0)
            {
                d.Set(Order48E4 + c, d.U8(DgroupLayout.RobotCellX + 2 * c));
                d.Set(Order48E8 + c, d.U8(DgroupLayout.RobotCellY + 2 * c));
            }
        });
        AtLeast(calls, 100, 0x0BB6, 0x15E2, 0x12CF);
    }

    // [DIFFERENTIAL] 150F:0BB6
    // [DIFFERENTIAL] 150F:0C0B
    // [DIFFERENTIAL] 150F:0FD4
    [GameDataFact]
    public void Fire_checks_match_the_original()
    {
        Run(0x0BB6, 1000, (x, _) => { CombatAi.FireIfReady(x); return null; });
        Run(0x0C0B, 1000, (x, _) => { CombatAi.FireIfClose(x); return null; });
        Run(0x0FD4, 1000, (x, _) => { CombatAi.WaitToFire(x); return null; });
    }

    // [DIFFERENTIAL] 150F:0C60
    // [DIFFERENTIAL] 150F:0C7E
    // [DIFFERENTIAL] 150F:0DCC
    // [DIFFERENTIAL] 150F:0DEC
    // [DIFFERENTIAL] 150F:0FA3
    // [DIFFERENTIAL] 150F:1644
    [GameDataFact]
    public void AnswerThreat_matches_the_original()
    {
        var calls = Run(0x0C60, 6000, (x, rnd) => { CombatAi.AnswerThreat(x, rnd); return null; }, tweak: (r, d) =>
        {
            short c = d.S8(DgroupLayout.ActivePlayer);
            if (r.Next(4) != 0) d.Set(Threat + c, (byte)r.Next(4));
            if (r.Next(2) == 0) d.Set(Goal + c, (byte)1);
            if (r.Next(2) == 0) d.Set(Alerted + c, (byte)r.Next(0, 2));
            if (r.Next(2) == 0) d.Set(DgroupLayout.RobotIndex + d.S8(Threat + c), (byte)c);
        });
        AtLeast(calls, 100, 0x0C7E, 0x0DEC, 0x0DCC, 0x0FA3, 0x0C0B, 0x0BB6, 0x1644, 0x12CF);
    }

    // [DIFFERENTIAL] 150F:100B
    // [DIFFERENTIAL] 150F:13C6
    // [DIFFERENTIAL] 150F:140E
    // [DIFFERENTIAL] 150F:11E9
    // [DIFFERENTIAL] 150F:15AB
    [GameDataFact]
    public void NewOrder_matches_the_original()
    {
        var calls = Run(0x100B, 6000, (x, rnd) => { CombatAi.NewOrder(x, rnd); return null; }, tweak: (r, d) =>
        {
            short c = d.S8(DgroupLayout.ActivePlayer);
            // cells 1…24 keep the plan cell (cell − 1) / 3 within 0…7, as in the game; corners often
            int Edge() => r.Next(3) switch { 0 => r.Next(1, 7), 1 => r.Next(19, 25), _ => r.Next(1, 25) };
            d.Set(DgroupLayout.RobotCellX + 2 * c, (ushort)Edge());
            d.Set(DgroupLayout.RobotCellY + 2 * c, (ushort)Edge());
            if (r.Next(3) == 0) d.Set(Goal + c, (byte)2);
            if (r.Next(4) == 0)
            {
                d.Set(BattleFieldLayout.StartX + c, d.U8(DgroupLayout.RobotCellX + 2 * c));
                d.Set(BattleFieldLayout.StartY + c, d.U8(DgroupLayout.RobotCellY + 2 * c));
            }
        });
        AtLeast(calls, 50, 0x13C6, 0x140E, 0x11E9, 0x15AB, 0x000B, 0x18A0);
    }

    // [DIFFERENTIAL] 150F:11E9
    [GameDataFact]
    public void Step_matches_the_original()
    {
        var h = Shared.Value;
        int turned = 0;
        for (int n = 0; n < 3000; n++)
        {
            var r = new Random(0x11E9 + n);
            var d = Arrange(h, r);
            short c = d.S8(DgroupLayout.ActivePlayer);
            d.Set(DgroupLayout.RobotCellX + 2 * c, (ushort)r.Next(-3, 28));
            d.Set(DgroupLayout.RobotCellY + 2 * c, (ushort)r.Next(-3, 28));
            byte x = (byte)r.Next(-1, 9), y = (byte)r.Next(-1, 9), s = (byte)(r.Next(4) == 0 ? 8 : r.Next(-1, 9));
            h.Compare($"11E9({x}, {y}, {s}) case {n}", d, 0x11E9, [Junk(r, x), Junk(r, y), Junk(r, s)], (z, rnd) =>
            {
                byte e = CombatAi.Step(z, rnd, x, y, s);
                if (e != s) turned++;
                return e;
            }, 1);
        }
        Assert.True(turned > 300, $"only {turned} steps changed");
    }

    // [DIFFERENTIAL] 150F:12CF
    [GameDataFact]
    public void Heading_matches_the_original()
    {
        var h = Shared.Value;
        int none = 0;
        for (int n = 0; n < 4000; n++)
        {
            var r = new Random(0x12CF + n);
            var d = Arrange(h, r);
            int span = r.Next(2) == 0 ? 30 : 300;
            short x0 = (short)r.Next(-2, span), y0 = (short)r.Next(-2, span);
            short x1 = r.Next(6) == 0 ? x0 : (short)r.Next(-2, span), y1 = r.Next(6) == 0 ? y0 : (short)r.Next(-2, span);
            h.Compare($"12CF({x0}, {y0}, {x1}, {y1}) case {n}", d, 0x12CF, [(ushort)x0, (ushort)y0, (ushort)x1, (ushort)y1], (z, _) =>
            {
                byte v = CombatAi.Heading(z, x0, y0, x1, y1);
                if (v == 0xFF) none++;
                return v;
            }, 1);
        }
        Assert.True(none > 200, $"only {none} headings FFh");
    }

    // [DIFFERENTIAL] 150F:13C6
    [GameDataFact]
    public void Corner_matches_the_original()
    {
        var h = Shared.Value;
        var d = h.Fresh();
        for (int x = -3; x < 11; x++)
        for (int y = -3; y < 11; y++)
        {
            byte bx = (byte)x, by = (byte)y;
            h.Compare($"13C6({x}, {y})", d, 0x13C6, [(ushort)(bx | 0x5500), (ushort)(by | 0xAA00)], (_, _) => CombatAi.Corner(bx, by), 1);
        }
        foreach (byte b in new byte[] { 0x7F, 0x80, 0xFF })
            h.Compare($"13C6({b}, {b})", d, 0x13C6, [b, b], (_, _) => CombatAi.Corner(b, b), 1);
    }

    // [DIFFERENTIAL] 150F:140E
    [GameDataFact]
    public void ApproachTarget_matches_the_original()
    {
        int ones = 0;
        var calls = Run(0x140E, 3000, (x, _) =>
        {
            byte v = CombatAi.ApproachTarget(x);
            if (v == 1) ones++;
            return v;
        }, 1, (r, d) =>
        {
            short c = d.S8(DgroupLayout.ActivePlayer);
            short a = (short)r.Next(4);
            d.Set(AttackTarget + c, (byte)a);
            if (r.Next(3) == 0)
                for (int k = 0; k < LineupLayout.MarkerSlots; k++) d.Set(LineupLayout.MarkerX + 7 * a + k, (byte)0xFF);
            if (r.Next(4) == 0) d.Set(DgroupLayout.RobotCellX + 2 * c, (ushort)r.Next(0x80, 0x100)); // byte distances above 127
        });
        Assert.True(ones > 500 && ones < 2900, $"{ones} of 3000 returned 1");
        AtLeast(calls, 500, 0x15AB);
    }

    // [DIFFERENTIAL] 150F:15AB
    // [DIFFERENTIAL] 150F:15F2
    [GameDataFact]
    public void Order_setters_match_the_original()
    {
        var h = Shared.Value;
        for (int n = 0; n < 300; n++)
        {
            var r = new Random(0x15AB + n);
            var d = Arrange(h, r);
            byte x = (byte)r.Next(256), y = (byte)r.Next(256), f = (byte)r.Next(3);
            h.Compare($"15AB case {n}", d, 0x15AB, [Junk(r, x), Junk(r, y), Junk(r, f)], (z, _) => { CombatAi.SetOrder48E4(z, x, y, f); return null; });
            h.Compare($"15F2 case {n}", d, 0x15F2, [Junk(r, x), Junk(r, y), Junk(r, f)], (z, _) => { CombatAi.SetOrder3480(z, x, y, f); return null; });
            h.Compare($"15E2 case {n}", d, 0x15E2, [], (z, _) => { CombatAi.ClearOrder48E4(z); return null; });
            h.Compare($"1629 case {n}", d, 0x1629, [], (z, _) => { CombatAi.ClearOrder3480(z); return null; });
            h.Compare($"0DCC case {n}", d, 0x0DCC, [], (z, _) => { CombatAi.GiveUpThreat(z); return null; });
            h.Compare($"0FA3 case {n}", d, 0x0FA3, [], (z, _) => { CombatAi.DropGoal(z); return null; });
        }
    }

    // [DIFFERENTIAL] 150F:1644
    [GameDataFact]
    public void InRange_matches_the_original()
    {
        var h = Shared.Value;
        int ones = 0;
        for (int n = 0; n < 4000; n++)
        {
            var r = new Random(0x1644 + n);
            var d = Arrange(h, r);
            short c = d.S8(DgroupLayout.ActivePlayer);
            short x0 = d.S16(DgroupLayout.RobotX10 + 2 * c), y0 = d.S16(DgroupLayout.RobotY10 + 2 * c);
            int reach = r.Next(2) == 0 ? 80 : 600;
            short x = r.Next(5) == 0 ? x0 : (short)(x0 + r.Next(-reach, reach + 1));
            short y = r.Next(5) == 0 ? y0 : (short)(y0 + r.Next(-reach, reach + 1));
            if (r.Next(10) == 0) x = (short)r.Next(-0x8000, 0x8000);
            h.Compare($"1644({x}, {y}) case {n}", d, 0x1644, [(ushort)x, (ushort)y], (z, _) =>
            {
                byte v = CombatAi.InRange(z, x, y);
                ones += v;
                return v;
            }, 1);
        }
        Assert.True(ones > 500 && ones < 3500, $"{ones} of 4000 in range");
    }
}
