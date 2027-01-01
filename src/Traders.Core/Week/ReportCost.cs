using Traders.Core.Field;
using Traders.Core.Rules;
using Traders.Core.State;

namespace Traders.Core.Week;

/// <summary>
/// Computing time of the week report 0825:000A (#429 A063, finding docs/routines/0D73_00D3_rechenzeit.md): the own
/// instructions of the report and of its drawing routines for the data segment at their call, their returns included, without
/// the routines the output layers charge themselves (list routines 0A96, helpers 0A69, the driver 23CD, the page, palette and
/// object routines of 21FD/0B67/21AF). The scene draws the picture; <see cref="Report"/> charges these counts at the point
/// where it emits the drawing request.
/// </summary>
public static class ReportCost
{
    // ------------------------------------------------------------------ 0825:000A

    /// <summary>Own instructions of 0825:000A up to and with the call of 09C9 (arg 1) or of 0072 (arg 0, without it).</summary>
    // [ORIGINAL] 0825:000A instruction count: push, mov, call 06CB, push, call 186C:0002, pop, cmp, jnz (8), call 09C9 (1)
    public static long Entry(int arg) => 8 + (arg == 1 ? 1 : 0);

    /// <summary>
    /// Own instructions of 0825:000A from the call of 0072 to the call of 21FD:0329: six calls, push/call 0A96:0C3F/pop,
    /// push ds, mov, push, call 21FD:026C, pop, pop, call 0329.
    /// </summary>
    // [ORIGINAL] 0825:000A instruction count: 6 + 3 + 6 + 1
    public const long Body = 6 + 3 + 6 + 1;

    /// <summary>Own instructions of 0825:000A after 0329 up to the call of the wait loop 21FD:0004 (arg 1), or to its return (arg 0).</summary>
    // [ORIGINAL] 0825:000A instruction count: cmp, jnz, then with arg 1 mov, push, call 0004 (5); with arg 0 pop bp, retf (4)
    public static long BeforeWaitLoop(int arg) => arg == 1 ? 5 : 2 + 2;

    /// <summary>Own instructions of 0825:000A after the wait loop: pop cx, pop bp, retf.</summary>
    // [ORIGINAL] 0825:000A instruction count: 3
    public const long AfterWaitLoop = 3;

    // ------------------------------------------------------------------ 0825:09C9 (opening wipe)

    /// <summary>Own instructions of 0825:09C9 up to the call of 21FD:0590.</summary>
    // [ORIGINAL] 0825:09C9 instruction count: push, mov, sub, push, push, mov, call 0590
    public const long WipeEntry = 7;

    /// <summary>Own instructions of 0825:09C9 after 21FD:0590: call 0A96:001B, xor si, jmp to the loop test.</summary>
    // [ORIGINAL] 0825:09C9 instruction count: 3
    public const long WipeLoopEntry = 3;

    /// <summary>
    /// Own instructions of one pass of the column loop of 0825:09C9 for <paramref name="si"/> up to the call of 21FD:03EB (a
    /// palette step, <paramref name="si"/> ≥ C0h and a multiple of 10h) or to the end of the pass, the loop test before it
    /// included.
    /// </summary>
    // [ORIGINAL] 0825:09C9 instruction count: loop test cmp, jg, jmp (3); 5 for si ≤ C7h (cmp, jg, mov, mov, jmp), else 6;
    // both lines with their calls of 0A96:0433 24; cmp, jl (2), from C0h on mov, mov, cwd, idiv, or, jnz (6) and for a
    // multiple of 10h mov, inc, mov, push, xor, push, call 03EB (7)
    public static long WipeBeforeStep(int si) =>
        3 + (si <= 0xC7 ? 5 : 6) + 24 + 2 + (si >= 0xC0 ? 6 + (si % 16 == 0 ? 7 : 0) : 0);

    /// <summary>True when the pass <paramref name="si"/> of 0825:09C9 runs a palette step 21FD:03EB.</summary>
    public static bool WipeStep(int si) => si >= 0xC0 && si % 16 == 0;

    /// <summary>
    /// Own instructions of the pass <paramref name="si"/> of 0825:09C9 after its palette step (pop cx twice) or after the lines,
    /// to the end of the pass (list executed on VGA every pass, else every third).
    /// </summary>
    // [ORIGINAL] 0825:09C9 instruction count: after 03EB pop, pop (2); cmp, jnz (2); VGA call 06A8, call 001B, jmp (3); else
    // mov, mov, cwd, idiv, or, jnz (6) and on si mod 3 = 0 call 06A8, call 001B (2); inc si (1)
    public static long WipeAfterStep(int si, bool vga) =>
        (WipeStep(si) ? 2 : 0) + 2 + (vga ? 3 : 6 + (si % 3 == 0 ? 2 : 0)) + 1;

    /// <summary>
    /// Own instructions of 0825:09C9 after the column loop up to the call of the page flip 21FD:051F: the last loop test, xor,
    /// push, call 04DA, pop, call 051F.
    /// </summary>
    // [ORIGINAL] 0825:09C9 instruction count: cmp, jg (2), 5
    public const long WipeEnd = 2 + 5;

    /// <summary>Own instructions of 0825:09C9 after the page flip: call 21AF:04CD, pop di, pop si, mov sp, pop bp, retf.</summary>
    // [ORIGINAL] 0825:09C9 instruction count: 6 (the last four at 08CF:0000)
    public const long WipeExit = 6;

    // ------------------------------------------------------------------ 0825:0072 (frame, emblems, title)

    /// <summary>Own instructions of 0825:0072 with the game's drawing routines it calls (0609:1ED9, 1256, 1879, 21FD:05DB).</summary>
    // [ORIGINAL] 0825:0072 instruction count: 52 up to the player loop (with the calls of 0A96:001B, 0609:1ED9, 1256, 0A96:04D7
    // twice, 0481); loop tests 2 + 4 · (20 + 2) with the calls of 0609:1879; call 06A8, mov, push, call 05DB, pop, call 001B (6);
    // the title 18 with the call of 0A69:00D3; call 06A8, xor, push, call 05DB, pop, pop bp, retf (7)
    public static long Frame(Dgroup d)
    {
        long n = 52 + 2 + 4 * (20 + 2) + 6 + 18 + 7 + Background + Border + 2 * FontCost;
        for (int p = 0; p < DgroupLayout.PlayerCount; p++) n += Emblem(d.U8(DgroupLayout.Rank + p));
        return n;
    }

    /// <summary>Own instructions of 0609:1ED9 (the field background, its list entry not counted).</summary>
    // [ORIGINAL] 0609:1ED9 instruction count: 22
    public const long Background = 22;

    /// <summary>Own instructions of 0609:1256(0, 0, 140h, C8h) with 0609:1F04.</summary>
    // [ORIGINAL] 0609:1256 instruction count: 166 with 1F04 (18)
    public const long Border = 166 + 18;

    /// <summary>Own instructions of 0609:1879(x, y, rank).</summary>
    // [ORIGINAL] 0609:1879 instruction count: 19 to the rank test, 27 for a rank above 0, 2
    public static long Emblem(int rank) => 19 + (rank > 0 ? 27 : 0) + 2;

    /// <summary>Own instructions of 21FD:05DB (font): without 23CD:05B6 and 0A96:000A, which the output charges.</summary>
    // [ORIGINAL] 21FD:05DB instruction count: 6 with the call of 23CD:05B6, pop, six moves, push, push, call 0A96:000A, pop,
    // pop, pop, pop, retf
    public const long FontCost = 6 + 1 + 6 + 3 + 5;

    // ------------------------------------------------------------------ 0825:0178 (table)

    /// <summary>
    /// Own instructions of 0825:0178 with the wealth routines 0825:086F, 088D, 08EB, 096D and 0813 of every player (DS:37AA is
    /// set to each player for them; the caller restores it).
    /// </summary>
    // [ORIGINAL] 0825:0178 instruction count: 9 to the label loop, 2 + 5 · 21 for the five labels, 12 for the total label,
    // mov, jmp (2); per player the loop test cmp, jnl, jmp (3) and 94 with the calls; the last test 2; call 06A8, pop, pop, mov,
    // pop, retf (6)
    public static long Table(Dgroup d)
    {
        long n = 9 + 2 + 5 * 21 + 12 + 2 + 2 + 6;
        for (sbyte p = 0; p < DgroupLayout.PlayerCount; p++)
        {
            d.Set(DgroupLayout.ActivePlayer, p);
            n += 3 + 94 + Wealth.LandCost + Wealth.WaresCost + Wealth.GemsCost(d) + Wealth.OtherCost(d) + Wealth.TotalCost(d);
        }
        return n;
    }

    // ------------------------------------------------------------------ 0825:02D7 (scale)

    /// <summary>Instructions of 0825:02D7 with its LDIV, for the data segment before it runs.</summary>
    // [ORIGINAL] 0825:02D7 instruction count: 5, loop test 2, per player 8 (rank 0: 9 more), call of LDIV 0000:4F89 with its
    // arguments 7, inc, mov, cmp, jng (4), above 10 eight more, cmp, jng (2), above 100 eight more, mov sp, pop bp, retf (3)
    public static long Scale(Dgroup d)
    {
        long n = 5 + 2 + 7 + 4 + 2 + 3;
        int richest = 0;
        for (int p = 0; p < DgroupLayout.PlayerCount; p++)
        {
            n += 8;
            if (d.U8(DgroupLayout.Rank + p) != 0) continue;
            n += 9;
            richest = d.S32(DgroupLayout.CurrentWealth + 4 * p);
        }
        n += LongMath.DivCost(richest, ReportLayout.ScaleDivisor);
        short scale = Int16Math.S(LongMath.Div(richest, ReportLayout.ScaleDivisor) + 1); // the original's word decides its branches
        if (scale > 10)
        {
            n += 8;
            scale = Int16Math.S(Int16Math.S(Int16Math.Div(scale, 10) * 10) + 10);
        }
        if (scale > 100) n += 8;
        return n;
    }

    // ------------------------------------------------------------------ 0825:0364 (amounts and lines of the graph)

    /// <summary>Own instructions of 0825:0364 with its LXMUL and LUDIV calls (scale DS:1584, target DS:08F4).</summary>
    // [ORIGINAL] 0825:0364 instruction count: 7 to the loop; per i = 0…12 the test (6) and 58 with LXMUL 0000:4F4E four times
    // (i · scale, 10 · that, 10 · i twice); the last test 5; 9 with LXMUL (120 · scale), the comparison with the target
    // (6, high words equal 9, above 7), with the target line 18 with LUDIV 0000:4F90; call 06A8, mov sp, pop bp, retf (4)
    public static long Scale0364(Dgroup d)
    {
        int scale = Report.GraphScale(d);
        long n = 7 + 5 + 9 + 4;
        for (int i = 0; i <= 12; i++)
        {
            int amount = LongMath.Mul(i, scale);
            n += 6 + 58 + LongMath.MulCost(i, scale) + LongMath.MulCost(10, amount) + 2 * LongMath.MulCost(10, i);
        }
        n += LongMath.MulCost(120, scale);
        uint limit = unchecked((uint)LongMath.Mul(120, scale)), target = d.U32(DgroupLayout.Target);
        ushort lh = (ushort)(limit >> 16), th = (ushort)(target >> 16);
        if (lh < th) return n + 6;
        if (lh > th) n += 7;
        else
        {
            n += 9;
            if ((ushort)limit < (ushort)target) return n;
        }
        return n + 18 + LongMath.UDivCost(target, unchecked((uint)scale));
    }

    // ------------------------------------------------------------------ 0825:047D (week lines and numbers)

    /// <summary>Own instructions of 0825:047D with its LMOD and LXMUL calls (week DS:4B9A).</summary>
    // [ORIGINAL] 0825:047D instruction count: 13 to the loop (14 when DS:4B9A − 27h is negative); per i = 0…39 the test (6),
    // 11 with LMOD 0000:4F98, or, jnz (2); for a multiple of 10 15 with LXMUL (5 · i) and the call of 0A69:002C, then i above
    // 25h 5, below 2 10, else 10 + 23 with LXMUL (5 · i) and the call of 0A96:057A; add, adc (2); the last test 5; call 06A8,
    // pop si, mov sp, pop bp, retf (5)
    public static long Weeks(Dgroup d)
    {
        int start = Int16Math.S(d.S16(DgroupLayout.Week) - 0x27);
        long n = 13 + (start < 0 ? 1 : 0) + 5 + 5;
        if (start < 0) start = 0;
        for (int i = 0; i < 40; i++)
        {
            int week = start + i;
            n += 6 + 11 + LongMath.ModCost(week, 10) + 2 + 2;
            if (LongMath.Mod(week, 10) != 0) continue;
            n += 15 + LongMath.MulCost(5, i);
            n += i > 0x25 ? 5 : i < 2 ? 10 : 10 + 23 + LongMath.MulCost(5, i);
        }
        return n;
    }

    // ------------------------------------------------------------------ 0825:0560 (wealth graph)

    /// <summary>Own instructions of 0825:0560 with its LDIV calls (week DS:4B9A, history DS:411C, scale DS:1584).</summary>
    // [ORIGINAL] 0825:0560 instruction count: 11 to the ring index, its test 2 and 5 per fold, xor, jmp (2); per week di the
    // test (3), cmp, jng (2) – di above DS:4B9A: jmp (1) and the end –, call 001B, mov, jmp (3), the player loop (tests 3 · 4 +
    // 2, per player 16 with LDIV 0000:4F89, mov, cmp, jng (3, above 78h 1 more), or, jng (2), from di = 1 on 28 with the call
    // of 0A96:0433, 9, inc), call 06A8, mov, inc, mov, cmp, jng (6, above 27h 1 more), inc di (1); the loop end 2 (di = 28h);
    // call 001B, the outline 11 with 0A96:0481, add, call 06A8, pop, pop, mov sp, pop bp, retf (19)
    public static long Graph(Dgroup d)
    {
        short week = d.S16(DgroupLayout.Week);
        int scale = Report.GraphScale(d);
        long n = 11 + 2 + 2 + 19;
        int si = week > 0x27 ? Int16Math.S(week + 1) : 0;
        while (si > 0x27)
        {
            n += 5;
            si = Int16Math.S(si - 0x28);
        }
        for (int di = 0; ; di++)
        {
            if (di >= 0x28)
            {
                n += 2;
                break;
            }
            n += 3 + 2;
            if (di > week)
            {
                n += 1;
                break;
            }
            n += 3 + 3 * 4 + 2;
            for (int p = 0; p < DgroupLayout.PlayerCount; p++)
            {
                int value = d.S32(DgroupLayout.WealthHistory + 0xA0 * p + 4 * si);
                n += 16 + LongMath.DivCost(value, scale) + 3 + (LongMath.Div(value, scale) > 0x78 ? 1 : 0) + 2
                     + (di > 0 ? 28 : 0) + 9 + 1;
            }
            n += 6 + 1;
            si = Int16Math.S(si + 1);
            if (si > 0x27)
            {
                n += 1;
                si = 0;
            }
        }
        return n;
    }
}
