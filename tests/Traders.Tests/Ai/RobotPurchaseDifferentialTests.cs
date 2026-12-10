using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Input;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Input;
using L = Traders.Core.Ai.RobotPurchaseLayout;

namespace Traders.Tests.Ai;

/// <summary>
/// Differential tests of the robot purchase AI 16D6 on prepared data segments (finding
/// docs/routines/16D6_000E_roboterkauf_ki.md): the same bytes go into the original (RefEmu, LoadOnly, direct far call) and
/// the port; the whole data segment, the random state DS:10D2, the number of random() draws and AL (where returned) must
/// match. Inputs start from the initialised data of T.EXE and randomise players, money (also short and negative), parts,
/// robot fields, prices, limits, plans and shop positions around the branch edges. Expected values come only from the RefEmu.
/// </summary>
public class RobotPurchaseDifferentialTests
{
    private const ushort Seg = 0x16D6;

    private static readonly Lazy<RobotPurchaseHarness> Shared = new(() => new RobotPurchaseHarness());

    private static int Money(Random r) => r.Next(6) switch
    {
        0 => r.Next(0, 60),                  // short of money
        1 => r.Next(-2000, 0),               // negative
        2 => r.Next(20000, 2_000_000),       // plenty
        _ => r.Next(0, 8000),
    };

    /// <summary>A random but terminating state: positive prices for the stock items 1..7, finite limits.</summary>
    internal static Dgroup Arrange(RobotPurchaseHarness h, Random r)
    {
        var d = h.Reset();
        sbyte player = (sbyte)r.Next(4);
        d.Set(DgroupLayout.ActivePlayer, player);
        for (int p = 0; p < 4; p++)
        {
            d.Set(DgroupLayout.IsComputer + p, (byte)(r.Next(5) == 0 ? r.Next(3) : 1));
            d.Set(DgroupLayout.Rank + p, (byte)(r.Next(12) == 0 ? r.Next(256) : r.Next(4)));
            d.Set(DgroupLayout.Cash + 4 * p, Money(r));
            d.Set(L.RobotBudget + 4 * p, Money(r));
            for (int i = 0; i < 6; i++) d.Set(DgroupLayout.RobotParts + 6 * p + i, (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(0, 80)));
            ushort Field() => (ushort)(r.Next(6) == 0 ? r.Next(0x10000) : r.Next(0, 40));
            d.Set(DgroupLayout.Robot376C + 4 * p, Field());
            d.Set(DgroupLayout.Robot376E + 4 * p, Field());
            d.Set(DgroupLayout.Robot2EF8 + 2 * p, Field());
            d.Set(DgroupLayout.Robot377C + p, (byte)Field());
            d.Set(DgroupLayout.Robot40EC + 2 * p, Field());
            d.Set(DgroupLayout.Robot33DC + 2 * p, Field());
            d.Set(DgroupLayout.Robot3016 + 2 * p, Field());
            d.Set(RobotSharedLayout.OwnedUpgrade + p, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(4)));
            d.Set(L.PlanType + p, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(4)));
            for (int i = 0; i < 8; i++)
            {
                d.Set(L.RobotStock + 16 * p + 2 * i, (ushort)(r.Next(5) == 0 ? r.Next(0x10000) : r.Next(0, 30)));
                d.Set(L.PlanCount + 16 * p + 2 * i, (ushort)(r.Next(5) == 0 ? r.Next(0x10000) : r.Next(0, 30)));
            }
            for (int i = 0; i < 3; i++) d.Set(L.PlanPartLevel + 3 * p + i, (byte)(r.Next(4) == 0 ? r.Next(256) : r.Next(7)));
            for (int i = 0; i < 12; i++) d.Set(L.ShoppingList + 12 * p + i, (byte)r.Next(0, 33));
            d.Set(L.ListIndex + p, (byte)r.Next(0, 11));
            d.Set(L.TargetItem + p, (byte)(r.Next(10) == 0 ? r.Next(256) : r.Next(0, 33)));
            d.Set(L.RobotShop + p, (byte)(r.Next(10) == 0 ? 0xFF : r.Next(5)));
            d.Set(L.RobotItem + p, (byte)(r.Next(6) == 0 ? 0xFF : r.Next(0, 33)));
            d.Set(L.RobotStep + p, (byte)(r.Next(3) switch { 0 => 0, 1 => 2, _ => 0xFE }));
            d.Set(L.RobotPhaseMode + p, (byte)(r.Next(6) == 0 ? r.Next(256) : r.Next(0x0B, 0x0D)));
            d.Set(L.TargetX + 2 * p, (short)r.Next(0, 320));
            d.Set(L.ObjectX + L.ObjectStride * p, (short)r.Next(0, 320));
            d.Set(ControlReader.Bits + p, (byte)r.Next(256));
        }
        if (r.Next(2) == 0) // half of the cases keep the original price table
            for (int i = 0; i < 12; i++)
                d.Set(RobotSharedLayout.ItemPrice + 2 * i, (short)(i is >= 1 and < 8 ? r.Next(1, 2000) : r.Next(-500, 3000)));
        if (r.Next(3) == 0)
            for (int i = 0; i < 8; i++) d.Set(L.RobotItemLimit + 2 * i, (ushort)r.Next(0, 200));
        d.Set(L.RobotDrawPlayer, (short)(r.Next(3) == 0 ? player : r.Next(4)));
        d.Set(L.PlanMoney, Money(r));
        for (int i = 0; i < 3; i++) d.Set(L.PartCredit + 2 * i, (short)r.Next(0, 2000));
        d.Set(L.TypeCredit, (short)r.Next(0, 2000));
        for (int i = 0; i < 8; i++) d.Set(L.PlanCredit + 2 * i, (short)(r.Next(4) == 0 ? r.Next(-50, 50) : r.Next(0, 30)));
        for (int i = 0; i < 8; i++) d.Set(L.PlanPrice + 2 * i, (short)r.Next(1, 2000));
        d.Set(DgroupLayout.RandomSeed, (uint)r.Next());
        // the battle level that 0067 recomputes; ranks 4+ from random(Rank + 1) need a gate above 5 (150F:1B56)
        if (r.Next(2) == 0) d.Set(DgroupLayout.Robot376C + 4 * player, (ushort)r.Next(6, 40));
        return d;
    }

    // [DIFFERENTIAL] 16D6:000E
    [GameDataFact]
    public void Plan_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x000E);
        int drawn = 0;
        for (int n = 0; n < 300; n++)
        {
            var d = Arrange(h, r);
            h.Compare($"000E case {n}", d, 0x000E, [], (x, rnd) => { RobotPurchase.Plan(x, rnd); return null; });
            drawn += h.Draws;
        }
        Assert.True(drawn > 0, "no case reached the random draw of 0067");
    }

    // [DIFFERENTIAL] 16D6:0067
    [GameDataFact]
    public void PlanPlayer_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x0067);
        for (int n = 0; n < 500; n++)
        {
            var d = Arrange(h, r);
            h.Compare($"0067 case {n}", d, 0x0067, [], (x, rnd) => { RobotPurchase.PlanPlayer(x, rnd); return null; });
        }
    }

    // [DIFFERENTIAL] 16D6:01ED
    [GameDataFact]
    public void BuyParts_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x01ED);
        for (int n = 0; n < 400; n++)
        {
            var d = Arrange(h, r);
            int money = Money(r);
            h.Compare($"01ED case {n}", d, 0x01ED, [(ushort)money, (ushort)(money >> 16)],
                (x, _) => { RobotPurchase.BuyParts(x, money); return null; });
        }
    }

    // [DIFFERENTIAL] 16D6:037C
    [GameDataFact]
    public void BuyStock_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x037C);
        for (int n = 0; n < 400; n++)
        {
            var d = Arrange(h, r);
            int money = Money(r);
            // PlanCount[7] = 7 after the seven rounds opens the extra rounds: limit 7 for item 7 in a part of the cases
            if (r.Next(3) == 0) d.Set(L.RobotItemLimit + 14, (ushort)7);
            int left = 0;
            h.Compare($"037C case {n}", d, 0x037C, [(ushort)money, (ushort)(money >> 16)],
                (x, _) => left = RobotPurchase.BuyStock(x, money));
            Assert.Equal(h.P.ReadDword(L.PlanMoney), unchecked((uint)left)); // DX:AX is PlanMoney
        }
    }

    // [DIFFERENTIAL] 16D6:0499
    [GameDataFact]
    public void BuyItem_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x0499);
        for (int n = 0; n < 1500; n++)
        {
            var d = Arrange(h, r);
            short item = (short)r.Next(1, 8);
            short count = (short)(r.Next(6) == 0 ? r.Next(-5, 2000) : r.Next(0, 30));
            if (r.Next(4) == 0) d.Set(L.RobotItemLimit + 2 * item, (ushort)r.Next(0x10000)); // unsigned compare
            h.Compare($"0499({item},{count}) case {n}", d, 0x0499, [(ushort)item, (ushort)count],
                (x, _) => RobotPurchase.BuyItem(x, item, count));
        }
    }

    // [DIFFERENTIAL] 16D6:02F7
    [GameDataFact]
    public void BuyPart_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x02F7);
        for (int n = 0; n < 1500; n++)
        {
            var d = Arrange(h, r);
            short slot = (short)r.Next(0, 3), level = (short)(r.Next(8) == 0 ? r.Next(-2, 9) : r.Next(0, 7));
            h.Compare($"02F7({slot},{level}) case {n}", d, 0x02F7, [(ushort)slot, (ushort)level],
                (x, _) => RobotPurchase.BuyPart(x, slot, level));
        }
    }

    // [DIFFERENTIAL] 16D6:057C
    [GameDataFact]
    public void BuyType_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x057C);
        for (int n = 0; n < 800; n++)
        {
            var d = Arrange(h, r);
            short type = (short)r.Next(0, 4);
            h.Compare($"057C({type}) case {n}", d, 0x057C, [(ushort)type], (x, _) => RobotPurchase.BuyType(x, type));
        }
    }

    /// <summary>
    /// The purchase edge of 057C: PlanMoney + TypeCredit = price - 1 / price / price + 1, with positive, zero and negative credit
    /// and positive and negative prices. The random cases of the test above hit the equality practically never, so the mutation
    /// <c>price &gt; sum</c> → <c>price &gt;= sum</c> survived. The reached outcomes are counted; expected values come from the RefEmu.
    /// </summary>
    // [DIFFERENTIAL] 16D6:057C
    [GameDataFact]
    public void BuyType_at_the_purchase_edge_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x057D);
        int[] bought = new int[3], refused = new int[3];
        for (int n = 0; n < 900; n++)
        {
            var d = Arrange(h, r);
            short type = (short)r.Next(0, 4);
            int delta = n % 3 - 1;                               // -1: one short, 0: exactly the price, +1: one spare
            short credit = (short)(r.Next(3) switch { 0 => r.Next(-500, 0), 1 => 0, _ => r.Next(1, 2000) });
            d.Set(L.TypeCredit, credit);
            short price = RobotHelpers.ItemPrice(d, Int16Math.S(type + 8));
            d.Set(L.PlanMoney, price - credit + delta);          // PlanMoney + TypeCredit = price + delta
            int? result = null;
            h.Compare($"057C edge({type}, delta {delta}, credit {credit}) case {n}", d, 0x057C, [(ushort)type],
                (x, _) => result = RobotPurchase.BuyType(x, type));
            (result == 1 ? bought : refused)[delta + 1]++;
        }
        Assert.True(refused[0] > 0 && bought[1] > 0 && bought[2] > 0, $"edge not reached: refused at -1 {refused[0]}, bought at 0 {bought[1]}, bought at +1 {bought[2]}");
    }

    // [DIFFERENTIAL] 16D6:05DB
    [GameDataFact]
    public void BuildList_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x05DB);
        for (int n = 0; n < 800; n++)
        {
            var d = Arrange(h, r);
            h.Compare($"05DB case {n}", d, 0x05DB, [], (x, _) => { RobotPurchase.BuildList(x); return null; });
        }
    }

    // Branch edges 7/8, 11/12, the modulo-7 edges, the last part 32 and negative items.
    private static readonly short[] EdgeItems = [-8, -1, 0, 7, 8, 11, 12, 18, 19, 25, 26, 32, 33, 40];

    // [DIFFERENTIAL] 16D6:0823
    [GameDataFact]
    public void Done_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x0823);
        for (int n = 0; n < 1500; n++)
        {
            var d = Arrange(h, r);
            short item = n < EdgeItems.Length * 30 ? EdgeItems[n % EdgeItems.Length] : (short)r.Next(0, 33);
            h.Compare($"0823({item}) case {n}", d, 0x0823, [(ushort)item], (x, _) => RobotPurchase.Done(x, item));
        }
    }

    // [DIFFERENTIAL] 16D6:06F6
    [GameDataFact]
    public void Control_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x06F6);
        for (int n = 0; n < 1500; n++)
        {
            var d = Arrange(h, r);
            h.Compare($"06F6 case {n}", d, 0x06F6, [], (x, _) => { RobotPurchase.Control(x); return null; });
        }
    }

    /// <summary>Puts the pointer of the current player near TargetX and the target item into the range of its counter.</summary>
    private static void NearTarget(Dgroup d, Random r)
    {
        short p = d.S8(DgroupLayout.ActivePlayer);
        short x = (short)r.Next(0, 320);
        d.Set(L.TargetX + 2 * p, x);
        d.Set(L.ObjectX + L.ObjectStride * p, (short)(x + r.Next(-2, 3)));
        if (r.Next(2) == 0) d.Set(L.RobotItem + p, d.U8(L.TargetItem + p));
        if (r.Next(2) == 0) d.Set(L.RobotDrawPlayer, p);
        if (r.Next(2) == 0)
        {
            sbyte shop = (sbyte)r.Next(5);
            d.Set(L.RobotShop + p, shop);
            d.Set(L.TargetItem + p, (byte)r.Next(d.S8(L.ShopFirstItem + shop), d.S8(L.ShopLastItem + shop) + 1));
            d.Set(L.RobotItem + p, d.U8(L.TargetItem + p));
        }
    }

    // [DIFFERENTIAL] 16D6:074B
    [GameDataFact]
    public void AtShop_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x074B);
        for (int n = 0; n < 1500; n++)
        {
            var d = Arrange(h, r);
            NearTarget(d, r);
            h.Compare($"074B case {n}", d, 0x074B, [], (x, _) => { RobotPurchase.AtShop(x); return null; });
        }
    }

    // [DIFFERENTIAL] 16D6:08D6
    [GameDataFact]
    public void Walk_matches_the_original()
    {
        var h = Shared.Value;
        var r = new Random(0x08D6);
        for (int n = 0; n < 1500; n++)
        {
            var d = Arrange(h, r);
            NearTarget(d, r);
            h.Compare($"08D6 case {n}", d, 0x08D6, [], (x, _) => { RobotPurchase.Walk(x); return null; });
        }
    }
}
