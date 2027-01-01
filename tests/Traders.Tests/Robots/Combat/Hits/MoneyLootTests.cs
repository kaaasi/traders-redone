using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.State;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Hits;

/// <summary>
/// The money loot of the robots with 32 bits (#541): 0EDE:141A takes 4 to 20 percent of the loser's cash, 0EDE:1C2D pays the
/// winner. Several hits in a row on one state in the port and in the original with the correction
/// (<see cref="CorrectedOriginal.CorrectMoney"/>); the sum of all cash after the payout is the one before the battle.
/// </summary>
public class MoneyLootTests(ITestOutputHelper output)
{
    private const int M = 1_000_000;

    /// <summary>A state of the battle with <paramref name="cash"/>, no loot yet, and part 1 of every robot (the money share).</summary>
    private static Dgroup Arrange(CombatHitsHarness h, int[] cash, byte part)
    {
        var d = h.Fresh();
        for (int p = 0; p < 4; p++)
        {
            d.Set(L.Cash + 4 * p, cash[p]);
            d.Set(L.RobotParts + 6 * p + 1, part);
            for (int w = 0; w < 4; w++) d.Set(L.Stock + 8 * p + 2 * w, (short)100);
        }
        return d;
    }

    private static long Sum(Dgroup d) => Enumerable.Range(0, 4).Sum(p => (long)d.S32(L.Cash + 4 * p));

    /// <summary>Hits (winner, loser) in order, then the payout for all four, on both sides; returns the port's state before the payout and after it.</summary>
    private static (Dgroup Port, int[] Loot) Battle(CombatHitsHarness h, Dgroup d, (int Winner, short Loser)[] hits, string label, bool compare = true)
    {
        var m = h.P.Machine;
        m.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(h.P.Dgroup, 0), d.Bytes.AsSpan(0, 0x10000).ToArray());
        void Same(string what)
        {
            if (!compare) return;
            var original = h.P.DataSegment();
            int k = original.AsSpan(0, L.Size).CommonPrefixLength(d.Bytes.AsSpan(0, L.Size));
            Assert.True(k == L.Size, $"{label}, {what}: DS:{k:X4} original {original[Math.Min(k, L.Size - 1)]:X2}, port {d.Bytes[Math.Min(k, L.Size - 1)]:X2}");
        }
        foreach (var (winner, loser) in hits)
        {
            h.P.WriteByte(L.ActivePlayer, (byte)winner);
            h.P.Call(0x0EDE, 0x141A, (ushort)loser);
            d.Set(L.ActivePlayer, (sbyte)winner);
            CombatHits.Loot(d, loser, []);
            Same($"{winner} hits {loser}");
        }
        int[] loot = [.. Enumerable.Range(0, 4).Select(d.RobotLoot)];
        for (int p = 0; p < 4; p++)
        {
            h.P.WriteByte(L.ActivePlayer, (byte)p);
            h.P.Call(0x0EDE, 0x1C2D);
            d.Set(L.ActivePlayer, (sbyte)p);
            Traders.Core.Robots.Combat.Battle.Payout(d);
            Same($"payout {p}");
        }
        return (d, loot);
    }

    /// <summary>
    /// Amounts around the limits of 16 bits, up to 500 million and debts: every state equal, the cash conserved. The share of the
    /// amounts below is the smallest (4 %) and the largest (20 %).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:141A
    // [DIFFERENTIAL] 0EDE:1C2D
    [GameDataTheory]
    [InlineData(0)]
    [InlineData(99)]
    public void Winner_gets_exactly_what_the_losers_paid(byte part)
    {
        var hits = new List<(ushort, ushort)>();
        int most = 0;
        foreach (int cash in new[] { 0, 500, 32_767, 32_768, 65_535, 65_536, 163_840, 819_200, 5 * M, 100 * M, 107_374_183, 500 * M, -1, -70_000 })
            foreach (int own in new[] { 0, 32_767, -5_000, 100 * M })
            {
                var h = new CombatHitsHarness(p => p.CorrectMoney(x => hits.Add(x))); // each case a battle of its own: no loot left over
                var d = Arrange(h, [own, cash, cash, cash], part);
                long before = Sum(d);
                var (after, loot) = Battle(h, d, [(0, 1), (0, 2), (2, 3), (0, 1), (1, 0), (0, 3)], $"cash {cash}, own {own}");
                Assert.Equal(before, Sum(after));
                if (cash >= 0 && own >= 0) Assert.All(loot, x => Assert.True(x >= 0, $"cash {cash}: loot {x}"));
                most = Math.Max(most, loot.Max());
            }
        output.WriteLine($"most loot {most}, corrections {string.Join(", ", hits.Distinct())}");
        Assert.Contains(((ushort)0x0EDE, (ushort)0x1CA5), hits);
        if (part == 99) Assert.Contains(((ushort)0x0EDE, (ushort)0x160B), hits); // 20 % of more than 107 million
    }

    /// <summary>Loot of exactly 32,767, 32,768, 65,535 and 65,536: paid in full. The unchanged original pays the last three as −32,768, −1 and 0.</summary>
    // [DIFFERENTIAL] 0EDE:1C2D
    [GameDataTheory]
    [InlineData(32_767, 32_767)]
    [InlineData(32_768, -32_768)]
    [InlineData(65_535, -1)]
    [InlineData(65_536, 0)]
    public void Loot_at_the_limits_of_16_bits_is_paid_in_full(int loot, int original)
    {
        // 4 % of 25 times the loot
        var unchanged = new CombatHitsHarness();
        Battle(unchanged, Arrange(unchanged, [1000, 25 * loot, 0, 0], 0), [(0, 1)], $"loot {loot}", compare: false);
        Assert.Equal(1000 + original, (int)unchanged.P.ReadDword(L.Cash));

        var h = new CombatHitsHarness(p => p.CorrectMoney());
        var (d, collected) = Battle(h, Arrange(h, [1000, 25 * loot, 0, 0], 0), [(0, 1)], $"loot {loot}");
        Assert.Equal(loot, collected[0]);
        Assert.Equal(1000 + loot, d.S32(L.Cash));
        Assert.Equal(24 * loot, d.S32(L.Cash + 4));
    }

    /// <summary>
    /// The amount beside the data segment: its low word is DS:4BDA, and a data segment filled from outside is believed. That the
    /// start of a battle clears it for every robot (new, loaded and second game: each comes to a battle only through it) is checked
    /// by <see cref="BattleDifferentialTests.Start_clears_the_loot_of_an_earlier_battle_in_full"/>.
    /// </summary>
    [Fact]
    public void Wide_loot_never_outlives_its_word()
    {
        var d = new Dgroup();
        d.SetRobotLoot(2, 70_000);
        Assert.Equal(70_000 - 65_536, d.S16(L.Robot4BDA + 4));
        Assert.Equal([0, 0, 70_000, 0], Enumerable.Range(0, 4).Select(d.RobotLoot));
        d.Bytes.AsSpan(L.Robot4BDA, 8).Clear(); // as the program start copies the image of T.EXE over the data segment
        Assert.Equal(0, d.RobotLoot(2));
        d.Set(L.Robot4BDA, (short)-5);
        Assert.Equal(-5, d.RobotLoot(0));
        d.SetRobotLoot(1, 65_536); // low word 0, like a fresh image
        d.SetRobotLoot(1, 0);
        Assert.Equal(0, d.RobotLoot(1));
        d.SetRobotLoot(-1, 100_000); // stray player number: the word alone, as in the original
        Assert.Equal(100_000 - 65_536, d.U16(L.Robot4BDA - 2));
    }
}
