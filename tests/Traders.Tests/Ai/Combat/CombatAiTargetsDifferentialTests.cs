using Traders.Core.Ai;
using Traders.Core.Ai.Combat;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using static Traders.Core.Ai.Combat.CombatAiLayout;

namespace Traders.Tests.Ai.Combat;

/// <summary>
/// Differential tests of the battle AI entries 150F:000B, 1736, 1774, 18A0, 18F1, 1A8E, 1AD8 and 1BFE (finding
/// docs/routines/150F_0000_kampf_ki.md). Each case builds a data segment from the load image with randomised battle fields
/// (own seed per case, <c>new Random(seed + n)</c>), runs the original by a direct far call and the port on a copy, and compares
/// the whole data segment, the random state DS:10D2, the number of draws and AL/AX. Inputs cover the signed and unsigned edges
/// of every comparison: players 0…3 and stray values (4, negative), battle levels around ±1 and negative bytes, the word gates
/// around 20 and above 7FFFh, odd and even (also negative) cash, reach bytes 0/1/2/negative, robot type FFh and other negative bytes.
/// </summary>
public class CombatAiTargetsDifferentialTests
{
    private static readonly Lazy<CombatAiHarness> Shared = new(() => new CombatAiHarness());

    private static byte Player(Random r) => r.Next(14) switch
    {
        0 => 4,
        1 => (byte)r.Next(0xFD, 0x100), // -3..-1
        _ => (byte)r.Next(4),
    };

    private static byte Small(Random r, int max) => r.Next(10) == 0 ? (byte)r.Next(0x80, 0x100) : (byte)r.Next(max + 1);

    /// <summary>A target or threat byte: FFh (none), a player, rarely 4 or another negative byte.</summary>
    private static byte Slot(Random r) => r.Next(8) switch
    {
        0 or 1 or 2 => 0xFF,
        3 => (byte)(r.Next(2) == 0 ? 4 : r.Next(0x80, 0xFF)),
        _ => (byte)r.Next(4),
    };

    private static ushort Gate(Random r, int edge) => r.Next(5) switch
    {
        0 => (ushort)r.Next(0x10000),
        1 => (ushort)(0x8000 + r.Next(4)),
        2 => (ushort)r.Next(edge - 1, edge + 2),
        3 => 0,
        _ => (ushort)r.Next(0, 3 * edge),
    };

    /// <summary>Randomised battle state around the fields read by the entries; the bytes before and after each array too.</summary>
    internal static Dgroup Arrange(CombatAiHarness h, Random r)
    {
        var d = h.Fresh();
        d.Set(DgroupLayout.ActivePlayer, Player(r));
        for (int i = -3; i < 5; i++)
        {
            d.Set(DgroupLayout.IsComputer + i, (byte)(r.Next(10) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(AttackTarget + i, Slot(r));
            d.Set(Threat + i, Slot(r));
            d.Set(Goal + i, (byte)(r.Next(10) == 0 ? r.Next(256) : r.Next(3)));
            d.Set(DgroupLayout.RobotIndex + i, Slot(r));
            d.Set(RobotSharedLayout.BattleLevel + i, Small(r, 8));
            d.Set(DgroupLayout.Rank + i, Small(r, 3));
            d.Set(BattleFieldLayout.RobotFrame + i, (byte)(r.Next(8) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(DgroupLayout.Robot377C + i, (byte)(r.Next(8) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(DgroupLayout.RobotType + i, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(10) == 0 ? r.Next(0x80, 0xFF) : r.Next(4)));
            d.Set(DgroupLayout.Robot2EF8 + 2 * i, Gate(r, 30));
            d.Set(DgroupLayout.Robot376C + 4 * i, Gate(r, 20));
            d.Set(DgroupLayout.Robot376E + 4 * i, r.Next(2) == 0 ? (ushort)0 : Gate(r, 1));
            d.Set(DgroupLayout.Cash + 4 * i, r.Next(4) == 0 ? r.Next(int.MinValue, int.MaxValue) : r.Next(-3, 5000));
            for (int k = 0; k < 6; k++) d.Set(DgroupLayout.RobotParts + 6 * i + k, (byte)(r.Next(4) == 0 ? r.Next(256) : r.Next(30)));
            for (int k = 0; k < LineupLayout.MarkerSlots; k++)
                d.Set(LineupLayout.MarkerX + 7 * i + k, (byte)(r.Next(2) == 0 ? 0xFF : r.Next(26)));
        }
        for (int i = -12; i < 20; i++)
            d.Set(RobotBattlePreparation.Reach + i, (byte)(r.Next(10) == 0 ? r.Next(0x80, 0x100) : r.Next(3)));
        d.Set(CommonTarget, r.Next(3) == 0 ? Slot(r) : (byte)0xFF);
        d.Set(DgroupLayout.RandomSeed, (uint)r.Next());
        return d;
    }

    private static short Arg(Random r) => (short)(r.Next(10) switch
    {
        0 => r.Next(-4, 0),
        1 => 4,
        2 => r.Next(0x100, 0x104) | (r.Next(2) == 0 ? 0 : 0xFF00), // the low byte is the player, the high byte is ignored
        _ => r.Next(4),
    });

    // [DIFFERENTIAL] 150F:000B
    [GameDataFact]
    public void ResetOrders_matches_the_original()
    {
        var h = Shared.Value;
        for (int n = 0; n < 300; n++)
        {
            var r = new Random(0x000B + n);
            var d = Arrange(h, r);
            short p = Arg(r);
            h.Compare($"000B({p}) case {n}", d, 0x000B, [(ushort)p], (x, _) => { CombatAi.ResetOrders(x, p); return null; });
        }
    }

    // [DIFFERENTIAL] 150F:1736
    [GameDataFact]
    public void DropTarget_matches_the_original()
    {
        var h = Shared.Value;
        int resets = 0;
        for (int n = 0; n < 1000; n++)
        {
            var r = new Random(0x1736 + n);
            var d = Arrange(h, r);
            short target = r.Next(4) == 0 ? (short)(0xFF | (r.Next(2) == 0 ? 0 : 0x100)) : Arg(r);
            h.Calls.Clear();
            h.Compare($"1736({target}) case {n}", d, 0x1736, [(ushort)target], (x, _) => { CombatAi.DropTarget(x, target); return null; });
            resets += h.Calls.GetValueOrDefault((ushort)0x000B);
        }
        Assert.True(resets > 60, $"only {resets} resets reached");
    }

    // [DIFFERENTIAL] 150F:1774
    [GameDataFact]
    public void React_matches_the_original()
    {
        var h = Shared.Value;
        int draws = 0, taken = 0, dropped = 0;
        for (int n = 0; n < 4000; n++)
        {
            var r = new Random(0x1774 + n);
            var d = Arrange(h, r);
            short p = Arg(r);
            short flag = (short)(r.Next(3) switch { 0 => 0, 1 => 0x100, _ => r.Next(1, 3) }); // 100h: low byte 0
            int q = (sbyte)p;
            byte alertedBefore = d.U8((ushort)(Alerted + q)), targetBefore = d.U8((ushort)(AttackTarget + q));
            draws += h.Compare($"1774({p}, {flag}) case {n}", d, 0x1774, [(ushort)p, (ushort)flag],
                (x, rnd) =>
                {
                    CombatAi.React(x, rnd, p, flag);
                    if (x.U8((ushort)(Alerted + q)) == 1 && alertedBefore != 1) taken++;
                    if (x.U8((ushort)(AttackTarget + q)) == 0xFF && targetBefore != 0xFF) dropped++;
                    return null;
                });
        }
        Assert.True(draws > 80 && taken > 80 && dropped > 10, $"branches: draws {draws}, taken {taken}, dropped {dropped}");
    }

    // [DIFFERENTIAL] 150F:1A8E
    [GameDataFact]
    public void CanReach_matches_the_original()
    {
        var h = Shared.Value;
        int ones = 0;
        for (int n = 0; n < 800; n++)
        {
            var r = new Random(0x1A8E + n);
            var d = Arrange(h, r);
            short q = Arg(r);
            h.Compare($"1A8E({q}) case {n}", d, 0x1A8E, [(ushort)q], (x, _) =>
            {
                byte al = CombatAi.CanReach(x, q);
                ones += al;
                return al;
            }, width: 1);
        }
        Assert.True(ones > 100, $"only {ones} cases returned 1");
    }

    // [DIFFERENTIAL] 150F:1AD8
    [GameDataFact]
    public void Strength_matches_the_original()
    {
        var h = Shared.Value;
        for (int n = 0; n < 800; n++)
        {
            var r = new Random(0x1AD8 + n);
            var d = Arrange(h, r);
            short q = Arg(r);
            h.Compare($"1AD8({q}) case {n}", d, 0x1AD8, [(ushort)q], (x, _) => CombatAi.Strength(x, q));
        }
    }

    /// <summary>Strength with all seven markers used, the type byte at its edges and Robot2EF8 just below and at 70.</summary>
    // [DIFFERENTIAL] 150F:1AD8
    [GameDataFact]
    public void Strength_edges_match_the_original()
    {
        var h = Shared.Value;
        byte[] types = [0xFF, 0xFE, 0x80, 0x7F, 0, 3];
        ushort[] gates = [0, 9, 69, 70, 71, 0x7FFF, 0x8000, 0xFFFF];
        int n = 0;
        foreach (byte type in types)
            foreach (ushort gate in gates)
            {
                var d = h.Fresh();
                for (int k = 0; k < 7; k++) d.Set(LineupLayout.MarkerX + 7 + k, (byte)k);
                d.Set(DgroupLayout.RobotType + 1, type);
                d.Set(DgroupLayout.Robot2EF8 + 2, gate);
                h.Compare($"1AD8 edge type {type:X2} gate {gate:X4}", d, 0x1AD8, [1], (x, _) => CombatAi.Strength(x, 1));
                n++;
            }
        Assert.Equal(types.Length * gates.Length, n);
    }

    // [DIFFERENTIAL] 150F:1BFE
    [GameDataFact]
    public void ChooseThreat_matches_the_original()
    {
        var h = Shared.Value;
        int found = 0;
        for (int n = 0; n < 2000; n++)
        {
            var r = new Random(0x1BFE + n);
            var d = Arrange(h, r);
            h.Compare($"1BFE case {n}", d, 0x1BFE, [], (x, _) =>
            {
                CombatAi.ChooseThreat(x);
                if (x.U8((ushort)(Goal + x.S8(DgroupLayout.ActivePlayer))) == 1
                    && d.U8((ushort)(Goal + d.S8(DgroupLayout.ActivePlayer))) != 1) found++;
                return null;
            });
        }
        Assert.True(found > 80, $"only {found} threats found");
    }

    // [DIFFERENTIAL] 150F:18F1
    [GameDataFact]
    public void ChooseAttackTarget_matches_the_original()
    {
        var h = Shared.Value;
        int draws = 0, chosen = 0, common = 0;
        for (int n = 0; n < 2000; n++)
        {
            var r = new Random(0x18F1 + n);
            var d = Arrange(h, r);
            if (n % 2 == 0) Favour(d, r);
            draws += h.Compare($"18F1 case {n}", d, 0x18F1, [], (x, rnd) =>
            {
                CombatAi.ChooseAttackTarget(x, rnd);
                short c = x.S8(DgroupLayout.ActivePlayer);
                if (x.U8((ushort)(AttackTarget + c)) != 0xFF)
                {
                    chosen++;
                    if (x.U8(CommonTarget) != 0xFF) common++;
                }
                return null;
            });
        }
        Assert.True(draws > 300 && chosen > 200 && common > 20, $"branches: draws {draws}, chosen {chosen}, common {common}");
    }

    // [DIFFERENTIAL] 150F:18A0
    [GameDataFact]
    public void ChooseTarget_matches_the_original()
    {
        var h = Shared.Value;
        int attack = 0, threat = 0;
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x18A0 + n);
            var d = Arrange(h, r);
            if (n % 2 == 0) Favour(d, r);
            h.Calls.Clear();
            h.Compare($"18A0 case {n}", d, 0x18A0, [], (x, rnd) => { CombatAi.ChooseTarget(x, rnd); return null; });
            if (h.Calls.GetValueOrDefault((ushort)0x18F1) > 0) attack++;
            if (h.Calls.GetValueOrDefault((ushort)0x1BFE) > 0) threat++;
        }
        Assert.True(attack > 300 && threat > 300, $"branches: 18F1 {attack}, 1BFE {threat}");
    }

    /// <summary>Moves the state of the current player past the early exits of 18F1 (gate, rank, parts) for half the cases.</summary>
    internal static void Favour(Dgroup d, Random r)
    {
        int c = d.S8(DgroupLayout.ActivePlayer);
        d.Set(DgroupLayout.Robot376C + 4 * c, (ushort)r.Next(18, 60));
        d.Set(DgroupLayout.RobotParts + 6 * c, (byte)r.Next(15, 120));
        d.Set(DgroupLayout.RobotParts + 6 * c + 1, (byte)r.Next(15, 120));
        d.Set(RobotSharedLayout.BattleLevel + c, (byte)r.Next(0, 12));
        if (r.Next(2) == 0) d.Set(DgroupLayout.Rank + c, (byte)r.Next(1, 4));
    }
}
