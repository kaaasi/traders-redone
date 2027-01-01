using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Rules;
using Traders.Core.State;
using Traders.Core.Week;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Core.Events;

/// <summary>DS offsets of the week incidents 17CB:0005 (docs/routines/17CB_0005_wochenereignisse.md, DATENLAYOUT.md).</summary>
public static class IncidentLayout
{
    /// <summary>sbyte[5] – per amount class: line of the amount within the gain text (17CB:02BD).</summary>
    public const int GainNumberLine = 0x09AA;

    /// <summary>sbyte[5] – per amount class: first text index (table DS:37CC) of the gain text.</summary>
    public const int GainText = 0x09AF;

    /// <summary>sbyte[5] – per amount class: number of lines of the gain text.</summary>
    public const int GainLines = 0x09B4;

    /// <summary>sbyte[5] – per amount class: line of the amount within the loss text (17CB:039D).</summary>
    public const int LossNumberLine = 0x09B9;

    /// <summary>sbyte[5] – per amount class: first text index of the loss text.</summary>
    public const int LossText = 0x09BE;

    /// <summary>sbyte[5] – per amount class: number of lines of the loss text.</summary>
    public const int LossLines = 0x09C3;

    /// <summary>Text index of the field takeover (17CB:04D7: far pointer DS:3940 = DS:37CC + 4·5Dh), seven lines.</summary>
    public const int TakeoverText = (0x3940 - MenuLayout.TextPointers) / 4;

    /// <summary>Text index of the harvest loss of kind 0 (17CB:0736: DS:395C + 10h·kind), four lines per kind.</summary>
    public const int BlightText = (0x395C - MenuLayout.TextPointers) / 4;

    /// <summary>word – argument of the page copy 0A96:0C3F in the window 17CB:0986.</summary>
    public const int PageCopyArgument = 0x082E;

    /// <summary>DS offset of the palette the window loads with 21FD:026C.</summary>
    public const int Palette = 0x00A8;

    /// <summary>byte – DS:0140, the one-character string of the typewriter 0A69:01AD (DS:0141 holds 0).</summary>
    public const int TypewriterChar = 0x0140;

    /// <summary>Retraces the typewriter waits after every character (last argument of 0A69:0288 in 17CB:09E0).</summary>
    public const short TypewriterWait = 5;
}

/// <summary>
/// The week incidents 17CB:0005 (call 9 of the week loop) as a coroutine of the core: ranking 0825:06CB, then the field takeover
/// 17CB:04D7, the money incident 17CB:001E (gain 02BD or loss 039D) and the harvest loss 17CB:0736, each with its window
/// 17CB:0986 and the wait loop 21FD:0004(0) when it happens. Bookings, field changes and every random() draw are done here;
/// the drawing is reported as <see cref="IncidentEvent"/>s. Wherever the original waits (fades, 21FD:0185, page flips, wait
/// loop) the coroutine yields a <see cref="MenuWait"/> and continues in the next frame.
/// </summary>
// [ORIGINAL] 17CB:0005
public sealed class WeekIncidents
{
    private readonly Dgroup _d;
    private readonly OriginalRandom _random;
    private readonly ITextMemory _texts;
    private readonly List<IncidentEvent> _events = [];
    private WaitLoop? _waitLoop;
    private long _frame;

    /// <param name="state">The core's data segment.</param>
    /// <param name="random">random() 21FD:01BA.</param>
    /// <param name="texts">Memory behind the text pointers DS:37CC (read by the typewriter, written by 2295:0001).</param>
    /// <summary>
    /// Receiver of the computing time (#429): the own instructions of 17CB and of the routines it calls that the output does
    /// not charge (0825:06CB, 22A3:0750, 0609:10D2, 1ED9, 1256, 1879, random, LXMUL/LDIV, 21FD:026C, 05DB, 060D, 0245, the
    /// typewriter 0A69:0288, the sound calls, the wait loop 21FD:0004(0)); null charges nothing.
    /// </summary>
    public LogicCost? Cost { get; init; }

    public WeekIncidents(Dgroup state, OriginalRandom random, ITextMemory texts)
    {
        _d = state;
        _random = random;
        _texts = texts;
    }

    /// <summary>Frame stamped on new events (set by the driver).</summary>
    public long Frame
    {
        get => _frame;
        set
        {
            _frame = value;
            if (_waitLoop is not null) _waitLoop.Frame = value;
        }
    }

    /// <summary>True when a wait loop ended through the abort key DS:3D55 (17CB ignores it; the week loop reads the key).</summary>
    public bool Aborted { get; private set; }

    public IReadOnlyList<IncidentEvent> Events
    {
        get
        {
            Merge();
            return _events;
        }
    }

    public List<IncidentEvent> DrainEvents()
    {
        Merge();
        var list = new List<IncidentEvent>(_events);
        _events.Clear();
        return list;
    }

    /// <summary>All random() calls of 17CB itself with frame and argument (the wait loop keeps its own list).</summary>
    public List<(long Frame, short Argument)> RandomCalls { get; } = [];

    /// <summary>The random() calls of the wait loops, in order (21FD:0004 draws only in mode 4, so normally none).</summary>
    public List<(long Frame, short Argument)> WaitLoopRandomCalls { get; } = [];

    /// <summary>[ORIGINAL] 17CB:0005 – ranking, takeover, money incident, harvest loss.</summary>
    // [ORIGINAL] 17CB:0005 instruction count: push, mov, call 0825:06CB (3); the calls of 04D7, 001E, 0736 (1 each); pop, retf
    public IEnumerable<MenuWait> Run()
    {
        C(3);
        Ranking.Apply(_d, Cost); // 0825:06CB
        C(1);
        foreach (var w in Takeover()) yield return w;
        C(1);
        foreach (var w in Money()) yield return w;
        C(1);
        foreach (var w in Blight()) yield return w;
        C(2);
    }

    private void C(long n) => Cost?.Charge(n);

    private int Player => _d.S8(L.ActivePlayer);

    private int Wealth(int p) => _d.S32(Int16Math.U(L.CurrentWealth + 4 * p));

    private byte RankUnique(int p) => _d.U8(Int16Math.U(L.RankUnique + p));

    private byte Rank(int p) => _d.U8(Int16Math.U(L.Rank + p));

    /// <summary>
    /// [ORIGINAL] 17CB:001E – money incident for a random player p = random(3) (DS:37AA). With RankUnique ≥ 2 (behind) it is a
    /// gain of 3/4 of the gap to the player one rank ahead (only with random(9) = 0 if twice p's wealth exceeds his); otherwise
    /// a loss against the player one rank behind (random(rank·5 + 8) = 0 needed if twice his wealth exceeds p's): 3/4 of the
    /// gap for rank 0, else a third, above 3EDh replaced by 3EDh − random(100), at most half the cash. Computers with
    /// DS:2E8E ≥ 3 lose nothing. Only a positive amount opens the window.
    /// </summary>
    // [ORIGINAL] 17CB:001E instruction count: 7 with the call of random(3), 7 to the rank test; gain: 1 + the neighbour; 44
    // with LXMUL and LDIV; the wealth test 0 (high word below), 1 (above) or 3 (equal); random(9) 3 + 3; the amount test 2,
    // 1 more unless negative, 2 more when the high word is 0; then the call of 0986 (1), 3 with the call of 02BD, pop, pop
    // and the end 3 + 0004 + 1 + 3 + 05DB + 1, jmp (1); loss (0118): the neighbour, 18, the wealth test as above, random 13 with
    // the call (10 + 3), 19, rank 0: 15 with LXMUL and LDIV; else 11 with LDIV, the cap test 0/1/3, random(100) 8 with the call; 14 with
    // LDIV, the half test 0/1/3 and 14 with LDIV again; 5, a computer 2; the amount test; 14 for the window and booking as for
    // the gain; return 4. A branch to the end costs jmp (1) where it is not a plain jump target.
    private IEnumerable<MenuWait> Money()
    {
        C(7);
        _d.Set(L.ActivePlayer, unchecked((byte)Random(3)));
        C(7);
        int p = Player;
        int ru = RankUnique(p);
        if (ru >= 2)
        {
            int si = Neighbour(ru - 1);
            int diff = Int16Math.L((long)Wealth(si) - Wealth(p));
            int product = LongMath.Mul(diff, 3);
            if (Cost is not null) C(44 + LongMath.MulCost(3, diff) + LongMath.DivCost(product, 4));
            int gain = LongMath.Div(product, 4);
            if (Above(Int16Math.L((long)Wealth(p) << 1), Wealth(si)))
            {
                C(3);
                short r = Random(9);
                C(3);
                if (r != 0)
                {
                    C(1 + 4);
                    yield break;
                }
            }
            if (!Positive(gain))
            {
                C(1 + 4);
                yield break;
            }
            C(1);
            foreach (var w in Window()) yield return w;
            C(3);
            foreach (var w in Booking(gain, true)) yield return w;
            C(2);
            foreach (var w in Close()) yield return w;
            C(1 + 4);
        }
        else
        {
            C(1);
            int si = Neighbour(ru + 1);
            C(18);
            if (Above(Int16Math.L((long)Wealth(si) << 1), Wealth(p)))
            {
                C(10);
                short r = Random(Int16Math.S(Rank(p) * 5 + 8));
                C(3);
                if (r != 0)
                {
                    C(1 + 4);
                    yield break;
                }
            }
            int gap = Int16Math.L((long)Wealth(p) - Wealth(si));
            C(19);
            int loss;
            if (Rank(p) == 0)
            {
                int product = LongMath.Mul(gap, 3);
                if (Cost is not null) C(15 + LongMath.MulCost(3, gap) + LongMath.DivCost(product, 4));
                loss = LongMath.Div(product, 4);
            }
            else
            {
                if (Cost is not null) C(11 + LongMath.DivCost(gap, 3));
                loss = LongMath.Div(gap, 3);
                if (Above(loss, 0x3ED))
                {
                    C(3);
                    loss = (ushort)Int16Math.S(0x3ED - Random(100));
                    C(5);
                }
            }
            int cash = _d.S32(Int16Math.U(L.Cash + 4 * p));
            if (Cost is not null) C(14 + LongMath.DivCost(cash, 2));
            int half = LongMath.Div(cash, 2);
            // 0242: half's high word above loss's → keep (0), below (1), equal: 3 with the low words unsigned
            C(half >> 16 > loss >> 16 ? 0 : half >> 16 < loss >> 16 ? 1 : 3);
            if (half < loss)
            {
                if (Cost is not null) C(14 + LongMath.DivCost(cash, 2));
                loss = half;
            }
            C(5);
            if (_d.U8(L.IsComputer + p) != 0)
            {
                C(2);
                if (_d.S16(L.ComputerIq) >= 3)
                {
                    C(4);
                    yield break;
                }
            }
            if (!Positive(loss))
            {
                C(4);
                yield break;
            }
            C(1);
            foreach (var w in Window()) yield return w;
            C(3);
            foreach (var w in Booking(loss, false)) yield return w;
            C(2);
            foreach (var w in Close()) yield return w;
            C(4);
        }
    }

    /// <summary>
    /// A signed 32-bit test a &gt; b as the original compiles it (high words jl/jg, then the low words unsigned jna); charges
    /// 0 (high word below), 1 (above) or 3 (equal) instructions after the first compare.
    /// </summary>
    private bool Above(int a, int b)
    {
        short ah = (short)(a >> 16), bh = (short)(b >> 16);
        C(ah < bh ? 0 : ah > bh ? 1 : 3);
        return a > b;
    }

    /// <summary>The test amount &gt; 0 (cmp high, jl, jg, cmp low, jna): 2, 1 more unless negative, 2 more for high word 0.</summary>
    private bool Positive(int a)
    {
        C(2 + (a < 0 ? 0 : 1) + ((a >> 16) == 0 ? 2 : 0));
        return a > 0;
    }

    /// <summary>17CB:0042/0118: first player si (0…3) with RankUnique = <paramref name="rank"/>, else 4 (word compare).</summary>
    // [ORIGINAL] 17CB:001E instruction count of the neighbour loops 0042/0118: xor, jmp (2); per test cmp, jng (2); per player
    // 12 and inc (1) or the jmp out (1)
    private int Neighbour(int rank)
    {
        C(2);
        int si = 0;
        while (true)
        {
            C(2);
            if (si > 3) break;
            C(12 + 1);
            if (RankUnique(si) == rank) break;
            si++;
        }
        return si;
    }

    /// <summary>
    /// [ORIGINAL] 17CB:02BD, 17CB:039D – gain (02BD) and loss (039D): amount class 17CB:047E, sound 4Eh/4Fh, 21FD:0185(50), emblem of DS:37AA
    /// at x F0h with badge 0/3, 21FD:060D, 21FD:0185(30), the amount into its text line, the text 17CB:09E0 (colour 4/5), then
    /// the booking on DS:3CD2[DS:37AA].
    /// </summary>
    // [ORIGINAL] 17CB:02BD instruction count (039D the same): 8 with the call of 047E, 9, 5 with the call of 21A7:0054, pop,
    // pop, 5 with 21FD:0185(50), pop, pop, the call of 0A96:001B, 7 with 0609:1879, add, the call of 21FD:060D, 5 with
    // 21FD:0185(30), pop, pop, 21 with 2295:0001, add, 15 with 09E0, add, 13 for the booking and the return
    private IEnumerable<MenuWait> Booking(int amount, bool gain)
    {
        C(8 + AmountClassCost(amount));
        int cls = AmountClass(amount);
        int text = _d.S8((gain ? IncidentLayout.GainText : IncidentLayout.LossText) + cls);
        C(9);
        foreach (var w in Sound(gain ? 0x4E : 0x4F)) yield return w;
        int badge = gain ? 0 : 3;
        C(1 + 7 + Week.ReportCost.Emblem(badge) + 1 + 1);
        Emit(IncidentEventKind.ListClear);
        Emit(IncidentEventKind.Emblem, 0xF0, 0x1B, badge, Player);
        foreach (var w in Show()) yield return w;
        C(5);
        foreach (var w in Pause(30)) yield return w;
        C(2 + 21);
        int line = _d.S8((gain ? IncidentLayout.GainNumberLine : IncidentLayout.LossNumberLine) + cls);
        Number(amount, Int16Math.S(text + line));
        C(1 + 15);
        int lines = _d.S8((gain ? IncidentLayout.GainLines : IncidentLayout.LossLines) + cls);
        foreach (var w in Text(text, lines, gain ? 4 : 5)) yield return w;
        C(1 + 13);
        int at = Int16Math.U(L.Cash + Int16Math.S(Player << 2));
        _d.Set(at, Int16Math.L((long)_d.S32(at) + (gain ? amount : -(long)amount)));
    }

    /// <summary>A sound call 21A7:0054(0, s) with 21FD:0185(50) after it: 5, the sound, pop, pop, 5, the pause, pop, pop.</summary>
    private IEnumerable<MenuWait> Sound(int sound)
    {
        C(5);
        Cost?.ChargeSound(Traders.Core.Sound.SoundCost.Effect(_d));
        Emit(IncidentEventKind.Sound, 0, sound);
        C(2 + 5);
        foreach (var w in Pause(50)) yield return w;
        C(2);
    }

    /// <summary>Instructions of 17CB:047E for <paramref name="amount"/> (computing time, #429).</summary>
    // [ORIGINAL] 17CB:047E instruction count: push, mov, cmp, jg (4); per class limit (200, 500, 1000, 2000) its first test
    // cmp, jg (2, the first in the 4): a positive high word goes on, a negative one jl (1) and mov, jmp (2), a high word 0 jl, cmp,
    // jnc (3) and below the limit mov, jmp (2); above all limits mov (1); mov, mov, jmp, pop, retf (5)
    public static long AmountClassCost(int amount)
    {
        long n = 4;
        short high = (short)(amount >> 16);
        ushort low = (ushort)amount;
        foreach (ushort limit in (ReadOnlySpan<ushort>)[200, 500, 1000, 2000])
        {
            if (limit != 200) n += 2;
            if (high > 0) continue;
            if (high < 0) return n + 1 + 2 + 5;
            n += 3;
            if (low < limit) return n + 2 + 5;
        }
        return n + 1 + 5;
    }

    /// <summary>[ORIGINAL] 17CB:047E – amount class: &lt; 200 → 0, &lt; 500 → 1, &lt; 1000 → 2, &lt; 2000 → 3, else 4 (signed).</summary>
    public static int AmountClass(int amount) => amount < 200 ? 0 : amount < 500 ? 1 : amount < 1000 ? 2 : amount < 2000 ? 3 : 4;

    /// <summary>
    /// [ORIGINAL] 17CB:04D7 – field takeover: field rank c[p] = 3 − number of others with no more fields (DS:4BA8, ties count,
    /// loop DS:37AA); v = random(3) must have c ≤ 1, wealth rank 0 and at least 7 fields; w is the last player with c = 3 and
    /// must not have wealth rank 0; if 1.5·fields(w) exceeds fields(v), random(8) = 0 is needed. Then the window, the text, both
    /// emblems (21FD:0185(30) after the first), and a random field of v (random(columns − 1), random(rows − 1) until owned by v and not the HQ) goes to w.
    /// </summary>
    // [ORIGINAL] 17CB:04D7 instruction count: 6, the fill loop 2 per test and 7 per player; 2, per player 5, per test 2,
    // per pair 6 (+ 6 when its fields are not below the other's) + 8 (+ 1 when the other's are not below) + 1, inc 1, the
    // outer test 2; 10 with random(3); the tests c ≤ 1 (3 more for the rank, 3 for the fields), else jmp (1); 3, the search loop
    // 2 per test, 7 per player (+ 3 for c = 3) + 1; 2 for w = −1 (3 more for its rank), a failed test jmp (1); 13 for the field
    // test, 6 with random(8), jmp (1) on a draw ≠ 0; 69 for the window, the text, both emblems (with the calls; 060D and the
    // pauses charged there); per draw of a field 4 + random + 6 + random + 15, a miss 1 (owner) or 11 + 1 (HQ), a hit 11 + 1;
    // 29 with 0609:10D2, 0004 and 05DB; return 4
    private IEnumerable<MenuWait> Takeover()
    {
        Span<sbyte> c = stackalloc sbyte[4];
        c.Fill(3);
        C(6 + 5 * 2 + 4 * 7);
        for (_d.Set(L.ActivePlayer, (sbyte)0); Player < 4; NextPlayer()) { } // 04DE: c[p] = 3
        C(2 + 2);
        for (_d.Set(L.ActivePlayer, (sbyte)0); Player < 4; NextPlayer())
        {
            int a = Player;
            C(5 + 2);
            for (int si = a + 1; si <= 3; si++)
            {
                byte fa = _d.U8(L.FieldCount + a), fs = _d.U8(L.FieldCount + si);
                C(6 + (fa >= fs ? 6 : 0) + 8 + (fs >= fa ? 1 : 0) + 1 + 2);
                if (fa >= fs) c[a]--;
                if (fs >= fa) c[si]--;
            }
            C(1 + 2);
        }
        C(3);
        short v = Random(3);
        C(7);
        if (c[v] > 1 || Rank(v) > 0 || _d.U8(L.FieldCount + v) < 7)
        {
            C((c[v] > 1 ? 0 : Rank(v) > 0 ? 3 : 6) + 1 + 4);
            yield break;
        }
        C(6 + 3 + 2);
        short w = -1;
        for (_d.Set(L.ActivePlayer, (sbyte)0); Player < 4; NextPlayer())
        {
            C(7 + (c[Player] == 3 ? 3 : 0) + 1 + 2);
            if (c[Player] == 3) w = (short)Player;
        }
        C(2);
        if (w == -1 || Rank(w) == 0)
        {
            C((w == -1 ? 0 : 3) + 1 + 4);
            yield break;
        }
        C(3 + 13);
        short scaled = Int16Math.Div(Int16Math.S(_d.U8(L.FieldCount + w) * 15), 10);
        if (scaled > _d.U8(L.FieldCount + v))
        {
            C(3);
            short r = Random(8);
            C(3);
            if (r != 0)
            {
                C(1 + 4);
                yield break;
            }
        }
        C(1);
        foreach (var x in Window()) yield return x;
        C(8);
        foreach (var x in Text(IncidentLayout.TakeoverText, 7, 5)) yield return x;
        C(1 + 2);
        _d.Set(L.ActivePlayer, unchecked((byte)v));
        foreach (var x in Sound(0x4F)) yield return x;
        C(1 + 7 + Week.ReportCost.Emblem(3) + 1 + 1);
        Emit(IncidentEventKind.ListClear);
        Emit(IncidentEventKind.Emblem, 0x20, 0x1B, 3, Player);
        foreach (var x in Show()) yield return x;
        C(5);
        foreach (var x in Pause(30)) yield return x;
        C(2 + 2);
        _d.Set(L.ActivePlayer, unchecked((byte)w));
        foreach (var x in Sound(0x4E)) yield return x;
        C(1 + 7 + Week.ReportCost.Emblem(0) + 1 + 1);
        Emit(IncidentEventKind.ListClear);
        Emit(IncidentEventKind.Emblem, 0xF0, 0x1B, 0, Player);
        foreach (var x in Show()) yield return x;
        // 17CB:06A0 – random field of v (random(n − 1) gives 0…n − 1, 21FD:01BA); like the original the loop does
        // not end if v owns no field outside its HQ (cannot happen with at least 7 fields and one HQ).
        int cell;
        while (true)
        {
            C(4);
            _d.Set(L.LoopX, unchecked((byte)Random(Int16Math.S(_d.S16(L.FieldColumns) - 1))));
            C(6);
            _d.Set(L.LoopY, unchecked((byte)Random(Int16Math.S(_d.S16(L.FieldRows) - 1))));
            C(15);
            cell = Cell();
            if (_d.S8(Int16Math.U(FieldGrid.Owner + cell)) != v)
            {
                C(1);
                continue;
            }
            C(11 + 1);
            if (_d.S8(Int16Math.U(FieldGrid.Kind + cell)) != 4) break;
        }
        short kind = _d.S8(Int16Math.U(FieldGrid.Kind + cell));
        if (Cost is not null) C(20 + FieldGrid.SetCost(_d, _d.S8(L.LoopX), _d.S8(L.LoopY), w, kind) + 1);
        FieldGrid.Set(_d, _d.S8(L.LoopX), _d.S8(L.LoopY), w, kind);
        foreach (var x in Close()) yield return x;
        C(4);
    }

    private int Cell() => Int16Math.U(Int16Math.S(_d.S8(L.LoopX) * 6) + _d.S8(L.LoopY));

    /// <summary>
    /// [ORIGINAL] 17CB:0736 – harvest loss: shares 22A3:0750; for di = random(3) with wealth rank 0 (random(3) = 0 needed),
    /// 1 (random(6) = 0 needed) or above 1 (never) the first kind si (0…2) of which di holds more than 60 % is struck: window,
    /// emblems of the players holding the kind (x 19h + 3Ah·n, badge 3) and of those without (x F8h − 3Ah·n, badge 0), text,
    /// then every field of the kind (rows outer, columns inner) of owner o is emptied (kind −2) unless random(3 − rank(o)) = 0.
    /// </summary>
    // [ORIGINAL] 17CB:0736 instruction count: 7 with the call of 22A3:0750, 3 with random(3), 4 to the rank test; rank above 1
    // jmp (1); 2 for rank 1, random(6) 3 + 3, a draw ≠ 0 jmp (1); 2 for rank 0, random(3) 3 + 3, jmp (1); xor, jmp (2); per kind
    // the test cmp, jg (2) and jmp (1), 6 for the share, below 61 % jmp, inc (2); the call of 0986 (1), mov, mov, jmp (3), each
    // emblem loop 2 per test and 7 per player, inc (1), a struck emblem 33 with its calls (060D, the pauses charged there);
    // between the loops 3; 16 with the text; the field loops 6 per row test, jmp (1), mov, jmp (2), 6 per column test, jmp
    // (1), 13 per field, inc (1); a field of the kind 18 with random + 3, kept jmp (1), emptied 22 with 0609:10D2; inc row (1);
    // 9 with 0004 and 05DB; return 5
    private IEnumerable<MenuWait> Blight()
    {
        if (Cost is not null) C(7 + ProductionSharesCost(_d));
        Production.Shares(_d); // 22A3:0750
        C(3);
        short di = Random(3);
        C(4);
        byte rank = Rank(di);
        if (rank > 1)
        {
            C(1 + 5);
            yield break;
        }
        C(2);
        if (rank == 1)
        {
            C(3);
            short r = Random(6);
            C(3);
            if (r != 0)
            {
                C(1 + 5);
                yield break;
            }
        }
        C(2);
        if (rank == 0)
        {
            C(3);
            short r = Random(3);
            C(3);
            if (r != 0)
            {
                C(1 + 5);
                yield break;
            }
        }
        C(2);
        for (int si = 0; si <= 2; si++)
        {
            C(2 + 1 + 6);
            if (Share(di, si) <= 0x3C)
            {
                C(1 + 1);
                continue;
            }
            C(1);
            foreach (var w in Window()) yield return w;
            C(3 + 2);
            short x = 0x19;
            for (_d.Set(L.ActivePlayer, (sbyte)0); Player < 4; NextPlayer())
            {
                C(7);
                if (Share(Player, si) != 0)
                {
                    foreach (var w in StruckEmblem(x, 0x4F, 3)) yield return w;
                    C(8);
                    x = Int16Math.S(x + 0x3A);
                    foreach (var w in Pause(20)) yield return w;
                    C(2);
                }
                C(1 + 2);
            }
            C(3 + 2);
            x = 0xF8;
            for (_d.Set(L.ActivePlayer, (sbyte)0); Player < 4; NextPlayer())
            {
                C(7);
                if (Share(Player, si) == 0)
                {
                    foreach (var w in StruckEmblem(x, 0x4E, 0)) yield return w;
                    C(8);
                    x = Int16Math.S(x - 0x3A);
                    foreach (var w in Pause(20)) yield return w;
                    C(2);
                }
                C(1 + 2);
            }
            C(13);
            foreach (var w in Text(IncidentLayout.BlightText + 4 * si, 4, 5)) yield return w;
            C(1 + 1 + 1);
            for (_d.Set(L.LoopY, (sbyte)0); ; Inc(L.LoopY))
            {
                C(6);
                if (_d.S8(L.LoopY) > Int16Math.S(_d.S16(L.FieldRows) - 1)) break;
                C(1 + 2);
                for (_d.Set(L.LoopX, (sbyte)0); ; Inc(L.LoopX))
                {
                    C(6);
                    if (_d.S8(L.LoopX) > Int16Math.S(_d.S16(L.FieldColumns) - 1)) break;
                    C(1 + 13);
                    int cell = Cell();
                    if (_d.S8(Int16Math.U(FieldGrid.Kind + cell)) == si)
                    {
                        short owner = _d.S8(Int16Math.U(FieldGrid.Owner + cell));
                        C(18);
                        short r = Random(Int16Math.S(3 - Rank(owner)));
                        C(3);
                        if (r == 0) C(1);
                        else
                        {
                            if (Cost is not null) C(21 + FieldGrid.SetCost(_d, _d.S8(L.LoopX), _d.S8(L.LoopY), owner, -2) + 1);
                            FieldGrid.Set(_d, _d.S8(L.LoopX), _d.S8(L.LoopY), owner, -2);
                        }
                    }
                    C(1);
                }
                C(1);
            }
            foreach (var w in Close()) yield return w;
            C(1 + 5);
            yield break;
        }
        C(2 + 5);
    }

    /// <summary>Instructions of 22A3:0750 (production shares) for the data segment (computing time, #429).</summary>
    // [ORIGINAL] 22A3:0750 instruction count: 6, per player test cmp, jl (2, five times); per player 3, the sum loop 2 per test
    // (four) and 9 per kind, xor, jmp (2), the share loop 2 per test (four) and per kind 2, 2 (no fields) or 11, 9; inc (1);
    // pop, pop, pop, retf (4)
    public static long ProductionSharesCost(Dgroup d)
    {
        long n = 6 + 5 * 2 + 4;
        for (int p = 0; p < L.PlayerCount; p++)
        {
            int total = 0;
            for (int k = 0; k <= 2; k++) total += d.S8(L.FieldsByKind + 4 * p + k);
            n += 3 + 4 * 2 + 3 * 9 + 2 + 4 * 2 + 3 * (2 + ((short)total == 0 ? 2 : 11) + 9) + 1;
        }
        return n;
    }

    private byte Share(int p, int kind) => _d.U8(Int16Math.U(Int16Math.S(p * 3) + L.ProductionShares + kind));

    /// <summary>17CB:07C3/083C: sound, 21FD:0185(50), list emptied, emblem of DS:37AA at x with badge, 21FD:060D.</summary>
    private IEnumerable<MenuWait> StruckEmblem(short x, int sound, int badge)
    {
        foreach (var w in Sound(sound)) yield return w;
        C(1 + 6 + Week.ReportCost.Emblem(badge) + 1 + 1);
        Emit(IncidentEventKind.ListClear);
        Emit(IncidentEventKind.Emblem, x, 0x1B, badge, Player);
        foreach (var w in Show()) yield return w;
    }

    /// <summary>
    /// [ORIGINAL] 17CB:0986 – the incident window: fade-out to colour 4, list emptied, field picture 0609:1ED9, frame
    /// 0609:1256(0, 14h, 140h, A0h), list executed, page copy 0A96:0C3F(DS:082E), font 1, palette DS:00A8, slow fade-in.
    /// </summary>
    // [ORIGINAL] 17CB:0986 instruction count: 5 with the call of 21FD:037D; pop, the call of 0A96:001B, the call of 0609:1ED9
    // (22), 9 with 0609:1256 (166 with 1F04), add, the call of 0A96:06A8, 2 with 0A96:0C3F, pop, 3 with 21FD:05DB, pop, 4 with
    // 21FD:026C, pop, pop, the call of 21FD:0329; pop, retf
    private IEnumerable<MenuWait> Window()
    {
        C(5);
        Emit(IncidentEventKind.FadeOut, 4);
        foreach (var w in Planting.Fade(_d, 4)) yield return MenuWait.Retrace; // 21FD:037D: eight stages, 0185(4)
        C(1 + 1 + 1 + Week.ReportCost.Background + 9 + Week.ReportCost.Border + 1 + 1 + 2 + 1 + 3 + Week.ReportCost.FontCost + 1
            + 4 + Planting.PaletteCopyCost + 2 + 1);
        Emit(IncidentEventKind.ListClear);
        Emit(IncidentEventKind.FieldBackdrop);
        Emit(IncidentEventKind.Frame, 0, 0x14, 0x140, 0xA0);
        Emit(IncidentEventKind.ListExecute);
        Emit(IncidentEventKind.CopyPage, _d.U16(IncidentLayout.PageCopyArgument));
        Emit(IncidentEventKind.Font, 1);
        Emit(IncidentEventKind.LoadPalette, IncidentLayout.Palette);
        Emit(IncidentEventKind.FadeIn);
        foreach (var w in Planting.Fade(_d, 3)) yield return MenuWait.Retrace; // 21FD:0329: eight stages, 0185(3)
        C(2);
    }

    private (ushort Offset, ushort Segment) TextPointer(int index)
    {
        int at = Int16Math.U(MenuLayout.TextPointers + Int16Math.S(index << 2));
        return (_d.U16(at), _d.U16(Int16Math.U(at + 2)));
    }

    /// <summary>
    /// [ORIGINAL] 2295:0001 – called by 17CB:02BD/039D with (amount, 4, text pointer of line <paramref name="text"/> + 2): the amount
    /// goes into the text from its third character on (<see cref="IncidentText.FormatNumber"/>). From 10,000 on it has five digits
    /// and begins at the second character, the blank behind the "$": the line keeps its length, nothing behind it is touched.
    /// Every smaller amount puts the blank back, so nothing of a long one stays for a later week or game.
    /// </summary>
    // [APPROX] 17CB:02BD, 17CB:039D – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#546): four digits always, 10,500 appeared
    // as 1050. From 100,000 on the first five digits are shown, as everywhere in the game.
    private void Number(int amount, short text)
    {
        short width = amount < 10_000 ? (short)4 : (short)5;
        Emit(IncidentEventKind.Number, amount, width, text);
        var (offset, segment) = TextPointer(text);
        _texts.Write(segment, Int16Math.U(offset + 1), (byte)' ');
        IncidentText.FormatNumber(_d, _texts, unchecked((uint)amount), width, Int16Math.U(offset + 6 - width), segment);
    }

    /// <summary>
    /// [ORIGINAL] 17CB:09E0 – 0A69:0288(0, 86h − 7·lines, 140h, far pointer DS:37CC + 4·<paramref name="first"/>, lines, colour, 5):
    /// the <see cref="IncidentEventKind.Text"/> event, then the typewriter frame by frame.
    /// </summary>
    // [ORIGINAL] 17CB:09E0 instruction count: 19 with the call of 0A69:0288, add, pop, retf (the last two at 186C:0000);
    // 0288, 0243 and 01AD as in TypewriterCost
    private IEnumerable<MenuWait> Text(int first, int lines, int colour)
    {
        C(19 + TypewriterCost.Entry);
        Emit(IncidentEventKind.Text, first, lines, colour);
        // [ORIGINAL] 0A69:0288 – lines i = 0 … count − 1 (signed), each with 0A69:0243 (centred; positions are the scene's)
        for (short i = 0; i < lines; i++)
        {
            C(TypewriterCost.Line);
            var (offset, segment) = TextPointer(first + i);
            if (offset == 0 && segment == 0)
            {
                C(TypewriterCost.NullLine);
                continue; // [ORIGINAL] 0A69:0243 – nothing for a null pointer
            }
            C(TypewriterCost.LineStart(segment));
            foreach (var w in Typewriter(first + i, i, offset, segment, colour)) yield return w;
            C(TypewriterCost.LineEnd(segment));
        }
        C(TypewriterCost.Exit + 3);
    }

    /// <summary>
    /// [ORIGINAL] 0A69:01AD (with wait 5 and final wait −1) – per character i while strlen &gt; i: DS:0140 = character, list emptied,
    /// the character (<see cref="IncidentEventKind.Character"/>), 21FD:060D, a key click 21A7:0054(1, 16h) unless it is a blank,
    /// the pause key 21FD:0245, then 21FD:0185(5).
    /// </summary>
    private IEnumerable<MenuWait> Typewriter(int text, short line, ushort offset, ushort segment, int colour)
    {
        for (ushort i = 0; IncidentText.Length(_texts, offset, segment) > i; i++)
        {
            C(TypewriterCost.BeforeFlip(segment) - 5);
            byte c = _texts.Read(segment, Int16Math.U(offset + i));
            _d.Set(IncidentLayout.TypewriterChar, c);
            Emit(IncidentEventKind.ListClear);
            Emit(IncidentEventKind.Character, text, i, colour, line);
            foreach (var w in Show()) yield return w;
            C(TypewriterCost.AfterFlip - 3);
            if (c != (byte)' ')
            {
                C(TypewriterCost.ClickBefore);
                Cost?.ChargeSound(Traders.Core.Sound.SoundCost.Effect(_d));
                C(TypewriterCost.ClickAfter);
                Emit(IncidentEventKind.Sound, 1, 0x16);
            }
            C(TypewriterCost.PauseCall + Planting.PauseCheckCost);
            foreach (var _ in Planting.Pause(_d)) yield return MenuWait.Poll; // 21FD:0245
            C(TypewriterCost.DelayCall);
            foreach (var w in Pause(IncidentLayout.TypewriterWait)) yield return w;
            C(TypewriterCost.AfterDelay);
        }
    }

    /// <summary>End of every incident: wait loop 21FD:0004(0), then font 0 (21FD:05DB(0)).</summary>
    // [ORIGINAL] 17CB:001E instruction count around the wait loop (04D7, 0736 the same): xor, push, call 21FD:0004 (3); pop (1);
    // xor, push, call 21FD:05DB (3) with its own count; pop (1)
    private IEnumerable<MenuWait> Close()
    {
        C(3);
        _waitLoop = new WaitLoop(_d, _random, 0) { Frame = _frame, Cost = Cost };
        foreach (var w in _waitLoop.Run())
        {
            Merge();
            yield return w;
        }
        Merge();
        WaitLoopRandomCalls.AddRange(_waitLoop.RandomCalls);
        Aborted |= _waitLoop.Aborted;
        _waitLoop = null;
        C(1 + 3 + Week.ReportCost.FontCost);
        Emit(IncidentEventKind.Font, 0);
        C(1);
    }

    /// <summary>[ORIGINAL] 21FD:060D – list executed, page flip 21FD:051F, list executed.</summary>
    // [ORIGINAL] 21FD:060D instruction count: 5 up to the page flip (with the calls), 3 after it
    private IEnumerable<MenuWait> Show()
    {
        C(5);
        Emit(IncidentEventKind.ListExecute);
        foreach (var w in Flip()) yield return w;
        C(3);
        Emit(IncidentEventKind.ListExecute);
    }

    /// <summary>[ORIGINAL] 21FD:051F – page flip as in <see cref="MainMenu"/> (keypad plus/minus, one frame per retrace).</summary>
    private IEnumerable<MenuWait> Flip()
    {
        Emit(IncidentEventKind.Flip);
        yield return MenuWait.Flip;
        if (!Key(MenuKeys.KeypadPlus)) yield return MenuWait.Retrace;
        if (!Key(MenuKeys.KeypadMinus)) yield break;
        for (int i = 0; i < 4; i++) yield return MenuWait.Retrace;
    }

    /// <summary>21FD:0185(n) with a positive constant n: the event, then n retraces.</summary>
    private IEnumerable<MenuWait> Pause(short n)
    {
        Emit(IncidentEventKind.Pause, n);
        foreach (var w in Planting.Retraces(n, 0)) yield return MenuWait.Retrace;
    }

    private void NextPlayer() => Inc(L.ActivePlayer);

    private void Inc(int offset) => _d.Set(offset, unchecked((sbyte)(_d.S8(offset) + 1)));

    private short Random(short n)
    {
        RandomCalls.Add((_frame, n));
        if (Cost is { } c) c.Charge(n == 0 ? Stations.StationPhase.ClockReseedCost : OriginalRandom.Cost(_random.Seed, n)); // A089
        return _random.Next(n);
    }

    private bool Key(byte scancode) => _d.U8(L.KeyState + scancode) != 0;

    private void Merge()
    {
        if (_waitLoop is null) return;
        foreach (var e in _waitLoop.DrainEvents())
            _events.Add(new IncidentEvent(IncidentEventKind.WaitLoop, e.Frame, Inner: e));
    }

    private void Emit(IncidentEventKind kind, int a = 0, int b = 0, int c = 0, int d = 0)
    {
        Merge();
        _events.Add(new IncidentEvent(kind, _frame, a, b, c, d));
    }
}

/// <summary>
/// The week incidents as a step of the week loop (<see cref="IWeekStepHandler"/>, call 9 = 17CB:0005): <see cref="Begin"/> runs
/// them to their first wait, every <see cref="Tick"/> one frame further. Bound into the
/// phase machine by Phases.WeekScreens (lane ernte, part 3).
/// </summary>
public sealed class WeekIncidentsStep(ITextMemory texts, Phases.LogicCost? cost = null) : IWeekStepHandler
{
    private IEnumerator<MenuWait>? _run;

    public WeekIncidents? Incidents { get; private set; }

    public StepOutcome Begin(StepContext context)
    {
        Incidents = new WeekIncidents(context.State, context.Random, texts) { Cost = cost };
        _run = Incidents.Run().GetEnumerator();
        return Tick(context);
    }

    public StepOutcome Tick(StepContext context)
    {
        if (_run is null || Incidents is null) throw new InvalidOperationException("Not started.");
        Incidents.Frame = context.Frame;
        return _run.MoveNext() ? StepOutcome.Running : StepOutcome.Finished();
    }
}
