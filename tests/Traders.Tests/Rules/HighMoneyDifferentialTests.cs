using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Ai.Combat;
using Traders.Core.Ending;
using Traders.Core.Rules;
using Traders.Core.State;
using Traders.Core.Trade;
using Traders.Core.Week;
using Traders.Tests.Ai;
using Traders.Tests.Trade;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Rules;

/// <summary>
/// Very high cash in every rule of a week that computes with it (#541, docs/analyse/geldbetraege-32-bit.md): the routines of
/// <see cref="NegativeMoneyDifferentialTests"/> on states of real trades with amounts around the limits of 16 bits and around the
/// amounts at which a word of the original wrapped, up to 500 million per player. The port's data segment and result equal the
/// unchanged original's wherever no correction takes effect, else those of the original with the named correction
/// (<see cref="CorrectedOriginal.CorrectMoney"/>; offset 0 in the output: a divisor 0 of #537, from the debts in the mix).
/// </summary>
public class HighMoneyDifferentialTests(ITestOutputHelper output)
{
    private const int M = 1_000_000;

    private static readonly List<(ushort Segment, ushort Offset)> Hits = [];
    private static readonly Lazy<RulesHarness> Unchanged = new(() => new RulesHarness());
    private static readonly Lazy<RulesHarness> Corrected = new(() => new RulesHarness(p => p.CorrectZeroDivisors(h => Hits.Add((h, 0))).CorrectMoney(h => Hits.Add(h))));
    private static readonly object Lock = new();

    /// <summary>The corrections each routine must meet in this range (image address); the others compute without a wrap.</summary>
    private static readonly Dictionary<string, (ushort, ushort)[]> Expected = new()
    {
        ["weekly prices"] = [(0x1777, 0x039F), (0x1777, 0x03FA), (0x1777, 0x041D), (0x1777, 0x043B), (0x1777, 0x0464), (0x1777, 0x047B), (0x1777, 0x0492), (0x1777, 0x04C2)],
        ["trade budgets"] = [(0x141D, 0x0075), (0x141D, 0x0109), (0x141D, 0x01EA), (0x141D, 0x0338)],
        ["bid plan"] = [(0x141D, 0x0338), (0x141D, 0x06F3)],
        ["ranking"] = [(0x0825, 0x0999), (0x0825, 0x09B7), (0x0825, 0x095F)],
        ["wealth history"] = [(0x0825, 0x0999), (0x0825, 0x09B7), (0x0825, 0x095F)],
        ["report scale"] = [(0x0825, 0x0360)],
        ["robot budget"] = [(0x0825, 0x0999), (0x0825, 0x09B7), (0x0825, 0x095F)],
    };

    internal static IEnumerable<int> Amounts()
    {
        foreach (int at in new[] { 0, 1000, 32_768, 65_536, 131_072, 163_840, 327_680, 458_000, 655_360, M, 1_146_845, 1_900_000, 2_293_690, 2_729_000, 3_920_000,
                     3_932_160, 21_474_836, 100 * M, 107_374_182, 214_748_364, 500 * M })
            for (int v = Math.Max(0, at - 3); v <= at + 3; v++) yield return v;
        for (double v = 40; v < 500 * M; v *= 1.013) yield return (int)v;
    }

    internal static Dgroup Input(int v, int pattern, int i)
    {
        var states = TradeRealGameDifferentialTests.Entries;
        var d = new Dgroup((byte[])states[i % states.Count].Clone());
        int[] cash = pattern switch
        {
            0 => [v, v, v, v],
            1 => [.. Enumerable.Range(0, 4).Select(p => p == i % 4 ? v : 400 + 350 * p)],
            _ => [v, v / 3, -v / 5, 70_000],
        };
        for (int p = 0; p < 4; p++)
        {
            d.Set(L.Cash + 4 * p, cash[p]);
            d.Set(L.CurrentWealth + 4 * p, cash[p]);
            d.Set(L.Rank + p, (byte)(p == i % 4 ? 0 : 1));
            d.Set(TradeAiLayout.Budget + 4 * p, Math.Min(83, cash[p] / 40));
            d.Set(TradeAiLayout.WareBudget + 16 * p + 4 * (i % 4), i % 5 == 0 ? 50 : cash[p]);
            d.Set(Traders.Core.Purchase.PurchaseLayout.RocketShortfall + 2 * p, (short)6);
            for (int w = 0; w < 3; w++) d.Set(TradeAiLayout.PriceLimit + 8 * p + 2 * w, (short)Math.Clamp(cash[p] / 100L * 10, 30, 32_760));
            if (i % 2 == 0)
                for (int w = 0; w < 3; w++) d.Set(TradeAiLayout.WareNeed + 8 * p + 2 * w, (short)1100);
            d.Set(L.Oil + 2 * p, (short)(i % 41));
            d.Set(L.Rockets + 2 * p, (short)(i % 11));
            d.Set(L.GemCredit + 2 * p, (short)(i * 37 % 2001));
            d.Set(L.Gems + p, (sbyte)(i % 11));
            if (i % 3 == 0) d.Set(TradeLayout.Role + p, p == 1 ? TradeLayout.Seller : TradeLayout.Buyer);
            if (i % 3 == 0) d.Set(TradeLayout.Position + 2 * p, (short)(i % 60 - 3));
        }
        d.Set(L.GemPriceFactor, 40 + i % 160);
        d.Set(L.BaseUnit, (int)(cash.Sum(x => (long)x) / 160));
        // the prices of such a week, at their highest every other time
        d.Set(L.RocketPrice, (short)(i % 2 == 0 ? 32_767 : Math.Min(32_767, v / 70 + 1)));
        d.Set(L.OilPrice, (short)Math.Clamp(v / 200, 1, 32_767));
        for (int w = 0; w < 3; w++) d.Set(L.WarePrice + 2 * w, (short)(3 + i * 11 % 298));
        d.Set(L.LottoReturns, (sbyte)(i % 3));
        d.Set(L.LandPrice, (short)550);
        d.Set(L.ShopOil, (short)(i % 7));
        d.Set(L.OilConsumption, (byte)(i & 1));
        d.Set(L.GemTrading, (byte)(i >> 1 & 1));
        d.Set(L.ActivePlayer, (sbyte)(i % 4));
        d.Set(L.LoopWare, (short)(i % 4));
        d.Set(L.Week, (short)(i % 45));
        return d;
    }

    // [DIFFERENTIAL] 1777:02DC, 0B9F:06A0, 141D:0008, 141D:0029, 141D:008C, 141D:021A, 141D:0464, 141D:05A3, 0B9F:0321 – high amounts
    // [DIFFERENTIAL] 0825:06CB, 0825:07C4, 0825:0813, 0825:08EB, 0825:096D, 0825:02D7, 08CF:11D7, 08CF:05F1, 08CF:0AF0, 08CF:0DEF, 1C68:01A8 – high amounts
    [GameDataTheory]
    [MemberData(nameof(NegativeMoneyDifferentialTests.Names), MemberType = typeof(NegativeMoneyDifferentialTests))]
    public void Rule_equals_the_original_with_very_high_cash(string name)
    {
        var r = NegativeMoneyDifferentialTests.Routines[name];
        var places = new SortedDictionary<(ushort Segment, ushort Offset), (int Count, int Least)>();
        var wrong = new List<string>();
        int runs = 0, corrected = 0;
        lock (Lock)
            for (int pattern = 0; pattern < 3; pattern++)
            {
                int i = 0;
                foreach (int v in Amounts())
                {
                    var input = Input(v, pattern, i++);
                    string label = $"{name}, amount {v}, pattern {pattern}, state {i}";
                    Hits.Clear();
                    var expected = Corrected.Value.RunOriginal(input, r.Segment, r.Offset);
                    if (Hits.Count == 0) expected = Unchanged.Value.RunOriginal(input, r.Segment, r.Offset);
                    else corrected++;
                    foreach (var h in Hits.Distinct())
                        places[h] = places.TryGetValue(h, out var o) ? (o.Count + 1, Math.Min(o.Least, v)) : (1, v);
                    Assert.True(expected.Fault is null, $"{label}: {expected.Fault?.Message}");
                    runs++;
                    byte? result = r.Port(input);
                    int k = expected.DataSegment.AsSpan(0, L.Size).CommonPrefixLength(input.Bytes.AsSpan(0, L.Size));
                    if (k < L.Size) wrong.Add($"{label}: DS:{k:X4} original {expected.DataSegment[k]:X2} port {input.Bytes[k]:X2}");
                    else if (result is { } al && al != (byte)expected.Result) wrong.Add($"{label}: AL original {(byte)expected.Result:X2} port {al:X2}");
                }
            }
        output.WriteLine($"{name}: {runs} runs, {corrected} with a correction: {string.Join(", ", places.Select(h => $"{h.Key.Segment:X4}:{h.Key.Offset:X4} {h.Value.Count}x from {h.Value.Least}"))}");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {runs}: {string.Join("; ", wrong.Take(8))}");
        foreach (var place in Expected.GetValueOrDefault(name, [])) Assert.Contains(place, places.Keys);
        Assert.True(corrected < runs, "no run of the unchanged original left");
    }

    /// <summary>The week planning on states of real trades: price limits of very rich computers (11A3:104B).</summary>
    // [DIFFERENTIAL] 11A3:0000, 11A3:104B – high amounts
    [GameDataFact]
    public void Week_planning_equals_the_original_with_very_high_cash()
    {
        var hits = new List<(ushort, ushort)>();
        var h = new WeekPlanningHarness(p => p.CorrectMoney(x => hits.Add(x)));
        int i = 0;
        foreach (int v in Amounts().Where((_, n) => n % 3 == 0))
        {
            var d = Input(v, i % 3, i);
            for (int p = 0; p < 4; p++) d.Set(L.IsComputer + p, (byte)1);
            h.AssertSame(d, (byte)(i % 2), $"amount {v}, state {i++}");
        }
        Assert.Contains(((ushort)0x11A3, (ushort)0x1205), hits);
    }

    /// <summary>The battle's common target: nine tenths of the target against the leader's wealth, with sign (150F:004C).</summary>
    // [DIFFERENTIAL] 150F:004C – high amounts and debts
    [GameDataFact]
    public void Common_target_of_the_battle_compares_the_wealth_with_sign()
    {
        lock (Lock)
        {
            Hits.Clear();
            int i = 0;
            foreach (int v in Amounts().Concat(NegativeMoneyDifferentialTests.Amounts()).Where((_, n) => n % 5 == 0))
            {
                var d = Input(v, v < 0 ? 0 : i % 3, i++);
                d.Set(L.ComputerIq, (short)3);
                d.Set(L.Target, 10_000u * (uint)(1 + i % 5));
                if (v < 0)
                    for (int p = 0; p < 4; p++) d.Set(L.Stock + 8 * p, (short)0);
                Corrected.Value.AssertSameWithRandom(d, 0x150F, 0x004C, (x, random) => CombatAi.StartBattle(x, random), $"amount {v}");
            }
            Assert.Contains(((ushort)0x150F, (ushort)0x00BE), Hits);
        }
    }

    /// <summary>
    /// What the corrected rules give, worked out by hand: cash of 100 million each, week 10, no oil consumption or gems.
    /// </summary>
    [GameDataFact]
    public void Prices_and_wealth_of_very_rich_players_are_worked_out_by_hand()
    {
        var d = Input(100 * M, 0, 0);
        d.Set(L.Week, (short)10);
        d.Set(L.LottoReturns, (sbyte)2);
        d.Set(L.OilConsumption, (byte)1);
        WeeklyPrices.Apply(d);
        Assert.Equal(32_767, d.S16(L.OilPrice));    // 100 million / 1000 = 100,000
        Assert.Equal(32_767, d.S16(L.RocketPrice)); // 100 million / 70, doubled
        Assert.Equal(32_767, d.S16(L.LottoPrize));  // 20 million
        Assert.Equal(1_023, d.S16(L.LottoPrice));
        Assert.Equal(550, d.S16(L.LandPrice));
        int unused = d.S16(L.FieldColumns) * d.S16(L.FieldRows) - d.S8(L.FieldTotal);
        Assert.Equal((int)(4_000_000_000L % (2 * unused + 1)), d.S16(L.ShopOil));
        d.Set(L.ActivePlayer, (sbyte)0);
        d.Set(L.Rockets, (short)5);
        d.Set(L.FieldsByKind + 3, (sbyte)1);
        d.Set(L.Oil, (short)40);
        Assert.Equal(6 * 32_767 + 40 * 32_767, Wealth.Other(d));
        d.Set(L.GemTrading, (byte)1);
        d.Set(L.BaseUnit, 2_500_000);
        d.Set(L.GemPriceFactor, 100);
        d.Set(L.Gems, (sbyte)2);
        d.Set(L.GemCredit, (short)2000);
        Assert.Equal(2 * 2_500_000 + 50_000_000, Wealth.Gems(d));
    }

    /// <summary>A negative wealth never ends the game, a wealth of 2^31 − 1 does; the word of the scale and the wide scale.</summary>
    [Fact]
    public void End_check_and_scale_with_extreme_wealth()
    {
        var d = new Dgroup();
        d.Set(L.Target, 10_000u);
        foreach (int cash in new[] { -1, -32_768, -65_536, int.MinValue })
        {
            for (int p = 0; p < 4; p++) d.Set(L.Cash + 4 * p, cash);
            Assert.False(EndCheck.Ends(d));
        }
        d.Set(L.Cash + 8, 10_000);
        Assert.True(EndCheck.Ends(d));
        foreach (var (wealth, word, wide) in new[] { (3_900_000, 32_600, 32_600), (3_924_000, 32_767, 32_800), (100 * M, 32_767, 833_400), (-5_000_000, 1, 1) })
        {
            for (int p = 0; p < 4; p++) d.Set(L.CurrentWealth + 4 * p, wealth);
            Report.Scale(d);
            Assert.Equal(word, d.S16(ReportLayout.GraphScale));
            Assert.Equal(wide, Report.GraphScale(d));
            Assert.InRange(Report.GraphHeight(wealth, Report.GraphScale(d)), 0, 120);
        }
    }
}
