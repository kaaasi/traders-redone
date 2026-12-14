using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Phases;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;
using T = Traders.Core.Ai.TradeAiLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the trading computer's per-frame entries (#429 A063, rechenzeit-folge part 5; finding
/// docs/routines/141D_0008_handelski.md): for random data segments the instructions of 141D:0397 (role choice) and 141D:09F3
/// (bidding, with 0A1D, 0BFD, 0ED7 and random 21FD:01BA) in the RefEmu from entry to return (interrupts masked, the test's call
/// subtracted as in <see cref="LogicCostTests.Count"/>) equal what <see cref="TradeAi.ChooseSide"/> and <see cref="TradeAi.Act"/>
/// charge; the action written and the random state agree as well.
/// </summary>
public class TradeAiCostTests(ITestOutputHelper output)
{
    private static void Arrange(OriginalProgram p, Random r)
    {
        void B(int o, int v) => p.WriteByte((ushort)o, unchecked((byte)v));
        void W(int o, int v) => p.WriteWord((ushort)o, unchecked((ushort)v));
        void D(int o, int v) => p.WriteDword((ushort)o, unchecked((uint)v));
        int Big() => r.Next(4) switch { 0 => r.Next(int.MinValue, int.MaxValue), 1 => r.Next(-70_000, 70_000), _ => r.Next(-5, 400) };
        B(L.ActivePlayer, r.Next(4));
        W(L.LoopWare, r.Next(4));
        W(T.MarketPrice, r.Next(1, 300));
        W(T.Spread, r.Next(-3, 0x68));
        B(T.Sellers, r.Next(1, 5));
        W(T.SellerSurplus, r.Next(-50, 3000));
        B(T.BuyerFlag, r.Next(3));
        D(T.HighestBid, Big());
        W(T.LastSale, r.Next(0, 130));
        W(T.Countdown, r.Next(0, 130));
        D(T.AskFloor, Big());
        W(T.SortedIndex, r.Next(0, 18));
        W(T.CountdownA, r.Next(1, 4));
        W(T.CountdownB, r.Next(1, 4));
        B(L.FieldTotal, r.Next(0, 12));
        B(T.TargetPlayer, r.Next(5));
        D(L.RandomSeed, r.Next(int.MinValue, int.MaxValue));
        for (int i = 0; i < 4; i++)
        {
            B(T.Side + i, r.Next(5) switch { 0 => 6, 1 or 2 => 0, _ => 1 });
            W(T.Position + 2 * i, r.Next(-3, 0x68));
            D(T.CurrentBid + 4 * i, Big());
            W(T.Need + 2 * i, r.Next(-20, 400));
            W(T.Surplus + 2 * i, r.Next(3) == 0 ? r.Next(590, 610) : r.Next(-20, 40));
            W(T.CurrentLevel + 2 * i, r.Next(5));
            B(T.NoFieldFound + i, r.Next(3));
            B(L.Rank + i, r.Next(4));
            W(T.Ware3Rank + 2 * i, r.Next(3));
            for (int w = 0; w < 4; w++) D(T.WareBudget + 16 * i + 4 * w, Big());
        }
        for (int k = 0; k < 16; k++)
        {
            D(T.SortedBid + 4 * k, Big());
            W(T.SortedUnits + 2 * k, r.Next(-20, 30));
            W(T.BidUnits + 2 * k, r.Next(-20, 40));
            D(T.BidLevel + 4 * k, Big());
        }
        W(T.Buyer, r.Next(4));
        W(T.Seller, r.Next(4));
        for (int i = 0; i < 4; i++) B(L.IsComputer + i, r.Next(2));
    }

    /// <summary>The planning data of 11A3:104B and the stock for the opening entries (after <see cref="Arrange"/>).</summary>
    private static void ArrangePlan(OriginalProgram p, Random r)
    {
        void B(int o, int v) => p.WriteByte((ushort)o, unchecked((byte)v));
        void W(int o, int v) => p.WriteWord((ushort)o, unchecked((ushort)v));
        for (int k = 0; k < 16; k++)
        {
            W(T.WareNeed + 2 * k, r.Next(-50, 400));
            W(T.PriceLimit + 2 * k, r.Next(-50, 200));
            W(L.Stock + 2 * k, r.Next(0, 400));
            B(L.FieldsByKind + k, r.Next(0, 12));
        }
        B(L.LimitLow, r.Next(3, 31));
    }

    /// <summary>
    /// The opening entry 141D:021A (need, reserve and surplus of player DS:37AA, #429 A087): for random data segments (computers
    /// and humans, every ware, needs and surpluses of both signs) the instructions in the RefEmu from entry to return equal what
    /// <see cref="TradeAi.Demand"/> charges, and the data segment agrees.
    /// </summary>
    // [DIFFERENTIAL] 141D:021A – instruction count
    [GameDataFact]
    public void Demand_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var initial = p.DataSegment();
        var r = new Random(0x021A);
        var wrong = new List<string>();
        var counts = new HashSet<long>();
        for (int n = 0; n < 2000; n++)
        {
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
            Arrange(p, r);
            ArrangePlan(p, r);
            var d = new Dgroup(p.DataSegment());
            var cost = new LogicCost();
            TradeAi.Demand(d, cost);
            long original = LogicCostTests.Count(p, 0x141D, 0x021A, []);
            counts.Add(original);
            var after = p.DataSegment();
            for (int i = 0; i < L.Size; i++)
                if (after[i] != d.Bytes[i])
                {
                    wrong.Add($"case {n}: DS:{i:X4} differs");
                    break;
                }
            if (original != cost.Instructions) wrong.Add($"case {n}: original {original}, port {cost.Instructions}");
        }
        foreach (var w in wrong.Take(30)) output.WriteLine(w);
        output.WriteLine($"instruction counts: {string.Join(" ", counts.Order())}");
        Assert.True(wrong.Count == 0, $"{wrong.Count} cases differ: {string.Join("; ", wrong.Take(10))}");
        Assert.True(counts.Count >= 8, $"only {counts.Count} different paths");
    }

    /// <summary>
    /// The entries before the bidding (#429 A088): 141D:0008 (budgets of all players with 0029 and 008C, LDIV and LXMUL) and
    /// 141D:0464 (bid plan with 021A, 04A5, 05A3, 0E09, the sorting 0806 with 0ED7, and 0F01) for random data segments (cash of
    /// every size, sides, budgets, prices, needs and reserves of both signs): the instructions in the RefEmu from entry to return
    /// equal what <see cref="TradeAi.Budgets(Dgroup, LogicCost?)"/> and <see cref="TradeAi.PlanBids(Dgroup, LogicCost?)"/> charge,
    /// and the data segment agrees. Counter-check (local): 39 → 38 for adding units in 05A3, or 38 → 37 for the first compare of
    /// 0806, turns the test red.
    /// </summary>
    // [DIFFERENTIAL] 141D:0008 – instruction count (with 0029, 008C, 021A, LDIV 0000:4F89 and LXMUL 0000:4F4E)
    // [DIFFERENTIAL] 141D:0464 – instruction count (with 021A, 04A5, 05A3, 0E09, 0806, 0ED7 and 0F01)
    [GameDataFact]
    public void Entries_before_the_bidding_cost_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var initial = p.DataSegment();
        var r = new Random(0x0464);
        var wrong = new List<string>();
        var counts = new HashSet<long>[2] { [], [] };
        for (int n = 0; n < 1600; n++)
        {
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
            Arrange(p, r);
            ArrangePlan(p, r);
            bool plan = n % 2 == 1;
            for (int i = 0; i < 4; i++)
            {
                int cash = r.Next(4) switch { 0 => r.Next(0, 3000), 1 => r.Next(-2000, 0), 2 => r.Next(0, 400_000), _ => r.Next(3000, 60_000) };
                // 141D:0029 divides by 150 − (10000 − cash) / 83: a zero divisor faults in the original (not a case of the game)
                if (150 - (10000L - cash) / 83 == 0) cash += 100;
                p.WriteDword((ushort)(L.Cash + 4 * i), unchecked((uint)cash));
                p.WriteDword((ushort)(T.Budget + 4 * i), unchecked((uint)(r.Next(3) == 0 ? r.Next(-300, 300) : r.Next(0, 3000))));
                p.WriteWord((ushort)(L.WarePrice + 2 * i), (ushort)r.Next(1, 300));
                if (plan && r.Next(2) == 0) p.WriteDword((ushort)(T.WareBudget + 16 * i + 4 * r.Next(4)), (uint)r.Next(0, 40_000));
            }
            var d = new Dgroup(p.DataSegment());
            var cost = new LogicCost();
            if (plan) TradeAi.PlanBids(d, cost);
            else TradeAi.Budgets(d, cost);
            long original = LogicCostTests.Count(p, 0x141D, plan ? (ushort)0x0464 : (ushort)0x0008, []);
            counts[plan ? 1 : 0].Add(original);
            var after = p.DataSegment();
            for (int i = 0; i < L.Size; i++)
                if (after[i] != d.Bytes[i])
                {
                    wrong.Add($"case {n}: DS:{i:X4} differs");
                    break;
                }
            if (original != cost.Instructions) wrong.Add($"{(plan ? "0464" : "0008")} case {n}: original {original}, port {cost.Instructions}");
        }
        foreach (var w in wrong.Take(30)) output.WriteLine(w);
        output.WriteLine($"0008: {counts[0].Count} counts ({counts[0].Min()}–{counts[0].Max()}), 0464: {counts[1].Count} ({counts[1].Min()}–{counts[1].Max()})");
        Assert.True(wrong.Count == 0, $"{wrong.Count} cases differ: {string.Join("; ", wrong.Take(10))}");
        Assert.True(counts[0].Count > 100 && counts[1].Count > 100, "too few different paths");
    }

    // [DIFFERENTIAL] 141D:0397 – instruction count (with random 21FD:01BA)
    // [DIFFERENTIAL] 141D:09F3 – instruction count (with 0A1D, 0BFD, 0ED7 and random 21FD:01BA)
    // [DIFFERENTIAL] 141D:0E67 – instruction count (with 0F01, 0ED7)
    // [DIFFERENTIAL] 141D:0CCA – instruction count (with 0E09)
    [GameDataFact]
    public void Per_frame_entries_cost_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var initial = p.DataSegment();
        var r = new Random(0x141D);
        var wrong = new List<string>();
        int forced = 0, draws = 0;
        for (int n = 0; n < 8000; n++)
        {
            int kind = n % 4;
            bool choose = kind == 0;
            short price = (short)r.Next(1, 400);
            p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(p.Dgroup, 0), initial);
            Arrange(p, r);
            var d = new Dgroup(p.DataSegment());
            var random = new OriginalRandom(new RecordedClock([]), d.U32(L.RandomSeed));
            var cost = new LogicCost();
            switch (kind)
            {
                case 0: TradeAi.ChooseSide(d, random, 0, cost); break;
                case 1: TradeAi.Act(d, random, cost); break;
                case 2: TradeAi.Sold(d, cost); break;
                default: TradeAi.Bought(d, price, cost); break;
            }
            ushort entry = kind switch { 0 => 0x0397, 1 => 0x09F3, 2 => 0x0E67, _ => 0x0CCA };
            long original = LogicCostTests.Count(p, 0x141D, entry, kind == 3 ? [(ushort)price] : []);
            int player = d.S8(L.ActivePlayer);
            string name = $"{entry:X4}";
            if (kind >= 2)
            {
                var after = p.DataSegment();
                for (int i = 0; i < L.Size; i++)
                    if (after[i] != d.Bytes[i])
                    {
                        wrong.Add($"{name} case {n}: DS:{i:X4} differs");
                        break;
                    }
            }
            if (original != cost.Instructions)
                wrong.Add($"{name} case {n}: original {original}, port {cost.Instructions} ");
            if (kind == 1 && p.ReadByte((ushort)(Traders.Core.Input.ControlReader.Action + player)) != d.U8(Traders.Core.Input.ControlReader.Action + player))
                wrong.Add($"{name} case {n}: action differs");
            if (p.RandomState != random.Seed) wrong.Add($"{name} case {n}: random state differs");
            if (random.Seed != d.U32(L.RandomSeed)) draws++;
            if (kind == 1 && d.S16(T.LastSale) == d.S16(T.Countdown)) forced++;
        }
        foreach (var w in wrong.Take(30)) output.WriteLine(w);
        output.WriteLine($"cases with random draws {draws}, forced seller steps {forced}");
        Assert.True(wrong.Count == 0, $"{wrong.Count} cases differ: {string.Join("; ", wrong.Take(10))}");
        Assert.True(draws > 100 && forced > 20, $"draws {draws}, forced {forced}");
    }
}
