using Traders.Core.Events;
using Traders.Core.Field;
using Traders.Core.Rules;
using Traders.Core.Sound;
using Traders.Core.State;
using K = Traders.Core.Purchase.PurchaseEventKind;
using L = Traders.Core.State.DgroupLayout;
using P = Traders.Core.Purchase.PurchaseLayout;

namespace Traders.Core.Purchase;

/// <summary>
/// Rules of the purchase 08CF:0004 (finding docs/routines/08CF_0004_einkauf.md): the walk along the shops, the shops for
/// oil, rockets and gems, the lotto with its draw, the computer's choices and the set-up of the street with its random
/// decoration. Works on the data segment like the original; drawing and sound are emitted as <see cref="PurchaseEvent"/>s (and
/// <see cref="FieldEvent"/>s from the field routines it calls) in the original's order.
/// </summary>
public static class PurchaseRules
{
    /// <summary>Segment value the events carry for a near string of the data segment (the original pushes DS).</summary>
    public const short DataSegment = 0;

    private static int Pl(Dgroup d) => d.S8(P.Player);
    private static int At(int offset) => Int16Math.U(offset);
    private static int Cash(Dgroup d) => d.S32(At(L.Cash + 4 * Pl(d)));
    private static void SetCash(Dgroup d, int value) => d.Set(At(L.Cash + 4 * Pl(d)), value);
    private static short PanelX(Dgroup d, int add) => Int16Math.S((Pl(d) << 6) + add);

    /// <summary>A purchase request with the own instructions of its routine (<see cref="PurchaseCost.Own"/>).</summary>
    private static void Emit(Dgroup d, IPurchaseOutput o, K kind, params short[] args)
    {
        var e = new PurchaseEvent(kind, args);
        o.Cost?.Charge(PurchaseCost.Own(d, e));
        o.Emit(e);
    }

    /// <summary>21A7:0054(channel, sound) with its instructions and its point in the work (the caller charges the call).</summary>
    private static void Sound(Dgroup d, IPurchaseOutput o, short channel, short sound)
    {
        o.Cost?.ChargeSound(SoundCost.Effect(d));
        Emit(d, o, K.Sound, channel, sound);
    }

    private static void C(IPurchaseOutput o, long n) => o.Cost?.Charge(n);

    /// <summary>random(n) 21FD:01BA with its instruction count.</summary>
    private static short Rand(OriginalRandom random, IPurchaseOutput o, short n)
    {
        if (o.Cost is { } c) c.Charge(OriginalRandom.Cost(random.Seed, n));
        return random.Next(n);
    }

    private static void DrawCash(Dgroup d, IPurchaseOutput o)
    {
        int cash = Cash(d);
        Emit(d, o, K.DrawCash, (short)Pl(d), (short)cash, (short)(cash >> 16));
    }

    private static void Emblem(Dgroup d, IPurchaseOutput o, short rank) => Emit(d, o, K.Emblem, PanelX(d, 0x20), 6, rank);

    private static void OwnEmblem(Dgroup d, IPurchaseOutput o) => Emblem(d, o, d.U8(At(L.Rank + Pl(d))));

    /// <summary>08CF:16F5 – clears the ticket of the player DS:37AA.</summary>
    // Drawn in part 3 (scene): 08CF:16F5 – 0A96:0267(F0h, B0h, 20h, 16h, p·40h + 1Ah, 35h, 2Ch, 0Ah); drawing only
    private static void ClearTicket(Dgroup d, IPurchaseOutput o) => Emit(d, o, K.ClearTicket, (short)Pl(d));

    /// <summary>08CF:16B4(slot, number) – one number of the ticket of the player DS:37AA.</summary>
    // Drawn in part 3 (scene): 08CF:16B4 – 0A96:0030(number·0Ah + F0h, CFh, 0Ah, 0Ah, p·40h + slot·0Bh + 1Ah, 35h); drawing only
    private static void DrawTicket(Dgroup d, IPurchaseOutput o, short slot, short number) =>
        Emit(d, o, K.DrawTicket, slot, number, (short)Pl(d));

    /// <summary>The value of all gems of one unit: DS:4436 · DS:3CF0 / 100 (32-bit, LXMUL and LDIV).</summary>
    public static int GemValue(Dgroup d) => LongMath.Div(LongMath.Mul(d.S32(L.GemPriceFactor), d.S32(L.BaseUnit)), 100);

    /// <summary>
    /// 08CF:0082: x positions of the shops – lotto at 60h − 20h · (oil + gems switched on), then oil (only with OIL
    /// CONSUMPTION), rockets and gems in steps of 40h.
    /// </summary>
    // [ORIGINAL] 08CF:0082 instruction count: 19, 4 with OIL CONSUMPTION, 8
    public static void Layout(Dgroup d, IPurchaseOutput? o = null)
    {
        o?.Cost?.Charge(19 + (d.U8(L.OilConsumption) == 1 ? 4 : 0) + 8);
        short x = Int16Math.S(0x60 - ((d.U8(L.OilConsumption) + d.U8(L.GemTrading)) << 5));
        d.Set(P.LottoX, x);
        x = Int16Math.S(x + 0x40);
        if (d.U8(L.OilConsumption) == 1)
        {
            d.Set(P.OilX, x);
            x = Int16Math.S(x + 0x40);
        }
        d.Set(P.RocketX, x);
        x = Int16Math.S(x + 0x40);
        d.Set(P.GemX, x);
    }

    /// <summary>
    /// 08CF:029A: one frame of the player DS:37AA in the street – a running move goes on (0609:1FE0); otherwise the computer
    /// chooses (08CF:03E5) and the action moves to the next shop right (0) or left (1), skipping the oil shop without OIL
    /// CONSUMPTION and the gem shop without GEM TRADING, or enters the shop (2, 08CF:039C).
    /// </summary>
    // [ORIGINAL] 08CF:029A instruction count: 10; moving: the call of 0609:1FE0 and jmp; else 5, a computer the call of 03E5,
    // 12; left 2 + 3, without oil 2 (1 at shop 1), 2, below 0 jmp, else 16; right 3, without oil 2 (1), 2, without gems 2 (1),
    // 2, above 3 jmp, else 16; enter 2 + 2 + jmp + the call of 039C and jmp; else 2 + 2 + jmp; 3 to the return
    public static void Street(Dgroup d, OriginalRandom random, IPurchaseOutput o)
    {
        int p = Pl(d);
        C(o, 10 + 3);
        if (d.S16(At(P.MoveTimer + 2 * p)) != 0)
        {
            C(o, 2);
            Planting.Move(d, o, o.Cost);
            return;
        }
        C(o, 5);
        if (d.U8(At(L.IsComputer + p)) == 1)
        {
            C(o, 1);
            ComputerChoice(d, o.Cost);
        }
        C(o, 12);
        p = Pl(d);
        sbyte shop = d.S8(At(P.Shop + p));
        switch (d.S8(At(P.Action + p)))
        {
            case 1:
                C(o, 2 + 3);
                shop--;
                if (d.U8(L.OilConsumption) == 0)
                {
                    C(o, 2 + (shop == 1 ? 1 : 0));
                    if (shop == 1) shop--;
                }
                C(o, 2);
                if (shop < 0)
                {
                    C(o, 1);
                    return;
                }
                C(o, 16);
                d.Set(At(P.Shop + p), shop);
                d.Set(At(P.Direction + 2 * p), (short)1);
                d.Set(At(P.MoveTimer + 2 * p), (short)0x21);
                return;
            case 0:
                C(o, 3);
                shop++;
                if (d.U8(L.OilConsumption) == 0)
                {
                    C(o, 2 + (shop == 1 ? 1 : 0));
                    if (shop == 1) shop++;
                }
                C(o, 2);
                if (d.U8(L.GemTrading) == 0)
                {
                    C(o, 2 + (shop == 3 ? 1 : 0));
                    if (shop == 3) shop++;
                }
                C(o, 2);
                if (shop > 3)
                {
                    C(o, 1);
                    return;
                }
                C(o, 16);
                d.Set(At(P.Shop + p), shop);
                d.Set(At(P.Direction + 2 * p), (short)0);
                d.Set(At(P.MoveTimer + 2 * p), (short)0x21);
                return;
            case 2:
                C(o, 2 + 2 + 1 + 1);
                Enter(d, o);
                C(o, 1);
                return;
            default:
                C(o, 2 + 2 + 1);
                return;
        }
    }

    /// <summary>
    /// 08CF:039C: the player DS:37AA enters the shop in front of it – lotto (only while the draw waits, DS:15A2 = FFh), oil,
    /// rockets or gems.
    /// </summary>
    // [ORIGINAL] 08CF:039C instruction count: 10, outside the table 2; else 2 for the table jump, the call and jmp (lotto: 2, the
    // call only while the draw waits, jmp), 2 to the return
    public static void Enter(Dgroup d, IPurchaseOutput o)
    {
        sbyte shop = d.S8(At(P.Shop + Pl(d)));
        C(o, 10 + 2 + (shop is >= 0 and <= 3 ? 2 + 1 : 0));
        switch (shop)
        {
            case 0:
                C(o, 2);
                if (d.S8(P.DrawState) == P.DrawWaiting)
                {
                    C(o, 1);
                    EnterLotto(d, o);
                }
                break;
            case 1:
                C(o, 1);
                EnterOil(d, o);
                break;
            case 2:
                C(o, 1);
                EnterRockets(d, o);
                break;
            case 3:
                C(o, 1);
                EnterGems(d, o);
                break;
        }
    }

    /// <summary>
    /// 08CF:03E5: the computer DS:37AA heads for the lotto (if it may play and has fewer than four numbers), else for oil,
    /// rockets or gems as far as it wants them; with no wish its action is FFh.
    /// </summary>
    // [ORIGINAL] 08CF:03E5 instruction count: 5 with the call of 0DEF, may play 5 for the picks; each wish 3 with its call and,
    // when it holds, 5 with the call of 0455; no wish 4; pop bp, retf
    public static void ComputerChoice(Dgroup d, Phases.LogicCost? c = null)
    {
        c?.Charge(5 + 2);
        bool lotto = CanPlayLotto(d, c);
        if (lotto) c?.Charge(5);
        if (lotto && d.S8(At(P.Picks + Pl(d))) < 4) Head(d, 0, c);
        else
        {
            c?.Charge(3);
            if (ComputerWantsOil(d, c)) Head(d, 1, c);
            else
            {
                c?.Charge(3);
                if (ComputerWantsRocket(d, c)) Head(d, 2, c);
                else
                {
                    c?.Charge(3);
                    if (ComputerGemChoice(d, c) != 0) Head(d, 3, c);
                    else
                    {
                        c?.Charge(4);
                        d.Set(At(P.Action + Pl(d)), (sbyte)-1);
                    }
                }
            }
        }
    }

    /// <summary>08CF:0455(target): action towards the shop – 0 (right) if it lies right, 1 (left) if left, 2 (enter) if here.</summary>
    // [ORIGINAL] 08CF:0455 instruction count (with the caller's 5 around its call): 9, left of it 2, else 7 and 2 or 1; 7
    public static void Head(Dgroup d, short target, Phases.LogicCost? c = null)
    {
        short shop = d.S8(At(P.Shop + Pl(d)));
        c?.Charge(5 + 9 + (shop < target ? 2 : 7 + (shop > target ? 2 : 1)) + 7);
        sbyte action = shop < target ? (sbyte)0 : shop > target ? (sbyte)1 : (sbyte)2;
        d.Set(At(P.Action + Pl(d)), action);
    }

    /// <summary>08CF:0492: into the oil shop (mode 0Ch) – empty panel, cash, sound (0, 50h).</summary>
    // [ORIGINAL] 08CF:0492
    // [ORIGINAL] 08CF:0492 instruction count: 7 with the call of 0609:18E5, the call of 193E, 5 with the call of 21A7:0054, 4
    public static void EnterOil(Dgroup d, IPurchaseOutput o)
    {
        C(o, 7 + 1 + 5 + 4);
        d.Set(At(P.Mode + Pl(d)), P.OilShop);
        Emit(d, o, K.EmptyPanel, (short)Pl(d));
        DrawCash(d, o);
        Sound(d, o, 0, 0x50);
    }

    /// <summary>08CF:066D: into the gem shop (mode 0Eh) – empty panel, cash, gems, gem account, sound (0, 50h).</summary>
    // [ORIGINAL] 08CF:066D
    // [ORIGINAL] 08CF:066D instruction count: 7 with the call of 0609:18E5, the calls of 193E, 172A and 1859, 5 with the call of
    // 21A7:0054, 4
    public static void EnterGems(Dgroup d, IPurchaseOutput o)
    {
        C(o, 7 + 3 + 5 + 4);
        d.Set(At(P.Mode + Pl(d)), P.GemShop);
        Emit(d, o, K.EmptyPanel, (short)Pl(d));
        DrawCash(d, o);
        DrawGems(d, o);
        DrawGemCredit(d, o);
        Sound(d, o, 0, 0x50);
    }

    /// <summary>08CF:09C4: into the rocket shop (mode 0Bh) – empty panel, cash, rockets, sound (0, 50h).</summary>
    // [ORIGINAL] 08CF:09C4
    // [ORIGINAL] 08CF:09C4 instruction count: 7 with the call of 0609:18E5, the calls of 193E and 0609:1978, 5 with the call of
    // 21A7:0054, 4
    public static void EnterRockets(Dgroup d, IPurchaseOutput o)
    {
        C(o, 7 + 2 + 5 + 4);
        d.Set(At(P.Mode + Pl(d)), P.RocketShop);
        Emit(d, o, K.EmptyPanel, (short)Pl(d));
        DrawCash(d, o);
        DrawRockets(d, o);
        Sound(d, o, 0, 0x50);
    }

    /// <summary>
    /// 08CF:0BE1: to the lotto (mode 0Dh) – empty panel, cash, sound (0, 50h), no numbers picked, ticket cleared; with cash of
    /// at least the ticket price DS:40CC text 18 and the four empty numbers, else texts 16 and 17.
    /// </summary>
    // [ORIGINAL] 08CF:0BE1
    // [ORIGINAL] 08CF:0BE1 instruction count: 31 with the calls of 0609:18E5, 193E, 21A7:0054 and 16F5 to the cash test; the
    // 32-bit compare (jl; jnz 1; equal high words cmp, jc 2); enough 18 and per number 13 with the call of 16B4 and the test 2,
    // the first test 2, jmp 1; else 32; 3 to the return
    public static void EnterLotto(Dgroup d, IPurchaseOutput o)
    {
        int p = Pl(d);
        C(o, 31 + 3);
        d.Set(At(P.Mode + p), P.Lotto);
        Emit(d, o, K.EmptyPanel, (short)p);
        DrawCash(d, o);
        Sound(d, o, 0, 0x50);
        d.Set(At(P.Picks + p), (byte)0);
        ClearTicket(d, o);
        short x = PanelX(d, 0x26);
        C(o, CompareCost(Cash(d), d.S16(L.LottoPrice), true));
        if (Cash(d) >= d.S16(L.LottoPrice))
        {
            C(o, 18 + 2 + 4 * (13 + 2) + 1);
            Text(d, o, x, 0x1A, P.TextLotto, 2, 5);
            for (short slot = 0; slot <= 3; slot++)
            {
                d.Set(At(P.Tickets + 4 * Pl(d) + slot), (byte)0);
                DrawTicket(d, o, slot, 0);
            }
        }
        else
        {
            C(o, 32);
            Text(d, o, x, 0x1A, P.TextBroke, 8, 5);
            Text(d, o, x, 0x20, P.TextDown, 8, 5);
        }
    }

    /// <summary>
    /// The branch instructions of the 32-bit compare of <paramref name="value"/> with <paramref name="limit"/> after its first
    /// cmp and jump on the high words: 0 when they decide at once with that jump, 1 for the second jump on them, 2 more for the
    /// low words when they are equal. <paramref name="lessFirst"/>: the first jump is taken for a smaller high word (jl, then
    /// jnz), otherwise for a greater one (jg, then jl).
    /// </summary>
    private static long CompareCost(int value, int limit, bool lessFirst)
    {
        short vh = (short)(value >> 16), lh = (short)(limit >> 16);
        if (lessFirst ? vh < lh : vh > lh) return 0;
        return vh == lh ? 1 + 2 : 1;
    }

    private static void Text(Dgroup d, IPurchaseOutput o, short x, short y, int text, short colour, short shadow)
    {
        int at = P.TextTable + 4 * text;
        Emit(d, o, K.Text, x, y, d.S16(at), d.S16(at + 2), colour, shadow);
    }

    /// <summary>
    /// 08CF:04BA: one frame of the player DS:37AA in the oil shop – the computer leaves (3) when it wants no oil and buys (0)
    /// when its input delay DS:3786 has run out; 0 or fire buys one unit (cash at least DS:43F4, oil below 28h, shop not
    /// empty; 0609:1B72(1) adds it), 3 leaves.
    /// </summary>
    // [ORIGINAL] 08CF:04BA instruction count: 7; a computer 3 with the call of 05F1, no wish 5, else 7, a positive high word 0,
    // else 1, a zero high word 2 more, then 4 when the delay ran out; 7 for the action; 0: the buy; 3: 2 and the leave (28);
    // 10: 2 + 2 and the buy; else 2 + 2 + jmp. The buy: 10 to the cash compare (jg; jl 1; cmp, jnc 2), short jmp; 6, full
    // jmp; 2, empty jmp; 33 with the calls of 0609:1B72, 1981, 21A7:0054 and 193E. pop bp, retf
    public static void OilShop(Dgroup d, IPurchaseOutput o)
    {
        int p = Pl(d);
        C(o, 7 + 2);
        if (d.U8(At(L.IsComputer + p)) == 1)
        {
            C(o, 3);
            if (!ComputerWantsOil(d, o.Cost))
            {
                C(o, 5);
                d.Set(At(P.Action + Pl(d)), (sbyte)3);
            }
            else
            {
                int delay = d.S32(At(P.MoveDelay + 4 * Pl(d)));
                short high = (short)(delay >> 16);
                C(o, 7 + (high > 0 ? 0 : 1 + (high == 0 ? 2 : 0)) + (delay <= 0 ? 4 : 0));
                if (delay <= 0) d.Set(At(P.Action + Pl(d)), (sbyte)0);
            }
        }
        C(o, 7);
        sbyte action = d.S8(At(P.Action + Pl(d)));
        switch (action)
        {
            case 3:
                C(o, 2);
                Leave(d, o);
                return;
            case 0:
            case 10:
                if (action == 10) C(o, 2 + 2);
                short price = d.S16(L.OilPrice);
                C(o, 10 + CompareCost(Cash(d), price, false));
                if (Cash(d) < price)
                {
                    C(o, 1);
                    return;
                }
                C(o, 6);
                if (d.S16(At(L.Oil + 2 * Pl(d))) >= P.MaxOil)
                {
                    C(o, 1);
                    return;
                }
                C(o, 2);
                if (d.S16(L.ShopOil) == 0)
                {
                    C(o, 1);
                    return;
                }
                C(o, 33);
                FieldCursor.TimeBar(d, 1, o, o.Cost);
                d.Set(L.ShopOil, Int16Math.S(d.S16(L.ShopOil) - 1));
                Emit(d, o, K.DrawShopOil, d.S16(L.ShopOil));
                SetCash(d, Cash(d) - d.S16(L.OilPrice));
                Sound(d, o, 0, 0x52);
                DrawCash(d, o);
                d.Set(At(P.MoveDelay + 4 * Pl(d)), 3);
                return;
            default:
                C(o, 2 + 2 + 1);
                return;
        }
    }

    /// <summary>Leaving a shop (action 3 in 04BA, 069F, 09F1): emblem with the rank, mode 0Ah, sound (0, 51h).</summary>
    // [ORIGINAL] 08CF:04BA instruction count from 0521: 28 with the calls of 0609:1879 and 21A7:0054 (the same in 069F at 0713 and 09F1
    // at 0A41)
    private static void Leave(Dgroup d, IPurchaseOutput o)
    {
        C(o, 28);
        OwnEmblem(d, o);
        d.Set(At(P.Mode + Pl(d)), P.Street);
        Sound(d, o, 0, 0x51);
    }

    /// <summary>
    /// 08CF:05F1: the computer DS:37AA wants oil – OIL CONSUMPTION on, oil below 28h, the shop not empty and cash / (100 below
    /// 10 units, else 10 · oil + 200) at least the oil price (32-bit LDIV).
    /// </summary>
    // [ORIGINAL] 08CF:05F1 instruction count: 11, no oil consumption 2; 2, full 2; 2, empty 2; 2, below 10 2, else 4; 21 with
    // LDIV 0000:4F89 to the compare (jl; jnz 1; cmp, jc 2), 2; 4 to the return
    public static bool ComputerWantsOil(Dgroup d, Phases.LogicCost? c = null)
    {
        short oil = d.S16(At(L.Oil + 2 * Pl(d)));
        c?.Charge(11 + 4);
        if (d.U8(L.OilConsumption) == 0)
        {
            c?.Charge(2);
            return false;
        }
        c?.Charge(2);
        if (oil >= P.MaxOil)
        {
            c?.Charge(2);
            return false;
        }
        c?.Charge(2);
        if (d.S16(L.ShopOil) == 0)
        {
            c?.Charge(2);
            return false;
        }
        short divisor = oil < 10 ? (short)100 : Int16Math.S(oil * 10 + 200);
        int quotient = LongMath.Div(Cash(d), divisor);
        if (c is not null) c.Charge(2 + (oil < 10 ? 2 : 4) + 21 + LongMath.DivCost(Cash(d), divisor) + CompareCost(quotient, d.S16(L.OilPrice), true) + 2);
        return quotient >= d.S16(L.OilPrice);
    }

    /// <summary>
    /// 08CF:069F: one frame of the player DS:37AA in the gem shop – a computer acts when DS:15B4 = 0 (08CF:0914: 1 sell, 2 buy,
    /// 3 cash, else leave); 0 buys a gem from the account, 1 sells one into it (08CF:0886, counted in DS:159C), fire sells one
    /// for cash (DS:4436 · DS:3CF0 / 100), 3 leaves.
    /// </summary>
    // [ORIGINAL] 08CF:069F instruction count: 9; a computer 2, at delay 0 3 with the call of 0914 and its choice: 1 2, 2 2 + 2,
    // 3 2 + 2 + 2, else 2 + 2 + 1 + 2, then 5; 8 for the action, above 10 jmp; else 2 for the table jump: 3 the leave (28); 1 3
    // with the call of 0813, no jmp, else 9 with the call of 0886; 0 the same with 084F; 10 5, no gem jmp, else 34 with
    // 178D, LXMUL, LDIV, 193E and 21A7:0054. 3 to the return
    public static void GemShop(Dgroup d, IPurchaseOutput o)
    {
        C(o, 9 + 3);
        if (d.U8(At(L.IsComputer + Pl(d))) == 1)
        {
            C(o, 2);
            if (d.S16(P.ComputerDelay) == 0)
            {
                C(o, 3);
                short choice = ComputerGemChoice(d, o.Cost);
                C(o, choice switch { 1 => 2, 2 => 2 + 2, 3 => 2 + 2 + 2, _ => 2 + 2 + 1 + 2 } + 5);
                short action = choice switch { 1 => 1, 2 => 0, 3 => 10, _ => 3 };
                d.Set(At(P.Action + Pl(d)), (sbyte)action);
            }
        }
        sbyte a = d.S8(At(P.Action + Pl(d)));
        C(o, 8 + ((ushort)a > 10 ? 1 : 2));
        switch (a)
        {
            case 3:
                Leave(d, o);
                return;
            case 1:
                C(o, 3);
                if (!CanSellGem(d, o.Cost))
                {
                    C(o, 1);
                    return;
                }
                C(o, 3);
                TradeGem(d, -1, o);
                C(o, 6);
                d.Set(At(P.GemDeals + Pl(d)), unchecked((byte)(d.U8(At(P.GemDeals + Pl(d))) + 1)));
                return;
            case 0:
                C(o, 3);
                if (!CanBuyGem(d, o.Cost))
                {
                    C(o, 1);
                    return;
                }
                C(o, 3);
                TradeGem(d, 1, o);
                C(o, 6);
                d.Set(At(P.GemDeals + Pl(d)), unchecked((byte)(d.U8(At(P.GemDeals + Pl(d))) + 1)));
                return;
            case 10:
                C(o, 5);
                if (d.U8(At(L.Gems + Pl(d))) == 0)
                {
                    C(o, 1);
                    return;
                }
                C(o, 3);
                ChangeGems(d, -1, o);
                if (o.Cost is { } c)
                {
                    int product = LongMath.Mul(d.S32(L.GemPriceFactor), d.S32(L.BaseUnit));
                    c.Charge(10 + LongMath.MulCost(d.S32(L.GemPriceFactor), d.S32(L.BaseUnit)) + 3 + LongMath.DivCost(product, 100) + 10 + 5 + 3);
                }
                SetCash(d, Cash(d) + GemValue(d));
                DrawCash(d, o);
                Sound(d, o, 0, 0x52);
                return;
        }
    }

    /// <summary>08CF:0813: a gem may go into the account – the player has one and account + DS:4436 stays at most 2000.</summary>
    // [ORIGINAL] 08CF:0813 instruction count: 12 to the sum's high word test (jg), 1 (jnz), equal high word 2; then 5 for the gems;
    // 2 for the result, 2 to the return
    public static bool CanSellGem(Dgroup d, Phases.LogicCost? c = null)
    {
        int sum = d.S16(At(L.GemCredit + 2 * Pl(d))) + d.S32(L.GemPriceFactor);
        short high = (short)(sum >> 16);
        bool fits = sum <= P.MaxGemCredit;
        c?.Charge(12 + (high > 0 ? 0 : 1 + (high == 0 ? 2 : 0)) + (fits ? 5 : 0) + 2 + 2);
        return fits && d.U8(At(L.Gems + Pl(d))) != 0;
    }

    /// <summary>08CF:084F: a gem may be bought from the account – fewer than ten gems and an account of at least DS:4436.</summary>
    // [ORIGINAL] 08CF:084F instruction count: 7, ten gems 2; else 8 to the account compare (jg; jl 1; cmp, jnc 2), 2; 2 to the
    // return
    public static bool CanBuyGem(Dgroup d, Phases.LogicCost? c = null)
    {
        if (d.U8(At(L.Gems + Pl(d))) == P.MaxGems)
        {
            c?.Charge(7 + 2 + 2);
            return false;
        }
        int credit = d.S16(At(L.GemCredit + 2 * Pl(d)));
        c?.Charge(7 + 8 + CompareCost(credit, d.S32(L.GemPriceFactor), false) + 2 + 2);
        return credit >= d.S32(L.GemPriceFactor);
    }

    /// <summary>
    /// 08CF:0886(direction): one gem bought (1) or sold (−1) against the account – gems (08CF:178D), account − direction ·
    /// DS:4436 (low word of the 32-bit product), account shown, sound (0, 2Bh) or (0, 2Ch); a human's input waits 64h.
    /// </summary>
    // [ORIGINAL] 08CF:0886 instruction count: 5 with the call of 178D, 11 with LXMUL 0000:4F4E, 16 with the call of 1859, 2;
    // 8 (direction 1) or 7 with the call of 21A7:0054; 5, a human 7; 2 to the return
    public static void TradeGem(Dgroup d, sbyte direction, IPurchaseOutput o)
    {
        if (o.Cost is { } c)
            c.Charge(5 + 11 + LongMath.MulCost(d.S32(L.GemPriceFactor), direction) + 16 + 2 + (direction == 1 ? 8 : 7) + 5
                     + (d.U8(At(L.IsComputer + Pl(d))) == 0 ? 7 : 0) + 2);
        ChangeGems(d, direction, o);
        short product = (short)LongMath.Mul(direction, d.S32(L.GemPriceFactor));
        int at = At(L.GemCredit + 2 * Pl(d));
        d.Set(at, Int16Math.S(d.S16(at) - product));
        DrawGemCredit(d, o);
        Sound(d, o, 0, direction == 1 ? (short)0x2B : (short)0x2C);
        if (d.U8(At(L.IsComputer + Pl(d))) == 0) d.Set(At(P.MoveDelay + 4 * Pl(d)), 0x64);
    }

    /// <summary>
    /// 08CF:0914: the computer's wish in the gem shop from the drift s = DS:4436 − (week + 100) (16 bit): none without GEM
    /// TRADING; for s &gt; 0 cash (3) with more than five gems and 75 − 5 · gems ≤ s, else sell (1) while its deals are fewer
    /// than (s − 10) / 4; for s &lt; 0 buy (2) while its deals are fewer than −(s + 10) / 4; else 0.
    /// </summary>
    // [ORIGINAL] 08CF:0914 instruction count: 11, without gem trading 2; 2; s > 0: 5, more than five gems 11, cash 2; 4 with
    // 0813 (push cs, near call), sold enough or not allowed 1 + 2, else 13 and 2 (sell) or 1 + 2; s ≤ 0: 2, s = 0 2; 4 with
    // 084F, no 2, else 14 and 2 (buy) or 2; 4 to the return
    public static short ComputerGemChoice(Dgroup d, Phases.LogicCost? c = null)
    {
        short s = Int16Math.S(d.S16(L.GemPriceFactor) - Int16Math.S(d.S16(L.Week) + 100));
        c?.Charge(11 + 4);
        if (d.U8(L.GemTrading) == 0)
        {
            c?.Charge(2);
            return 0;
        }
        c?.Charge(2);
        int p = Pl(d);
        if (s > 0)
        {
            c?.Charge(5);
            sbyte gems = d.S8(At(L.Gems + p));
            if (gems > 5)
            {
                c?.Charge(11);
                if (Int16Math.S(0x4B - Int16Math.S(gems * 5)) <= s)
                {
                    c?.Charge(2);
                    return 3;
                }
            }
            c?.Charge(4);
            if (CanSellGem(d, c))
            {
                c?.Charge(13);
                if (d.S8(At(P.GemDeals + Pl(d))) < Int16Math.Div(Int16Math.S(s - 10), 4))
                {
                    c?.Charge(2);
                    return 1;
                }
            }
            c?.Charge(1 + 2);
            return 0;
        }
        c?.Charge(2);
        if (s == 0)
        {
            c?.Charge(2);
            return 0;
        }
        c?.Charge(4);
        if (CanBuyGem(d, c))
        {
            c?.Charge(14);
            if (d.S8(At(P.GemDeals + Pl(d))) < Int16Math.Div(Int16Math.S(-Int16Math.S(s + 10)), 4))
            {
                c?.Charge(2);
                return 2;
            }
        }
        c?.Charge(2);
        return 0;
    }

    /// <summary>
    /// 08CF:09F1: one frame of the player DS:37AA in the rocket shop – a computer chooses when DS:15B4 = 0 (fire if 08CF:0AF0,
    /// else leave); fire buys a rocket (cash at least DS:48A0, fewer than ten), 3 leaves.
    /// </summary>
    // [ORIGINAL] 08CF:09F1 instruction count: 7; a computer 2, at delay 0 3 with the call of 0AF0 and 5 (buy) or 4 (leave); 7
    // for the action: 3 the leave (28); 10 2, 10 to the cash compare (jg; jl 1; cmp, jnc 2), short jmp; 6, ten rockets jmp;
    // 26 with the calls of 0609:1978, 193E and 21A7:0054; else 2 + jmp. pop bp, retf
    public static void RocketShop(Dgroup d, IPurchaseOutput o)
    {
        C(o, 7 + 2);
        if (d.U8(At(L.IsComputer + Pl(d))) == 1)
        {
            C(o, 2);
            if (d.S16(P.ComputerDelay) == 0)
            {
                C(o, 3);
                bool wants = ComputerWantsRocket(d, o.Cost);
                C(o, wants ? 5 : 4);
                d.Set(At(P.Action + Pl(d)), wants ? (sbyte)10 : (sbyte)3);
            }
        }
        C(o, 7);
        switch (d.S8(At(P.Action + Pl(d))))
        {
            case 3:
                Leave(d, o);
                return;
            case 10:
                C(o, 2 + 10 + CompareCost(Cash(d), d.S16(L.RocketPrice), false));
                if (Cash(d) < d.S16(L.RocketPrice))
                {
                    C(o, 1);
                    return;
                }
                C(o, 6);
                int at = At(L.Rockets + 2 * Pl(d));
                if (d.S16(at) == P.MaxRockets)
                {
                    C(o, 1);
                    return;
                }
                C(o, 26);
                d.Set(at, Int16Math.S(d.S16(at) + 1));
                DrawRockets(d, o);
                SetCash(d, Cash(d) - d.S16(L.RocketPrice));
                DrawCash(d, o);
                Sound(d, o, 0, 0x52);
                return;
            default:
                C(o, 2 + 1);
                return;
        }
    }

    /// <summary>
    /// 08CF:0AF0: the computer DS:37AA wants a rocket – fewer rockets than it still needs (DS:3046) and the price at most a
    /// share of its cash (32-bit compare with sign; the original: without): cash / 10 for rank ≥ 2, else cash / 30, when Fat Mike's flag DS:4BC2 is 1
    /// or rockets + rocket bases &lt; 3; otherwise cash / 50.
    /// </summary>
    // [ORIGINAL] 08CF:0AF0 instruction count: 16, enough rockets 2; 5, without Fat Mike's flag 17; the rank test 5 and 15 + jmp
    // (/10) or 14 + 1 (/30), else 14 (/50), each with LDIV 0000:4F89; 4 to the unsigned compare (jc; ja 1; cmp, jna 2), 2; 3 to
    // the return
    public static bool ComputerWantsRocket(Dgroup d, Phases.LogicCost? c = null)
    {
        int p = Pl(d);
        short rockets = d.S16(At(L.Rockets + 2 * p));
        c?.Charge(16 + 3);
        if (rockets >= d.S16(At(P.RocketShortfall + 2 * p)))
        {
            c?.Charge(2);
            return false;
        }
        int limit;
        c?.Charge(5);
        bool flag = d.U8(At(L.FatMikeFlag + p)) == 1;
        if (!flag) c?.Charge(17);
        if (flag || Int16Math.S(rockets + d.S8(At(L.FieldsByKind + 4 * p + 3))) < 3)
        {
            int divisor = d.U8(At(L.Rank + p)) >= 2 ? 10 : 30;
            if (c is not null) c.Charge(5 + (divisor == 10 ? 15 + 1 : 14 + 1) + LongMath.DivCost(Cash(d), divisor));
            limit = LongMath.Div(Cash(d), divisor);
        }
        else
        {
            if (c is not null) c.Charge(14 + LongMath.DivCost(Cash(d), 50));
            limit = LongMath.Div(Cash(d), 50);
        }
        // [APPROX] 08CF:0AF0 – korrigierter Fehler des Originals, Nutzer 31.12.2026 (#541): the original compares without
        // sign, so a computer in debt found every price low enough.
        int price = d.S16(L.RocketPrice);
        int ph = price >> 16, lh = limit >> 16;
        c?.Charge(4 + (ph < lh ? 0 : 1 + (ph == lh ? 2 : 0)) + 2);
        return price <= limit;
    }

    /// <summary>
    /// 08CF:0CD5: one frame of the player DS:37AA at the lotto – with four numbers it leaves; a computer picks when DS:15B4 =
    /// 0 (preset DS:08ED[k] or random(1); 1 → number 1, else number 2; leaves if it may not play); anybody leaves while the
    /// draw does not wait. Action 0 picks number 2, 1 picks number 1 (08CF:0E53), 3 leaves (ticket cleared).
    /// </summary>
    // [ORIGINAL] 08CF:0CD5 instruction count: 11, more than three picks 4; 5, a computer 2, at delay 0 5, preset 6, else 5 with
    // random(1); 2 and 2 (one) or 1; 9 with the call of 0DEF, not allowed 4; 2, draw not waiting 4; 7 for the action: 0 5 with
    // the call of 0E53, 1 2 + 5, 3 2 + 2 + 29 with the calls of 16F5, 0609:1879 and 21A7:0054, else 2 + 2 + jmp; 3 to the return
    public static void Lotto(Dgroup d, OriginalRandom random, IPurchaseOutput o)
    {
        sbyte picks = d.S8(At(P.Picks + Pl(d)));
        C(o, 11 + 5 + 3);
        if (picks > 3)
        {
            C(o, 4);
            d.Set(At(P.Action + Pl(d)), (sbyte)3);
        }
        if (d.U8(At(L.IsComputer + Pl(d))) == 1)
        {
            C(o, 2);
            if (d.S16(P.ComputerDelay) == 0)
            {
                C(o, 5);
                byte preset = d.U8(At(P.Preset + picks));
                byte pick;
                if (preset != 0xFF)
                {
                    C(o, 6);
                    pick = preset;
                }
                else
                {
                    C(o, 3);
                    pick = unchecked((byte)Rand(random, o, 1));
                    C(o, 2);
                }
                C(o, 2 + (pick == 1 ? 2 : 1) + 9);
                d.Set(At(P.Action + Pl(d)), pick == 1 ? (byte)1 : (byte)0);
                if (!CanPlayLotto(d, o.Cost))
                {
                    C(o, 4);
                    d.Set(At(P.Action + Pl(d)), (sbyte)3);
                }
            }
        }
        C(o, 2);
        if (d.S8(P.DrawState) != P.DrawWaiting)
        {
            C(o, 4);
            d.Set(At(P.Action + Pl(d)), (sbyte)3);
        }
        C(o, 7);
        switch (d.S8(At(P.Action + Pl(d))))
        {
            case 0:
                C(o, 5);
                Pick(d, 2, o);
                return;
            case 1:
                C(o, 2 + 5);
                Pick(d, 1, o);
                return;
            case 3:
                C(o, 2 + 2 + 29);
                ClearTicket(d, o);
                OwnEmblem(d, o);
                d.Set(At(P.Mode + Pl(d)), P.Street);
                Sound(d, o, 0, 0x51);
                return;
            default:
                C(o, 2 + 2 + 1);
                return;
        }
    }

    /// <summary>
    /// 08CF:0DEF: the player DS:37AA may play – cash at least the ticket price DS:40CC and, unless DS:08EE is preset, cash / 5
    /// at least the price too.
    /// </summary>
    // [ORIGINAL] 08CF:0DEF instruction count: 12 to the cash compare (jl; jnz 1; cmp, jc 2), 2; 2, preset 2; 20 with LDIV
    // 0000:4F89 to the compare (jl; jnz 1; cmp, jc 2); 2 for the result, 2 to the return
    public static bool CanPlayLotto(Dgroup d, Phases.LogicCost? c = null)
    {
        short price = d.S16(L.LottoPrice);
        c?.Charge(12 + CompareCost(Cash(d), price, true) + 2 + 2);
        if (Cash(d) < price) return false;
        c?.Charge(2);
        if (d.U8(P.Preset + 1) != 0xFF) return true;
        int quotient = LongMath.Div(Cash(d), 5);
        if (c is not null) c.Charge(20 + LongMath.DivCost(Cash(d), 5) + CompareCost(quotient, price, true));
        return quotient >= price;
    }

    /// <summary>
    /// 08CF:0E53(number): with cash of at least the ticket price the next number of the ticket is the given one (drawn, sound
    /// (0, 2Dh) for 1, (0, 2Eh) else; a human's input waits 12Ch); after the fourth the ticket price is paid, the emblem drawn
    /// and the player is back in the street.
    /// </summary>
    // [ORIGINAL] 08CF:0E53 instruction count: 19 to the cash compare (jg; jl 1; cmp, jnc 2), short jmp; 14 with the call of
    // 16B4, 8 (one) or 7 with the call of 21A7:0054, 5, a human 7, 13; the fourth 31 with the call of 0609:1879; 3 to the
    // return
    public static void Pick(Dgroup d, short number, IPurchaseOutput o)
    {
        short slot = d.S8(At(P.Picks + Pl(d)));
        C(o, 19 + CompareCost(Cash(d), d.S16(L.LottoPrice), false) + 3);
        if (Cash(d) < d.S16(L.LottoPrice))
        {
            C(o, 1);
            return;
        }
        C(o, 14 + (number == 1 ? 8 : 7) + 5 + (d.U8(At(L.IsComputer + Pl(d))) == 0 ? 7 : 0) + 13);
        d.Set(At(P.Tickets + 4 * Pl(d) + slot), unchecked((byte)number));
        DrawTicket(d, o, slot, number);
        Sound(d, o, 0, number == 1 ? (short)0x2D : (short)0x2E);
        if (d.U8(At(L.IsComputer + Pl(d))) == 0) d.Set(At(P.MoveDelay + 4 * Pl(d)), 0x12C);
        sbyte picks = unchecked((sbyte)(d.S8(At(P.Picks + Pl(d))) + 1));
        d.Set(At(P.Picks + Pl(d)), picks);
        if (picks <= 3) return;
        C(o, 31);
        SetCash(d, Cash(d) - d.S16(L.LottoPrice));
        OwnEmblem(d, o);
        d.Set(At(P.Mode + Pl(d)), P.Street);
    }

    /// <summary>
    /// 08CF:0F4D: the draw, once per frame. While it waits the time to the next ball (DS:3780 − DS:159A) is shown when it
    /// changes. When the countdown reaches DS:159A the next ball (preset DS:08ED[k] once, else random(1) + 1) is drawn; after
    /// the fourth every player with four numbers counts its matches and gets the prize DS:34A2 for four, the ranks are
    /// computed (0825:06CB) and the next draw follows two steps later; after that a new draw is prepared (08CF:161F).
    /// </summary>
    // [ORIGINAL] 08CF:0F4D instruction count: 5, waiting 4, a new time 20; 3, the next ball not due jmp, closed 2 + jmp; 5, past
    // the fourth jmp and 3 with the call of 161F, per player the test 2 and 6 with the call of 16F5, the last test 2; else 5,
    // preset 15, else 11 with random(1); 29 and 8 (ball 1) or 7 with the call of 21A7:0054; 5, not the fourth jmp + jmp; else 2,
    // per player the test 2, jmp 1, 9, fewer than four picks jmp, else 2, per slot the test 2 and 8 (4 more for a match) and
    // 1, the last test 2, 5, four matches 16 and in a shop 2 with the call of 193E, in the street 12 with 0609:1879; inc; the
    // last test 2, 5 with the call of 0825:06CB, jmp; 3 to the return
    public static void Draw(Dgroup d, OriginalRandom random, IPurchaseOutput o)
    {
        C(o, 5 + 3);
        if (d.S8(P.DrawState) == P.DrawWaiting)
        {
            C(o, 4);
            short time = Int16Math.S(d.S16(P.Remaining) - d.S16(P.NextBall));
            if (time != d.S16(P.ShownTime))
            {
                C(o, 20);
                d.Set(P.ShownTime, time);
                Emit(d, o, K.Number, Int16Math.S(d.S16(P.LottoX) + 0x29), 0x72, time, (short)(time < 0 ? -1 : 0), 1, 0x0E, 5);
            }
        }
        C(o, 3);
        if (d.S16(P.Remaining) > d.S16(P.NextBall))
        {
            C(o, 1);
            return;
        }
        C(o, 2);
        if (d.S8(P.DrawState) == P.DrawClosed)
        {
            C(o, 1);
            return;
        }
        C(o, 5);
        sbyte k = unchecked((sbyte)(d.S8(P.DrawState) + 1));
        d.Set(P.DrawState, k);
        if (k > 3)
        {
            C(o, 1 + 3);
            NewDraw(d, o);
            for (d.Set(P.Player, (sbyte)0); d.S8(P.Player) < 4; d.Set(P.Player, unchecked((sbyte)(d.S8(P.Player) + 1))))
            {
                C(o, 2 + 6);
                ClearTicket(d, o);
                d.Set(At(P.Picks + Pl(d)), (byte)0);
            }
            C(o, 2);
            return;
        }
        C(o, 5);
        byte preset = d.U8(At(P.Preset + k));
        byte ball;
        if (preset != 0xFF)
        {
            C(o, 15);
            ball = preset;
            d.Set(At(P.Preset + k), (byte)0xFF);
        }
        else
        {
            C(o, 3);
            ball = unchecked((byte)(Rand(random, o, 1) + 1));
            C(o, 8);
        }
        d.Set(At(P.Balls + k), ball);
        C(o, 29 + (ball == 1 ? 8 : 7) + 5);
        Emit(d, o, K.Blit, 0xA0, Int16Math.S((sbyte)ball * 0x16), 0x20, 0x16, Int16Math.S((k << 5) + 0x20), 0xA8);
        Sound(d, o, 1, ball == 1 ? (short)0x2F : (short)0x30);
        d.Set(P.NextBall, Int16Math.S(d.S16(P.Remaining) - 1));
        if (k != 3)
        {
            C(o, 1 + 1);
            return;
        }
        C(o, 2);
        for (d.Set(P.Player, (sbyte)0); d.S8(P.Player) < 4; d.Set(P.Player, unchecked((sbyte)(d.S8(P.Player) + 1))))
        {
            C(o, 2 + 1 + 9 + 1);
            int p = Pl(d);
            d.Set(At(P.Matches + p), (byte)0);
            if (d.S8(At(P.Picks + p)) <= 3)
            {
                C(o, 1);
                continue;
            }
            C(o, 2 + 2 + 5);
            for (int slot = 0; slot <= 3; slot++)
            {
                C(o, 8 + 1 + 2);
                if (d.U8(At(P.Tickets + 4 * p + slot)) == d.U8(P.Balls + slot))
                {
                    C(o, 4);
                    d.Set(At(P.Matches + p), unchecked((byte)(d.U8(At(P.Matches + p)) + 1)));
                }
            }
            if (d.U8(At(P.Matches + p)) != 4) continue;
            C(o, 16);
            SetCash(d, Cash(d) + d.S16(L.LottoPrize));
            if (d.U8(At(P.Mode + p)) != P.Street)
            {
                C(o, 2);
                DrawCash(d, o);
            }
            else
            {
                C(o, 12);
                Emblem(d, o, 0);
            }
        }
        C(o, 2 + 5 + 1);
        Ranking.Apply(d, o.Cost);
        d.Set(P.BlinkStep, (byte)0);
        d.Set(P.NextBall, Int16Math.S(d.S16(P.Remaining) - 2));
    }

    /// <summary>
    /// 08CF:115C: every second call (DS:00EA) the winners' tickets blink – step 0 … 3 clears a number, step 4 … 7 shows the
    /// ball of that slot again (read as DS:15A3[step]).
    /// </summary>
    // [ORIGINAL] 08CF:115C instruction count: 7; at 0 2 and per player the test 2, 5, no winner jmp; 2 and 9 or 13 with the call
    // of 16B4; inc; the last test 2, 5, at 8 1, 1; pop bp, retf
    public static void Blink(Dgroup d, IPurchaseOutput o)
    {
        C(o, 7 + 2);
        short timer = Int16Math.S(d.S16(P.BlinkTimer) - 1);
        d.Set(P.BlinkTimer, timer);
        if (timer != 0) return;
        C(o, 2);
        for (d.Set(P.Player, (sbyte)0); d.S8(P.Player) < 4; d.Set(P.Player, unchecked((sbyte)(d.S8(P.Player) + 1))))
        {
            C(o, 2 + 5 + 1);
            if (d.U8(At(P.Matches + Pl(d))) != 4)
            {
                C(o, 1);
                continue;
            }
            sbyte step = d.S8(P.BlinkStep);
            C(o, 2 + (step <= 3 ? 9 : 13));
            if (step <= 3) DrawTicket(d, o, step, 0);
            else DrawTicket(d, o, Int16Math.S(step - 4), d.S8(At(P.Matches + step)));
        }
        byte next = unchecked((byte)(d.U8(P.BlinkStep) + 1));
        C(o, 2 + 5 + (next == 8 ? 1 : 0) + 1);
        d.Set(P.BlinkStep, next == 8 ? (byte)0 : next);
        d.Set(P.BlinkTimer, (short)2);
    }

    /// <summary>
    /// 08CF:161F: a new draw – balls cleared, the next ball at DS:3780 − 5; below 5 the draw is closed (DS:15A2 = F6h, the
    /// string DS:0136 instead of the prize), else it waits (FFh) with the prize DS:34A2 shown.
    /// </summary>
    // [ORIGINAL] 08CF:161F
    // Drawn in part 3 (scene): 08CF:1688 – 0A96:0267(A0h, 0, 20h, 16h, 20h, A8h, 80h, 16h); drawing only
    // [ORIGINAL] 08CF:161F instruction count: 8 with the call of 1688, 16 (closed) or 18 with the call of 0A96:0525/05FB, 2
    public static void NewDraw(Dgroup d, IPurchaseOutput o)
    {
        C(o, 8 + (Int16Math.S(d.S16(P.Remaining) - 5) < 5 ? 16 : 18) + 2);
        Emit(d, o, K.ClearBalls);
        short next = Int16Math.S(d.S16(P.Remaining) - 5);
        d.Set(P.NextBall, next);
        short x = d.S16(P.LottoX);
        if (next < 5)
        {
            Emit(d, o, K.Text, Int16Math.S(x + 0x16), 0x67, P.NoDrawText, DataSegment, 8, 5);
            d.Set(P.DrawState, P.DrawClosed);
        }
        else
        {
            short prize = d.S16(L.LottoPrize);
            Emit(d, o, K.Money, Int16Math.S(x + 0x15), 0x67, prize, (short)(prize < 0 ? -1 : 0), 4, 1, 5);
            d.Set(P.DrawState, P.DrawWaiting);
        }
    }

    /// <summary>
    /// 08CF:1348: the street – background, frame, the border 0609:13C5 (its random draws), shelves, the decoration of 2 × 8
    /// places (random(1) = 0 puts ball random(2) there), the shops, the gem factor, the clock, a new draw and the price line
    /// (08CF:1543) for lotto, oil, rockets and gems; then the list runs and the page is shown.
    /// </summary>
    // [ORIGINAL] 08CF:1348
    // Drawn in part 3 (scene): 08CF:15F5, 08CF:15C6 – 0A96:0030 from the atlas; drawing only
    // [ORIGINAL] 08CF:1348 instruction count (without its last four, pop di, pop si, pop bp, retf, which Purchase.Run charges
    // after the page is shown): 5 with the call of 0A96:001B, 1 with 0609:1ED9 (22), 9 with 0609:1256 (184), add, 9 with
    // 0609:13C5, add, 17 with 0A96:0267, add, xor, jmp; the row test 2, per row 2 and the place test 2, per place 6 with
    // random(1), when 0 17 with random(2) and 15F5, inc and the test 3, inc and the test 3; 8 with the call of 15C6, oil 7 with
    // 15C6 and 1981; 8 with 15C6, gems 21 with 15C6 and 0A96:057A; 5 with the calls of 18B5 and 161F, oil 3, 2, gems 3; 12
    // with 1543, oil 10 with 1543, 12 with 1543, gems 20 with LXMUL, LDIV and 1543; 4 with the calls of 0A96:06A8 and 0C3F
    public static void Setup(Dgroup d, OriginalRandom random, IPurchaseOutput o)
    {
        C(o, 5 + 1 + Week.ReportCost.Background + 9 + Week.ReportCost.Border + 1 + 9);
        Emit(d, o, K.ClearList);
        Emit(d, o, K.DrawBackground);
        Emit(d, o, K.DrawFrame, 0, 0, 0x140, 0x4C);
        Planting.Border(0x20, 0x50, 0x100, 0x6E, random, o, o.Cost);
        C(o, 1 + 17 + 3 + 2);
        Emit(d, o, K.Tiles, 0xA0, 0x42, 0x20, 0x16, 0x20, 0x50, 0x100, 0x6E);
        for (short row = 0; row <= 1; row++)
        {
            C(o, 2 + 2);
            for (short place = 0; place <= 7; place++)
            {
                C(o, 6 + 3);
                if (Rand(random, o, 1) != 0) continue;
                C(o, 3);
                short ball = Rand(random, o, 2);
                C(o, 14);
                Emit(d, o, K.DrawDecoration, Int16Math.S((place << 5) + 0x20), Int16Math.S(row * 0x16 + 0x92), ball);
            }
            C(o, 3);
        }
        C(o, 8);
        Emit(d, o, K.DrawShop, 0, d.S16(P.LottoX));
        if (d.U8(L.OilConsumption) == 1)
        {
            C(o, 7);
            Emit(d, o, K.DrawShop, 1, d.S16(P.OilX));
            Emit(d, o, K.DrawShopOil, d.S16(L.ShopOil));
        }
        C(o, 8);
        Emit(d, o, K.DrawShop, 2, d.S16(P.RocketX));
        if (d.U8(L.GemTrading) == 1)
        {
            C(o, 21);
            Emit(d, o, K.DrawShop, 3, d.S16(P.GemX));
            Emit(d, o, K.Number, Int16Math.S(d.S16(P.GemX) + 0x14), 0x6A, d.S16(L.GemPriceFactor), d.S16(L.GemPriceFactor + 2), 3,
                2, 0x0C);
        }
        C(o, 5 + (d.U8(L.OilConsumption) == 1 ? 3 : 0) + 2 + (d.U8(L.GemTrading) == 1 ? 3 : 0));
        Emit(d, o, K.DrawClock, d.S16(P.Remaining));
        NewDraw(d, o);
        d.Set(P.TextX, (short)0x58);
        if (d.U8(L.OilConsumption) == 1) d.Set(P.TextX, Int16Math.S(d.S16(P.TextX) - 0x1D));
        if (d.U8(L.GemTrading) == 1) d.Set(P.TextX, Int16Math.S(d.S16(P.TextX) - 0x2C));
        C(o, 12);
        PriceLine(d, o, P.TextLottoPrice, d.S16(L.LottoPrice), 3);
        if (d.U8(L.OilConsumption) == 1)
        {
            C(o, 10);
            PriceLine(d, o, P.TextOil, d.S16(L.OilPrice), 3);
        }
        C(o, 12);
        PriceLine(d, o, P.TextRockets, d.S16(L.RocketPrice), 3);
        if (d.U8(L.GemTrading) == 1)
        {
            if (o.Cost is { } c)
            {
                int product = LongMath.Mul(d.S32(L.GemPriceFactor), d.S32(L.BaseUnit));
                c.Charge(20 + LongMath.MulCost(d.S32(L.GemPriceFactor), d.S32(L.BaseUnit)) + LongMath.DivCost(product, 100));
            }
            PriceLine(d, o, P.TextGems, GemValue(d), 4);
        }
        C(o, 4);
        Emit(d, o, K.RunList);
        Emit(d, o, K.ShowPage, d.S16(P.DrawPage));
    }

    /// <summary>
    /// 08CF:1543(text, value, digits): text k at DS:15B6, the x advanced by 6 per character (strlen 0000:42E5), the value with
    /// the digits after it, then the x advanced by 6 · (digits + 1) + 0Bh.
    /// </summary>
    // [ORIGINAL] 08CF:1543
    // [ORIGINAL] 08CF:1543 instruction count: 52 with the calls of 0A69:004D, strlen 0000:42E5 (Field.TypewriterCost.Strlen)
    // and 0A69:0164
    // [APPROX] 08CF:1543 – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): the original keeps the given digits
    // (a rocket for $1,234 cost $123 on the sign); the line has room for more, what follows moves on by them.
    public static void PriceLine(Dgroup d, IPurchaseOutput o, int text, int value, short digits)
    {
        digits = NumberFields.Digits(value, digits);
        int at = P.TextTable + 4 * text;
        short offset = d.S16(at), segment = d.S16(at + 2);
        C(o, 52 + TypewriterCost.Strlen(unchecked((ushort)segment)));
        Emit(d, o, K.PriceText, d.S16(P.TextX), 0x45, offset, segment, 9, 0x0B, -1, 1);
        ushort length = IncidentText.Length(o.Texts, (ushort)offset, (ushort)segment);
        d.Set(P.TextX, Int16Math.S(Int16Math.S(length * 6) + d.S16(P.TextX)));
        Emit(d, o, K.PriceNumber, d.S16(P.TextX), 0x45, (short)value, (short)(value >> 16), digits, 9, 0x0B, -1, 1);
        d.Set(P.TextX, Int16Math.S(Int16Math.S(Int16Math.S(digits + 1) * 6) + d.S16(P.TextX) + 0x0B));
    }

    /// <summary>
    /// 08CF:178D(direction): gems of the player DS:37AA + direction (8 bit); one gem drawn for +1 (slot gems − 1), the slot of
    /// the new count cleared otherwise (five per row, 8 pixels apart).
    /// </summary>
    // [ORIGINAL] 08CF:178D
    // [ORIGINAL] 08CF:178D instruction count: 9, 46 (one more, with 0A96:0030) or 41 (one less, with 0A96:04D7), 2
    public static void ChangeGems(Dgroup d, sbyte direction, IPurchaseOutput o)
    {
        C(o, 9 + (direction == 1 ? 46 : 41) + 2);
        int at = At(L.Gems + Pl(d));
        d.Set(at, unchecked((byte)(d.U8(at) + (byte)direction)));
        short gems = d.S8(At(L.Gems + Pl(d)));
        if (direction == 1)
        {
            short slot = Int16Math.S(gems - 1);
            Emit(d, o, K.Blit, 0x109, 0xC6, 7, 7, GemX(d, slot), GemY(slot));
        }
        else Emit(d, o, K.FillRect, GemX(d, gems), GemY(gems), 7, 7, 5);
    }

    private static short GemX(Dgroup d, short slot) => Int16Math.S((Pl(d) << 6) + (Int16Math.Mod(slot, 5) << 3) + 0x26);

    private static short GemY(short slot) => Int16Math.S((Int16Math.Div(slot, 5) << 3) + 0x14);

    /// <summary>08CF:172A – the gems of the player DS:37AA, one 7 × 7 picture per gem.</summary>
    // Drawn in part 3 (scene): 08CF:172A – 0A96:0030(109h, C6h, 7, 7, x, y) per gem; drawing only
    private static void DrawGems(Dgroup d, IPurchaseOutput o) => Emit(d, o, K.DrawGems, (short)Pl(d), d.S8(At(L.Gems + Pl(d))));

    /// <summary>08CF:1859 – the gem account of the player DS:37AA.</summary>
    // Drawn in part 3 (scene): 08CF:1859 – 0A96:0525(p·40h + 26h, 2Ah, DS:013C, 0Dh, 5), 0A96:057A(p·40h + 34h, 2Ah, account, 4, 0, 5)
    private static void DrawGemCredit(Dgroup d, IPurchaseOutput o) =>
        Emit(d, o, K.DrawGemCredit, (short)Pl(d), d.S16(At(L.GemCredit + 2 * Pl(d))));

    /// <summary>0609:1978 – the rockets of the player DS:37AA.</summary>
    private static void DrawRockets(Dgroup d, IPurchaseOutput o) =>
        Emit(d, o, K.DrawRockets, (short)Pl(d), d.S16(At(L.Rockets + 2 * Pl(d))));
}
