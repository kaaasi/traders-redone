using Traders.Core.Purchase;
using Traders.Core.State;
using Traders.Tests.Purchase;
using Traders.Tests.Rules;
using L = Traders.Core.State.DgroupLayout;
using P = Traders.Core.Purchase.PurchaseLayout;
using R = Traders.Core.Purchase.PurchaseRules;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the purchase 08CF:0004 (#429 A063, spur rechenzeit-phasen part 2): for the random states of
/// <see cref="PurchaseRulesDifferentialTests"/> the instructions a routine of 08CF charges equal those the original executes from
/// its entry to its return (RefEmu, interrupts masked, the call overhead measured). The cost harness replaces only the output
/// (0A96, 0A69; one far return each, not counted) and the sound calls 21A7:0054 (their bodies are taken off the port's side);
/// the game's drawing routines of 08CF and 0609, 0609:1FE0/1B72/13C5, 0825:06CB, LXMUL, LDIV and random() run in the original.
/// </summary>
public sealed class PurchaseCostTests
{
    private static readonly Lazy<PurchaseHarness> Shared = new(() => new PurchaseHarness(cost: true));
    private static PurchaseHarness H => Shared.Value;

    private const int Cases = 400;

    private static void Each(List<string> wrong, uint seed, ushort off, Action<Dgroup, Core.OriginalRandom, PurchaseHarness.Recorder> port,
        Func<Inputs, ushort[]>? args = null, Action<Dgroup, Inputs>? arrange = null)
    {
        var r = new Inputs(seed);
        for (int i = 0; i < Cases; i++)
        {
            var d = PurchaseRulesDifferentialTests.State(r);
            arrange?.Invoke(d, r);
            var a = args?.Invoke(r) ?? [];
            var (o, p) = H.Cost(d, off, port, a);
            if (o != p) wrong.Add($"08CF:{off:X4} case {i}: original {o}, port {p}");
        }
    }

    private static void AssertNone(List<string> wrong) =>
        Assert.True(wrong.Count == 0 && H.Uncounted * 5 < H.Counted, $"{wrong.Count} counts differ, {H.Uncounted} of {H.Counted} left out: {string.Join("; ", wrong.Take(10))}");

    /// <summary>The street, the shops' entries, the computer's choices and the checks.</summary>
    // [DIFFERENTIAL] 08CF:0082 – instruction count
    // [DIFFERENTIAL] 08CF:029A – instruction count (with 0609:1FE0, 039C, 03E5)
    // [DIFFERENTIAL] 08CF:039C – instruction count (with 0492, 066D, 09C4, 0BE1 and their drawing routines)
    // [DIFFERENTIAL] 08CF:03E5 – instruction count (with 0DEF, 05F1, 0AF0, 0914, 0455)
    // [DIFFERENTIAL] 08CF:0455 – instruction count
    // [DIFFERENTIAL] 08CF:05F1 – instruction count (with LDIV)
    // [DIFFERENTIAL] 08CF:0AF0 – instruction count (with LDIV)
    // [DIFFERENTIAL] 08CF:0914 – instruction count (with 0813, 084F)
    // [DIFFERENTIAL] 08CF:0DEF – instruction count (with LDIV)
    [GameDataFact]
    public void Street_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        Each(wrong, 0x0082, 0x0082, (d, _, o) => R.Layout(d, o));
        Each(wrong, 0x029A, 0x029A, R.Street);
        Each(wrong, 0x039C, 0x039C, (d, _, o) => R.Enter(d, o));
        Each(wrong, 0x03E5, 0x03E5, (d, _, o) => R.ComputerChoice(d, o.Cost));
        var rh = new Inputs(0x0455);
        for (int i = 0; i < Cases; i++)
        {
            short target = rh.Chance(90) ? (short)rh.Range(0, 3) : rh.Word();
            // 0455 alone: its own 9 + 2|7+2|1 + 7, without the caller's 5 that Head charges
            var (o, p) = H.Cost(PurchaseRulesDifferentialTests.State(rh), 0x0455, (d, _, rec) => R.Head(d, target, rec.Cost),
                (ushort)target);
            if (o != p - 5) wrong.Add($"08CF:0455 case {i}: original {o}, port {p - 5}");
        }
        Each(wrong, 0x05F1, 0x05F1, (d, _, o) => R.ComputerWantsOil(d, o.Cost));
        Each(wrong, 0x0AF0, 0x0AF0, (d, _, o) => R.ComputerWantsRocket(d, o.Cost));
        Each(wrong, 0x0914, 0x0914, (d, _, o) => R.ComputerGemChoice(d, o.Cost));
        Each(wrong, 0x0DEF, 0x0DEF, (d, _, o) => R.CanPlayLotto(d, o.Cost));
        Each(wrong, 0x0813, 0x0813, (d, _, o) => R.CanSellGem(d, o.Cost));
        Each(wrong, 0x084F, 0x084F, (d, _, o) => R.CanBuyGem(d, o.Cost));
        AssertNone(wrong);
    }

    /// <summary>The frames in the shops and at the lotto, the gem deals, the picks, the draw and the blinking.</summary>
    // [DIFFERENTIAL] 08CF:04BA – instruction count (with 0609:1B72, 1981, 193E)
    // [DIFFERENTIAL] 08CF:069F – instruction count (with 0886, 178D, 1859, LXMUL, LDIV)
    // [DIFFERENTIAL] 08CF:09F1 – instruction count (with 0609:1978)
    // [DIFFERENTIAL] 08CF:0CD5 – instruction count (with 0E53, 16B4, 16F5)
    // [DIFFERENTIAL] 08CF:0886 – instruction count
    // [DIFFERENTIAL] 08CF:178D – instruction count
    // [DIFFERENTIAL] 08CF:0E53 – instruction count
    // [DIFFERENTIAL] 08CF:0F4D – instruction count (with 161F, 1688, 0825:06CB)
    // [DIFFERENTIAL] 08CF:115C – instruction count
    [GameDataFact]
    public void Shop_routines_cost_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        Each(wrong, 0x04BA, 0x04BA, (d, _, o) => R.OilShop(d, o));
        Each(wrong, 0x069F, 0x069F, (d, _, o) => R.GemShop(d, o));
        Each(wrong, 0x09F1, 0x09F1, (d, _, o) => R.RocketShop(d, o));
        Each(wrong, 0x0CD5, 0x0CD5, R.Lotto);
        foreach (sbyte dir in new sbyte[] { 1, -1 })
        {
            Each(wrong, (uint)(0x0886 + dir), 0x0886, (d, _, o) => R.TradeGem(d, dir, o), _ => [(ushort)(byte)dir]);
            Each(wrong, (uint)(0x178D + dir), 0x178D, (d, _, o) => R.ChangeGems(d, dir, o), _ => [(ushort)(byte)dir]);
        }
        foreach (short n in new short[] { 1, 2, 0, 3 })
            Each(wrong, (uint)(0x0E53 + n), 0x0E53, (d, _, o) => R.Pick(d, n, o), _ => [(ushort)n]);
        Each(wrong, 0x0F4D, 0x0F4D, R.Draw);
        Each(wrong, 0x115C, 0x115C, (d, _, o) => R.Blink(d, o));
        Each(wrong, 0x0F4E, 0x0F4D, R.Draw, arrange: (d, r) =>
        {
            // the fourth ball: winners with four picks and matching tickets
            d.Set(P.DrawState, (sbyte)2);
            d.Set(P.NextBall, d.S16(P.Remaining));
            for (int p = 0; p < 4; p++)
            {
                d.Set(P.Picks + p, (sbyte)r.Range(3, 4));
                for (int k = 0; k < 4; k++) d.Set(P.Tickets + 4 * p + k, (byte)r.Range(1, 2));
            }
        });
        AssertNone(wrong);
    }

    /// <summary>The street's set-up with its random decoration, the price line and the new draw.</summary>
    // [DIFFERENTIAL] 08CF:1348 – instruction count (with 0609:1ED9, 1256, 13C5, 15C6, 15F5, 1981, 18B5, 161F, 1543, LXMUL, LDIV)
    // [DIFFERENTIAL] 08CF:1543 – instruction count
    [GameDataFact]
    public void Setup_costs_the_instructions_of_the_original()
    {
        var wrong = new List<string>();
        // 1348 without its last four instructions (pop di, pop si, pop bp, retf), which Purchase.Run charges
        var r = new Inputs(0x1348);
        for (int i = 0; i < Cases; i++)
        {
            var (o, p) = H.Cost(PurchaseRulesDifferentialTests.State(r), 0x1348, R.Setup);
            if (o != p + 4) wrong.Add($"08CF:1348 case {i}: original {o}, port {p + 4}");
        }
        r = new Inputs(0x1543);
        for (int i = 0; i < Cases; i++)
        {
            var d = PurchaseRulesDifferentialTests.State(r);
            int text = r.Range(16, 22);
            int value = r.Chance(70) ? r.Range(0, 9999) : (int)r.Next();
            short digits = (short)(r.Chance(90) ? r.Range(1, 5) : r.Range(-3, 30));
            ushort off = d.U16(P.TextTable + 4 * text), seg = d.U16(P.TextTable + 4 * text + 2);
            var (o, p) = H.Cost(d, 0x1543, (pd, _, rec) => R.PriceLine(pd, rec, text, value, digits), off, seg,
                (ushort)value, (ushort)(value >> 16), (ushort)digits);
            if (o != p) wrong.Add($"08CF:1543 case {i}: original {o}, port {p}");
        }
        AssertNone(wrong);
    }
}
