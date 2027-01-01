using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Ending;
using Traders.Core.Phases;
using Traders.Core.Purchase;
using Traders.Core.Robots.Purchase;
using Traders.Core.Rules;
using Traders.Core.State;
using Traders.Core.Trade;
using Traders.Core.Week;
using Traders.RefEmu;
using Traders.RefEmu.Cpu;
using Traders.Tests.Timing;
using Traders.Tests.Trade;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Rules;

/// <summary>
/// Negative cash and wealth in every rule of a week that computes with them (#537 part 2, docs/analyse/negative-geldbetraege.md):
/// on states of real trades (weeks 0–3) the cash runs over the negative range – every amount around the known zero divisors,
/// −1, small, large and extreme ones. Where the unchanged original returns, the port's data segment (and result) is
/// the original's byte for byte. Where it cuts or misreads an amount (#541), the port equals the original with the correction
/// (<see cref="CorrectedOriginal.CorrectMoney"/>). Where the original ends in the divide error, the port goes on with a defined result and equals the
/// original with that result put in (<see cref="CorrectedOriginal.CorrectZeroDivisors"/>). Expected values come only from the original.
/// </summary>
public class NegativeMoneyDifferentialTests(ITestOutputHelper output)
{
    /// <summary>A routine without output calls: its port on the data segment, the result in AL if it has one.</summary>
    internal sealed record Routine(string Name, ushort Segment, ushort Offset, Func<Dgroup, byte?> Port, Action<Dgroup, LogicCost>? Cost = null);

    private static Func<Dgroup, byte?> Of(Action<Dgroup> port) => d =>
    {
        port(d);
        return null;
    };

    private static Func<Dgroup, byte?> Of(Func<Dgroup, bool> port) => d => port(d) ? (byte)1 : (byte)0;

    private static void GemPrices(Dgroup d)
    {
        var random = new OriginalRandom(new RecordedClock([]), d.U32(L.RandomSeed));
        GemPrice.Apply(d, random);
        d.Set(L.RandomSeed, random.Seed);
    }

    internal static readonly Dictionary<string, Routine> Routines = new Routine[]
    {
        new("weekly prices", 0x1777, 0x02DC, Of(WeeklyPrices.Apply)),
        new("minimum ware prices", 0x0B9F, 0x06A0, Of(WarePrices.RaiseToMinimum), (d, c) => c.Charge(WarePrices.RaiseToMinimumCost(d))),
        new("trade budgets", 0x141D, 0x0008, Of(d => TradeAi.Budgets(d)), (d, c) => TradeAi.Budgets(d, c)),
        new("bid plan", 0x141D, 0x0464, Of(d => TradeAi.PlanBids(d)), (d, c) => TradeAi.PlanBids(d, c)),
        new("trade step", 0x0B9F, 0x0321, Of(d => TradeRules.Step(d)), (d, c) => TradeRules.Step(d, c)),
        new("ranking", 0x0825, 0x06CB, Of(Ranking.Apply), Ranking.Apply),
        new("wealth history", 0x0825, 0x07C4, Of(WealthHistoryRecord.Apply), WealthHistoryRecord.Apply),
        new("report scale", 0x0825, 0x02D7, Of(Report.Scale), (d, c) => c.Charge(ReportCost.Scale(d))),
        new("gem price", 0x08CF, 0x11D7, Of(GemPrices)),
        new("oil wish", 0x08CF, 0x05F1, Of(d => PurchaseRules.ComputerWantsOil(d)), (d, c) => PurchaseRules.ComputerWantsOil(d, c)),
        new("rocket wish", 0x08CF, 0x0AF0, Of(d => PurchaseRules.ComputerWantsRocket(d)), (d, c) => PurchaseRules.ComputerWantsRocket(d, c)),
        new("lotto wish", 0x08CF, 0x0DEF, Of(d => PurchaseRules.CanPlayLotto(d)), (d, c) => PurchaseRules.CanPlayLotto(d, c)),
        new("robot budget", 0x1C68, 0x01A8, Of(RobotPurchaseRules.Setup)),
    }.ToDictionary(r => r.Name);

    public static TheoryData<string> Names => new(Routines.Keys);

    /// <summary>Corrections of #541 that took effect in the last run of <see cref="Corrected"/>.</summary>
    private static readonly List<(ushort Segment, ushort Offset)> Hits = [];

    private static readonly Lazy<RulesHarness> Unchanged = new(() => new RulesHarness());
    private static readonly Lazy<RulesHarness> Corrected = new(() => new RulesHarness(p => p.CorrectZeroDivisors().CorrectMoney(h => Hits.Add(h))));

    private static readonly object Lock = new();

    /// <summary>
    /// The amounts: every one from −130 to 20, around the zero divisors of the budget (−2532 … −2450), the minimum prices
    /// (−7457 … −7400) and the report's scale (wealth −239 … −120), the same zero divisors after a 16-bit wrap (about −3.8 and
    /// −5.4 million), a grid to −200 000 and extreme values.
    /// </summary>
    internal static IEnumerable<int> Amounts()
    {
        for (int v = -130; v <= 20; v++) yield return v;
        for (int v = -260; v < -130; v += 3) yield return v;
        for (int v = -2560; v <= -2420; v++) yield return v;
        for (int v = -7490; v <= -7370; v++) yield return v;
        for (int v = -200_000; v < 0; v += 397) yield return v;
        for (int v = -3_808_560; v <= -3_808_400; v += 7) yield return v;
        for (int v = -5_442_040; v <= -5_441_840; v += 9) yield return v;
        foreach (int v in new[] { -32_767, -32_768, -32_769, -65_535, -65_536, -65_537, -1_000_000, -2_000_000_000, int.MinValue + 1, int.MinValue }) yield return v;
    }

    /// <summary>The cash of the four players for amount <paramref name="v"/>: all, one of them, or a mix of signs.</summary>
    private static int[] Cash(int v, int pattern, int i) => pattern switch
    {
        0 => [v, v, v, v],
        1 => [.. Enumerable.Range(0, 4).Select(p => p == i % 4 ? v : 400 + 350 * p)],
        _ => [v, unchecked(v / 2 - 3), 25_000, unchecked(v * 3)],
    };

    private static Dgroup Input(int v, int pattern, int i)
    {
        var states = TradeRealGameDifferentialTests.Entries;
        var d = new Dgroup((byte[])states[i % states.Count].Clone());
        var cash = Cash(v, pattern, i);
        for (int p = 0; p < 4; p++)
        {
            d.Set(L.Cash + 4 * p, cash[p]);
            // routines that read a stored result of the money: wealth and trade budget of the same amount
            d.Set(L.CurrentWealth + 4 * p, cash[p]);
            d.Set(TradeAiLayout.Budget + 4 * p, cash[p] / 40);
            d.Set(TradeAiLayout.WareBudget + 16 * p + 4 * (i % 4), cash[p]);
            if (i % 2 == 0) d.Set(PurchaseLayout.RocketShortfall + 2 * p, (short)20); // or the rocket wish ends before its compare
            d.Set(L.Oil + 2 * p, (short)(i % 41));
            if (i % 3 == 0) d.Set(TradeLayout.Role + p, p == 1 ? TradeLayout.Seller : TradeLayout.Buyer);
            if (i % 3 == 0) d.Set(TradeLayout.Position + 2 * p, (short)(i % 60 - 3));
        }
        d.Set(L.BaseUnit, unchecked((int)(cash.Sum(x => (long)x) / 160)));
        d.Set(L.ShopOil, (short)(i % 7 - 2));
        d.Set(L.OilConsumption, (byte)(i & 1));
        d.Set(L.GemTrading, (byte)(i >> 1 & 1));
        d.Set(L.ActivePlayer, (sbyte)(i % 4));
        d.Set(L.LoopWare, (short)(i % 4));
        d.Set(L.Week, (short)(i % 45));
        d.Set(L.FieldTotal, (sbyte)(i % 48)); // fields without owner: divisor of the shop's oil stock
        return d;
    }

    /// <summary>
    /// Every routine on every amount in three patterns: the original's result where it has one, else a defined one. The routines
    /// that can fault are exactly the three with a divisor made of the cash; the report's scale stores 0 and faults only in the drawing.
    /// </summary>
    // [DIFFERENTIAL] 1777:02DC, 0B9F:06A0, 141D:0008, 141D:0029, 141D:0464, 0B9F:0321, 0825:06CB, 0825:07C4, 0825:02D7, 08CF:11D7
    // [DIFFERENTIAL] 08CF:05F1, 08CF:0AF0, 08CF:0DEF, 1C68:01A8 – over the negative range of the cash
    [GameDataTheory]
    [MemberData(nameof(Names))]
    public void Rule_equals_the_original_over_the_negative_range(string name)
    {
        var r = Routines[name];
        var faulted = new List<int>();
        int zeroScales = 0, runs = 0;
        var corrections = new Dictionary<(ushort Segment, ushort Offset), int>();
        var wrong = new List<string>();
        lock (Lock)
            for (int pattern = 0; pattern < 3; pattern++)
            {
                int i = 0;
                foreach (int v in Amounts())
                {
                    var input = Input(v, pattern, i++);
                    string label = $"{name}, amount {v}, pattern {pattern}, state {i}";
                    var original = Unchanged.Value.RunOriginal(input, r.Segment, r.Offset);
                    bool zeroScale = name == "report scale" && RulesHarness.Word(original.DataSegment, ReportLayout.GraphScale) == 0;
                    if (original.Fault is not null)
                    {
                        Assert.Contains("Divide error", original.Fault.Message);
                        faulted.Add(v);
                    }
                    if (zeroScale) zeroScales++;
                    Hits.Clear();
                    var corrected = Corrected.Value.RunOriginal(input, r.Segment, r.Offset);
                    foreach (var h in Hits) corrections[h] = corrections.GetValueOrDefault(h) + 1;
                    if (original.Fault is not null || zeroScale || Hits.Count > 0) original = corrected;
                    Assert.True(original.Fault is null, $"{label}: corrected original faulted: {original.Fault?.Message}");
                    runs++;
                    byte? result;
                    try
                    {
                        result = r.Port(input);
                    }
                    catch (Exception e)
                    {
                        wrong.Add($"{label}: port threw {e.GetType().Name}");
                        continue;
                    }
                    int k = original.DataSegment.AsSpan(0, L.Size).CommonPrefixLength(input.Bytes.AsSpan(0, L.Size));
                    if (k < L.Size) wrong.Add($"{label}: DS:{k:X4} original {original.DataSegment[k]:X2} port {input.Bytes[k]:X2}");
                    else if (result is { } al && al != (byte)original.Result) wrong.Add($"{label}: AL original {(byte)original.Result:X2} port {al:X2}");
                }
            }
        output.WriteLine($"{name}: {runs} runs, original faulted {faulted.Count} times ({(faulted.Count > 0 ? $"{faulted.Min()} … {faulted.Max()}" : "–")}), scale 0 {zeroScales} times, corrections {string.Join(", ", corrections.Select(h => $"{h.Key.Segment:X4}:{h.Key.Offset:X4} {h.Value}"))}");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {runs}: {string.Join("; ", wrong.Take(8))}");
        Assert.Equal(name is "weekly prices" or "minimum ware prices" or "trade budgets", faulted.Count > 0);
        Assert.Equal(name == "report scale", zeroScales > 0);
    }

    /// <summary>
    /// The computing time of the same rules over the negative range: the original's instruction count where it returns; where it
    /// faults the port's count does not throw.
    /// </summary>
    // [DIFFERENTIAL] 0B9F:06A0, 141D:0008, 141D:0464, 0B9F:0321, 0825:06CB, 0825:07C4, 0825:02D7, 08CF:05F1, 08CF:0AF0, 08CF:0DEF – instruction count
    [GameDataTheory]
    [MemberData(nameof(Counted))]
    public void Computing_time_equals_the_original_over_the_negative_range(string name)
    {
        var r = Routines[name];
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var full = p.DataSegment();
        var wrong = new List<string>();
        int compared = 0, defined = 0;
        for (int pattern = 0; pattern < 3; pattern++)
        {
            int i = 0;
            foreach (int v in Amounts())
            {
                var input = Input(v, pattern, i++);
                input.Bytes.AsSpan(0, L.Size).CopyTo(full);
                p.Machine.Mem.WriteBlock(Memory.Linear(p.Dgroup, 0), full);
                p.Machine.Cpu.Ss = 0x9000;
                p.Machine.Cpu.Sp = 0xFFF0;
                long? original = null;
                try
                {
                    original = LogicCostTests.Count(p, r.Segment, r.Offset, []);
                }
                catch (EmulationException e) when (e.Message.Contains("Divide error", StringComparison.Ordinal))
                {
                    defined++;
                }
                string label = $"{name}, amount {v}, pattern {pattern}";
                var before = (byte[])input.Bytes.Clone();
                var cost = new LogicCost();
                try
                {
                    r.Cost!(input, cost);
                }
                catch (Exception e)
                {
                    wrong.Add($"{label}: port threw {e.GetType().Name}");
                    continue;
                }
                if (original is null || Corrects(r, before)) continue;
                compared++;
                if (original != cost.Instructions) wrong.Add($"{label}: original {original}, port {cost.Instructions}");
            }
        }
        output.WriteLine($"{name}: {compared} counts compared, {defined} where the original faults");
        Assert.True(wrong.Count == 0, $"{wrong.Count} counts: {string.Join("; ", wrong.Take(8))}");
    }

    /// <summary>True if a correction of #541 takes effect on this input: the count of the unchanged original is of another path then.</summary>
    private static bool Corrects(Routine r, byte[] input)
    {
        lock (Lock)
        {
            Hits.Clear();
            Corrected.Value.RunOriginal(new Dgroup(input), r.Segment, r.Offset);
            return Hits.Count > 0;
        }
    }

    public static TheoryData<string> Counted => new(Routines.Values.Where(r => r.Cost is not null).Select(r => r.Name));

    /// <summary>The defined results, where the original has none: what they mean in the game.</summary>
    [GameDataFact]
    public void Defined_results_are_sensible_in_the_game()
    {
        // 0B9F:06A0: lowest cash −7400 … −7457: no price is raised, none falls
        foreach (int v in new[] { -7457, -7430, -7400 })
        {
            var d = Input(v, 0, 1);
            var before = Enumerable.Range(0, 3).Select(w => d.S16(L.WarePrice + 2 * w)).ToArray();
            WarePrices.RaiseToMinimum(d);
            Assert.Equal(before, Enumerable.Range(0, 3).Select(w => d.S16(L.WarePrice + 2 * w)));
        }
        // 141D:0029: cash −2450 … −2532: a budget of 0, no ware budget to buy with
        foreach (int v in new[] { -2532, -2500, -2450 })
        {
            var d = Input(v, 0, 1);
            TradeAi.Budgets(d);
            for (int p = 0; p < 4; p++)
            {
                Assert.Equal(0, d.S32(TradeAiLayout.Budget + 4 * p));
                for (int w = 0; w < 4; w++) Assert.True(d.S32(TradeAiLayout.WareBudget + 16 * p + 4 * w) <= 0);
            }
        }
        // 1777:02DC: shop oil −80 … −83: the lowest oil price
        for (int stock = -83; stock <= -80; stock++)
        {
            var d = Input(-1, 0, 1);
            d.Set(L.FieldTotal, (sbyte)(d.S16(L.FieldColumns) * d.S16(L.FieldRows) - 42)); // 42 owned: divisor 85
            d.Set(L.Week, (short)1);
            for (int p = 0; p < 4; p++) d.Set(L.Cash + 4 * p, p == 0 ? stock : 0);
            WeeklyPrices.Apply(d);
            Assert.Equal((short)stock, d.S16(L.ShopOil));
            Assert.Equal(1, d.S16(L.OilPrice));
        }
        // 0825:02D7: richest wealth −120 … −239: the smallest scale, as for 0 … 119
        foreach (int v in new[] { -239, -120 })
        {
            var d = Input(v, 0, 1);
            Report.Scale(d);
            Assert.Equal(1, d.S16(ReportLayout.GraphScale));
        }
    }
}
