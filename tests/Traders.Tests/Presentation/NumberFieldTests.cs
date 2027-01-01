using Traders.Core.Extra;
using Traders.Core.FatMike;
using Traders.Core.Field;
using Traders.Core.Harvest;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.State;
using Traders.Tests.Extra;
using Traders.Tests.FatMike;
using Traders.Tests.Harvest;
using Traders.Tests.Purchase;
using Traders.Tests.Robots.Combat.Hits;
using Traders.Tests.Trade;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Presentation;

/// <summary>
/// Numbers, heaps and dials whose value outgrows the field of the original (#546, docs/analyse/anzeigefelder.md): every frame of
/// the phase equal to the original's with the one correction at that field (<see cref="CorrectedOriginal.CorrectFields"/>), which
/// must take effect, and the numbers asked for literally. With values that fit, the same runs need no correction.
/// </summary>
public sealed class NumberFieldTests
{
    /// <summary>
    /// Every far call stands in the relocation table of T.EXE, so its calls of the five number routines are all there are; a
    /// change here means a place missing in docs/analyse/anzeigefelder.md §1 and §3.
    /// </summary>
    [GameDataFact]
    public void Every_number_output_of_the_original_is_in_the_table()
    {
        byte[] exe = File.ReadAllBytes(TestGameData.Dos("T.EXE"));
        ushort Word(int at) => BitConverter.ToUInt16(exe, at);
        int image = Word(8) * 16, table = Word(24);
        var calls = new Dictionary<(ushort, ushort), int>();
        for (int i = 0; i < Word(6); i++)
        {
            int segment = image + Word(table + 4 * i + 2) * 16 + Word(table + 4 * i);
            if (exe[segment - 3] != 0x9A) continue; // call far offset:segment
            var target = (Word(segment), Word(segment - 2));
            calls[target] = calls.GetValueOrDefault(target) + 1;
        }
        Assert.Equal([8, 23, 16, 6, 4], new (ushort, ushort)[] { (0x2295, 0x0001), (0x0A96, 0x057A), (0x0A96, 0x05FB), (0x0A69, 0x011B), (0x0A69, 0x0164) }
            .Select(t => calls[t]));
    }

    private static (int, byte[]) Words(int offset, params int[] values) => (offset, [.. values.SelectMany(v => BitConverter.GetBytes((short)v))]);

    /// <summary>All sixteen stocks (player by player, four kinds).</summary>
    private static (int, byte[]) Stocks(Func<int, int, int> stock) =>
        Words(L.Stock, [.. Enumerable.Range(0, 16).Select(i => stock(i / 4, i % 4))]);

    private static void AssertHits(HashSet<(ushort, ushort)> hits, params (ushort, ushort)[] expected) =>
        Assert.Equal(expected.Order(), hits.Order());

    // [DIFFERENTIAL] 22A3:0874, 22A3:082F
    [GameDataFact]
    public void Harvest_shows_a_stock_of_four_digits_and_wipes_it()
    {
        var hits = new HashSet<(ushort, ushort)>();
        var r = HarvestFrameHarness.Run(new(2, [], [Stocks((p, k) => 1_000 + 400 * p + k)], []), hits: hits);
        AssertHits(hits, (0x22A3, 0x08B7), (0x22A3, 0x0869));
        Assert.Contains(r.Events, e => e.StartsWith($"{nameof(HarvestEventKind.Number)}(", StringComparison.Ordinal) && e.Contains("2203"));

        hits.Clear();
        HarvestFrameHarness.Run(new(2, [], [Stocks((_, _) => 999)], []), hits: hits);
        Assert.Empty(hits);
    }

    // [DIFFERENTIAL] 1DEF:06F8
    [GameDataFact]
    public void Gift_phase_shows_a_gain_of_four_digits()
    {
        var hits = new HashSet<(ushort, ushort)>();
        // 254 units a piece instead of at most 56: four of a kind for one player reach four digits (seed chosen)
        ExtraFrameHarness.Run(new(2, [], [Words(L.ProductionIdle, 40, 0), (L.LimitLow, [127]), (L.RandomSeed, BitConverter.GetBytes(15838))], []), hits: hits);
        AssertHits(hits, (0x1DEF, 0x0747));
    }

    // [DIFFERENTIAL] 1F63:0EC7, 1F63:01B2
    [GameDataTheory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Fat_Mike_shows_a_stock_of_four_digits(bool contest, int week)
    {
        var hits = new HashSet<(ushort, ushort)>();
        var r = FatMikeFrameHarness.Run(new(contest ? FatMikeFrameHarness.Routine.Contest : FatMikeFrameHarness.Routine.FatMike, week, [], [Stocks((p, _) => new[] { 1_003, 1_040, 2_399, 999 }[p])], []), hits: hits);
        AssertHits(hits, (0x1F63, 0x0F3C), (0x1F63, 0x0EF4));
        if (contest) return;
        // player 0 fell below 1,000 by paying: the box is wiped as wide as the number before
        Assert.True(BitConverter.ToInt16(r.DataSegment, L.Stock + 6) < 1_000);
    }

    // [DIFFERENTIAL] 08CF:1543
    [GameDataTheory]
    [InlineData(1_002, 1)]
    [InlineData(1_430, 1)]
    [InlineData(999, 0)]
    public void Price_line_shows_a_rocket_price_of_four_digits(int price, int corrections)
    {
        var hits = new HashSet<(ushort, ushort)>();
        var r = PurchaseFrameHarness.Run(new(0, [], [], [Words(L.RocketPrice, price), (L.GemTrading, [1]), (L.OilConsumption, [1])]), hits: hits);
        Assert.Equal(corrections, hits.Count);
        Assert.True(r.PicturesCompared > 0);
    }

    // [DIFFERENTIAL] 0825:047D
    [GameDataTheory]
    [InlineData(99, false)]
    [InlineData(100, false)] // its line is the right border: no number
    [InlineData(102, true)]
    [InlineData(131, true)]
    [InlineData(210, true)]
    public void Week_axis_shows_weeks_of_three_digits(int week, bool corrected)
    {
        var hits = WeekReportSceneHarness.AssertSame(new(1, new Menus.KeyScript(), [(L.Week, (byte)week), (L.Week + 1, 0)]), $"week {week}");
        Assert.Equal(corrected ? [((ushort)0x0825, (ushort)0x0532)] : [], hits);
    }

    /// <summary>
    /// The trade with tanks (wares 0, 1) and dials (2, 3) from 1,040 units on, sold down below 1,000, and the need of more
    /// fields of a kind than the tank has rows for.
    /// </summary>
    // [DIFFERENTIAL] 0C29:09BB, 0C29:109F, 0C29:1108, 0C29:1163, 0C29:146B, 0C29:0B60
    [GameDataFact]
    public void Trade_keeps_stock_and_need_within_box_tank_and_dial()
    {
        var hits = new HashSet<(ushort, ushort)>();
        var set = new[] { Stocks((p, k) => 1_020 + 10 * p + k), (L.FieldsByKind, Enumerable.Repeat((byte)40, 16).ToArray()), (L.LimitLow, [28]) };
        var r = TradeFrameHarness.Run(new(2, [], [], Set: set), hits: hits);
        AssertHits(hits, (0x0A96, 0x05E3), (0x0C29, 0x10E2), (0x0C29, 0x1171), (0x0C29, 0x0BAB), (0x0C29, 0x1472));
        Assert.True(r.Deals > 0);

        hits.Clear();
        TradeFrameHarness.Run(new(2, [], [], Set: [Stocks((_, _) => 999)]), hits: hits);
        Assert.Empty(hits);
    }

    /// <summary>
    /// The tank has 100 rows: from 1,000 to 1,009 units the unchanged original draws it right, row 99 included, so only the number
    /// in the box is corrected (review #553, A1). The rows above it: <see cref="Trade_keeps_stock_and_need_within_box_tank_and_dial"/>.
    /// </summary>
    // [DIFFERENTIAL] 0C29:109F, 0C29:1108, 0C29:1163
    [GameDataFact]
    public void Full_tank_has_a_hundred_rows_as_in_the_unchanged_original()
    {
        var hits = new HashSet<(ushort, ushort)>();
        var r = TradeFrameHarness.Run(new(2, [], [], Set: [Stocks((p, k) => (p + k) % 2 == 0 ? 1_009 : 1_000)]), hits: hits);
        AssertHits(hits, (0x0A96, 0x05E3));
        Assert.True(r.Deals > 0);
    }

    // [DIFFERENTIAL] 0EDE:141A
    [GameDataTheory]
    [InlineData(1_919, "053F", "0004")] // 70 % of it: 1,343
    [InlineData(999, "02BB", "0003")]
    public void Loot_of_four_digits_is_shown(int stock, string loot, string digits)
    {
        var hits = new HashSet<(ushort, ushort)>();
        var h = new CombatHitsHarness(p => p.CorrectFields(x => hits.Add(x)));
        var d = h.Fresh();
        d.Set(L.ActivePlayer, (sbyte)0);
        d.Set(L.RobotParts, (byte)69);
        for (int w = 0; w < 4; w++) d.Set(L.Stock + 8 + 2 * w, (short)stock);
        h.Compare($"stock {stock}", d, 0x0EDE, 0x141A, [1], (s, _, commands) => { CombatHits.Loot(s, 1, commands); return null; });
        Assert.Equal(stock > 999, hits.Count > 0);
        Assert.Equal(4, h.Calls.Count(c => c.StartsWith("Number", StringComparison.Ordinal) && c.Contains($"{loot}, 0000, {digits}")));
    }
}
