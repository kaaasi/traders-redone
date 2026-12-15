using Traders.Core.Field;
using Traders.Core.State;
using K = Traders.Core.Purchase.PurchaseEventKind;

namespace Traders.Core.Purchase;

/// <summary>
/// Computing time of the purchase's own drawing routines of 08CF and of the field routines it calls (#429 A063, spur
/// rechenzeit-phasen part 2): the instructions of each from its entry to its return for the data segment at the call; the list
/// entries of 0A96 and the shadowed texts of 0A69 they call are charged by the output.
/// </summary>
public static class PurchaseCost
{
    /// <summary>
    /// Own instructions of the routine behind a purchase request of the core (<see cref="PurchaseEvent"/>), or 0 for requests
    /// whose routine the caller charges itself or that are no call (list entries, sound).
    /// </summary>
    // [ORIGINAL] 08CF:193E instruction count: 31 (DrawCash, with the call of 0A96:05FB)
    // [ORIGINAL] 08CF:1859 instruction count: 45 (DrawGemCredit, with the calls of 0A96:0525 and 057A)
    // [ORIGINAL] 08CF:172A instruction count: 5, the loop test 7 per gem and once more, 36 per gem (with 0A96:0030), 3
    // [ORIGINAL] 08CF:16B4 instruction count: 31 (DrawTicket); 08CF:16F5: 26 (ClearTicket); 08CF:1688: 22 (ClearBalls)
    // [ORIGINAL] 08CF:15C6 instruction count: 22 (DrawShop); 08CF:15F5: 19 (DrawDecoration); 08CF:1981: 21 (DrawShopOil, its
    // last five instructions lie behind the segment's end, 0A69:0000–000A)
    // [ORIGINAL] 08CF:18B5 instruction count: 7, 1 when the countdown is above 30, 49 (DrawClock, the clock hands 0A96:0433)
    // [ORIGINAL] 0609:18E5 instruction count: 22 (EmptyPanel); 0609:1879 Week.ReportCost.Emblem; 0609:1AC0
    // Planting.PlayerPictureCost; 0609:1978 RocketIconsCost
    public static long Own(Dgroup d, PurchaseEvent e)
    {
        var a = e.Args;
        return e.Kind switch
        {
            K.DrawCash => 31,
            K.DrawGemCredit => 45,
            K.DrawGems => 5 + 7 + 3 + Math.Max(0, (int)a[1]) * (36 + 7),
            K.DrawTicket => 31,
            K.ClearTicket => 26,
            K.ClearBalls => 22,
            K.DrawShop => 22,
            K.DrawDecoration => 19,
            K.DrawShopOil => 21,
            K.DrawClock => 7 + (a[0] > 0x1E ? 1 : 0) + 49,
            K.EmptyPanel => 22,
            K.Emblem => Week.ReportCost.Emblem(a[2]),
            K.DrawOilBar => Planting.PlayerPictureCost(d),
            K.DrawRockets => RocketIconsCost(a[1]),
            _ => 0,
        };
    }

    /// <summary>Own instructions of 0609:1978 (the rocket icons of a player with <paramref name="rockets"/> rockets).</summary>
    // [ORIGINAL] 0609:1978 instruction count: 5, per rocket 8 for the test, 2 and 25 (from the sixth) or 23, 1 for the
    // increment; 8 for the last test and 3 for the return (FieldCursor.SelectionCost)
    public static long RocketIconsCost(short rockets)
    {
        long n = 5 + 8 + 3;
        for (short i = 0; i <= Int16Math.S(rockets - 1); i++) n += 8 + 2 + (i > 4 ? 25 : 23) + 1;
        return n;
    }

    /// <summary>[ORIGINAL] 21AF:000D instruction count: 5, per object 2 + 1 + 70, the last test 2, 3 for the return.</summary>
    public const long InitObjectsCost = 5 + 8 * (2 + 1 + 70) + 2 + 3;

    /// <summary>[ORIGINAL] 0609:21BA instruction count with 21AF:045E: 9 + 9 (FieldPictureCost.OutOfTime).</summary>
    public const long HideCursorCost = 9 + 9;
}
