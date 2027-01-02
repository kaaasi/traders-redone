using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.State;

namespace Traders.Core.Ai;

/// <summary>
/// Computer turn in the planting phase, segment 135D (finding docs/routines/135D_000E_computerzug.md). The computer chooses its
/// next cursor action (DS:3308), a target field and a crop kind, evaluating fields on the data segment. 135D draws no random
/// (R5P-5); it only reads and writes DGROUP and calls the field helpers 0609:074D/100F/10A7/1072.
///
/// Public entry points match the original's three call sites: <see cref="ComputerTurn"/> = 135D:000E (from 0609:047B),
/// <see cref="CommitCandidate"/> = 135D:0935 (from 0609:0961 in 07D6), <see cref="ChooseWantKind"/> = 135D:0AB3 (from 0609:0746, end of 069F).
/// All 16-bit arithmetic goes through <see cref="Int16Math"/>; byte intermediates wrap as sbyte/byte like the original.
/// </summary>
public static class PlantingAi
{
    // DS offsets (docs/analyse/DATENLAYOUT.md, lane anbau-ki).
    private const int CurrentPlayer = 0x37AA; // sbyte
    private const int Mode = 0x43B2;          // byte[4]
    private const int MoveDelayLo = 0x3786;   // dword[4] (stride 4), guard in 000E
    private const int MoveDelayHi = 0x3788;
    private const int Action = 0x3308;        // sbyte[4]
    private const int RefX = 0x43F6, RefY = 0x43F8;     // word
    internal const int TargetX = 0x40CE, TargetY = 0x40D6; // word[4]
    private const int PickX = 0x410A, PickY = 0x4112;     // word[4]
    private const int NoneFound = 0x4BBE;     // byte[4]
    private const int CandIndex = 0x3C90;     // word[4]
    private const int CandX = 0x4654, CandY = 0x472C, CandKind = 0x2F31; // byte[4*54], stride 54
    private const int CandCount = 0x48EC;     // word[4]
    private const int WantKind = 0x40F6;      // word[4]
    private const int HqX = 0x40FE, HqY = 0x4102; // sbyte[4]
    private const int LoopX = 0x2EB0, LoopY = 0x2F00; // sbyte (global loop vars)
    private const int LoopW = 0x45D0;         // word (loop var in 0AB3)
    private const int Selection = 0x2E94;     // sbyte[4]
    private const int FieldKind = 0x2EB1;     // sbyte[9*6]
    private const int FieldQuality = 0x45DA;  // sbyte[9*6]
    private const int Owner = 0x4442;         // sbyte[9*6]
    private const int OwnedFields = 0x4BA8;   // byte[4]
    private const int Rockets = 0x4BAC;       // word[4]
    private const int Stock = 0x3CF4;         // word[4][4], stride 8
    private const int LimitHigh = 0x48A2;     // sbyte
    private const int TimeLeft = 0x4520;      // word[4]
    private const int TimeLimit = 0x45BA;     // byte
    private const int FreeFields = 0x2F05;    // byte
    private const int IsComputer = 0x0840;    // byte[4]
    private const int ComputerIq = 0x2E8E;    // word
    private const int Marker4580 = 0x4580;    // sbyte
    private const int FatMike = 0x4BC2;       // byte[4]
    private const int T2EEA = 0x2EEA;         // byte[4][?], stride 4
    private const int KindWare2 = 0x08E7;     // sbyte[kind] -> ware index
    private const int QualityTable = 0x0902;  // sbyte[3][4], stride 4
    private const int Marker43FA = 0x43FA;    // byte[4]
    private const int Columns = 0x08FC, Rows = 0x08FE; // word

    private static int P(Dgroup d) => d.S8(CurrentPlayer);
    private static int Cell(short x, short y) => Int16Math.U(Int16Math.S(x * 6) + y);

    // ---- 135D:000E -------------------------------------------------------------------------------------------------

    /// <summary>
    /// Instructions of 135D:000E while the move delay is still positive (it returns at once; computing time, #429), its return
    /// included; null when the computer picks an action.
    /// </summary>
    // [ORIGINAL] 135D:000E instruction count with a positive move delay: 17 (high word above 0) or 19 (high word 0).
    public static long? WaitingTurnCost(Dgroup d)
    {
        int p = P(d);
        short hi = d.S16(Int16Math.U(MoveDelayHi + 4 * p));
        ushort lo = d.U16(Int16Math.U(MoveDelayLo + 4 * p));
        if (hi < 0 || (hi == 0 && lo == 0)) return null;
        return hi > 0 ? 17 : 19;
    }

    /// <summary>135D:000E(x, y) – the computer picks its action for the cursor at (x, y) and stores it in DS:3308[p].</summary>
    // [ORIGINAL] 135D:000E
    public static void ComputerTurn(Dgroup d, short x, short y) => ComputerTurn(d, x, y, null);

    /// <summary>The same, charging the instructions of the original to <paramref name="cost"/> (computing time, #429).</summary>
    // [ORIGINAL] 135D:000E instruction count: 12 to the jump for a negative high word of the move delay, 15 for a zero delay;
    // 14 to the mode test (mode outside 2..5), else 16 with the table jump; modes 2, 3 and 5 4, mode 4 3 for the calls and the
    // store; 8 for the action's store and the return
    public static void ComputerTurn(Dgroup d, short x, short y, LogicCost? cost)
    {
        if (WaitingTurnCost(d) is { } waiting)
        {
            cost?.Charge(waiting);
            return; // move delay still positive -> do nothing
        }
        int p = P(d);
        cost?.Charge(d.S16(Int16Math.U(MoveDelayHi + 4 * p)) < 0 ? 12 : 15);

        d.Set(RefX, x);
        d.Set(RefY, y);
        short action = -1;
        int idx = (d.U8(Int16Math.U(Mode + p)) - 2) & 0xFFFF;
        cost?.Charge(idx > 3 ? 14 : 16 + (idx == 2 ? 3 : 4));
        switch (idx)
        {
            case 0: ChooseFreeField(d, cost); action = ActionToTarget(d, cost); break; // 00AC, 04F5
            case 1: ChooseExpansion(d, cost); action = ActionToTarget(d, cost); break; // 02BD, 04F5
            case 2: action = ActionSelectKind(d, cost); break;                         // 0A59
            case 3: ChooseStart(d, cost); action = ActionToTarget(d, cost); break;     // 0480, 04F5
            default: break;                                                            // other modes: action stays -1
        }
        cost?.Charge(8);
        d.Set(Int16Math.U(Action + p), unchecked((byte)action));
    }

    // ---- 135D:0240 / 0263 / 0284 ----------------------------------------------------------------------------------

    /// <summary>135D:0240(x, y) – quadrant index (2x/cols) + 2*(2y/rows), signed 16-bit idiv.</summary>
    // [ORIGINAL] 135D:0240
    private static short Quadrant(Dgroup d, short x, short y)
    {
        short xq = Int16Math.Div(Int16Math.S(x * 2), d.S16(Columns));
        short yq = Int16Math.Div(Int16Math.S(y * 2), d.S16(Rows));
        return Int16Math.S(xq + Int16Math.S(yq * 2));
    }

    /// <summary>[ORIGINAL] 135D:0240 instruction count (no branch), its return included.</summary>
    private const long QuadrantCost = 18;

    /// <summary>Instructions of the far call of 135D:0263 (with 0284) for the loop field and the reference, return included.</summary>
    // [ORIGINAL] 135D:0263 instruction count: 11 to the call of 0284 and 4 after it; 0284: 10 to the first compare, 3 for a
    // loop column right of the reference (else 2), 3 to the second compare, 3 for a loop row below the reference (else 2),
    // 8 for the sum and the return
    private static long DistanceCost(Dgroup d) =>
        15 + 21 + (d.S8(LoopX) > d.S16(RefX) ? 3 : 2) + (d.S8(LoopY) > d.S16(RefY) ? 3 : 2);

    /// <summary>135D:0263/0284 – Manhattan distance of the loop field (DS:2EB0/2F00) to the reference (DS:43F6/43F8).</summary>
    // [ORIGINAL] 135D:0263
    // [ORIGINAL] 135D:0284
    private static short Distance(Dgroup d)
    {
        short cx = d.S8(LoopX), cy = d.S8(LoopY), tx = d.S16(RefX), ty = d.S16(RefY);
        short dx = cx <= tx ? Int16Math.S(tx - cx) : Int16Math.S(cx - tx);
        short dy = cy <= ty ? Int16Math.S(ty - cy) : Int16Math.S(cy - ty);
        return Int16Math.S(dx + dy);
    }

    // ---- 135D:00AC – free-field choice (mode 2) -------------------------------------------------------------------

    // [ORIGINAL] 135D:00AC
    // [ORIGINAL] 135D:00AC instruction count: 7 + 4 * 7 + 5 * 2 + 2 for the counters; per other player 2 for the loop test and
    // 3 (own player) or 8 (no HQ: 9) to the call of 0240, then 22 + 0240, 1 for the increment; 2 + 2 more to the grid; per row
    // 6 + 1 for the test and 2, per field 6 + 1 for the test, 1 + 074D + 2 (not plantable: 1 more), 10 + 11 with 1 or 4 for
    // each edge distance, 27 + 0240 to the score test (lower: 1 more), 5 + 0263 (equal score: 3; farther: 1 more), 20 for
    // the store, 1 for the increment; 6 for the last tests and 1 per row end, 3 for the return
    private static void ChooseFreeField(Dgroup d, LogicCost? c) => ChooseFreeField(d, c, anywhere: false);

    /// <summary>
    /// 135D:00AC and 04F5 once more for the player at turn with every free field as a place for the HQ, not only those of
    /// 0609:074D (#556, <see cref="HqAnywhere"/>); replaces target and action.
    /// </summary>
    internal static void ChooseAnyFreeField(Dgroup d)
    {
        ChooseFreeField(d, null, anywhere: true);
        d.Set(Int16Math.U(Action + P(d)), unchecked((byte)ActionToTargetCore(d, out _)));
    }

    private static void ChooseFreeField(Dgroup d, LogicCost? c, bool anywhere)
    {
        int p = P(d);
        Span<byte> quadCount = stackalloc byte[4];
        quadCount.Clear();
        c?.Charge(7 + 4 * 7 + 5 * 2 + 2 + 2);
        for (int pl = 0; pl < 4; pl++)
        {
            c?.Charge(2);
            if (pl == p)
            {
                c?.Charge(3 + 1);
                continue;
            }
            if (d.U8(Int16Math.U(HqX + pl)) == 0xFF)
            {
                c?.Charge(8 + 1 + 1);
                continue;
            }
            c?.Charge(8 + 22 + QuadrantCost + 1);
            short q = Quadrant(d, d.S8(Int16Math.U(HqX + pl)), d.S8(Int16Math.U(HqY + pl)));
            quadCount[q & 3]++; // HQ coordinates are always in-grid -> quadrant 0..3 (see finding)
        }

        short cols = d.S16(Columns), rows = d.S16(Rows);
        sbyte bestScore = unchecked((sbyte)0x9C); // -100
        sbyte bestDist = 0x64;                     // 100
        c?.Charge(2 + 6 + 3); // after the player loop, the last row test and the return
        for (short y = 0; y <= Int16Math.S(rows - 1); y++)
        {
            c?.Charge(6 + 1 + 2 + 6 + 1); // row test, row start, last field test, increment
            d.Set(LoopY, (sbyte)y);
            for (short x = 0; x <= Int16Math.S(cols - 1); x++)
            {
                c?.Charge(6 + 1 + 1); // field test with its jump, increment
                d.Set(LoopX, (sbyte)x);
                if (c is not null) c.Charge(1 + PlantingAiHelpers.CanPlantCost(d) + 2);
                if (anywhere ? !HqAnywhere.IsFree(d, x, y) : !PlantingAiHelpers.CanPlant(d))
                {
                    c?.Charge(1);
                    continue;
                }
                byte edgeX = (byte)(Int16Math.Div(cols, 2) > x ? (byte)x : (byte)(d.U8(Columns) - 1 - x));
                byte edgeY = (byte)(Int16Math.Div(rows, 2) > y ? (byte)y : (byte)(d.U8(Rows) - 1 - y));
                c?.Charge(10 + 11 + (Int16Math.Div(cols, 2) > x ? 1 : 4) + (Int16Math.Div(rows, 2) > y ? 1 : 4) + 26 + QuadrantCost);
                sbyte score = unchecked((sbyte)(edgeX + edgeY));
                short q = Quadrant(d, x, y);
                score = unchecked((sbyte)(score - (byte)(quadCount[q & 3] * 2)));
                if (bestScore > score)
                {
                    c?.Charge(1);
                    continue;                 // keep higher score
                }
                if (c is not null) c.Charge(5 + DistanceCost(d));
                sbyte dist = unchecked((sbyte)Distance(d));
                if (bestScore == score)
                {
                    c?.Charge(3);
                    if (dist > bestDist)
                    {
                        c?.Charge(1);
                        continue; // tie: keep smaller distance
                    }
                }
                c?.Charge(20);
                bestScore = score;
                bestDist = dist;
                d.Set(Int16Math.U(TargetX + 2 * p), x);
                d.Set(Int16Math.U(TargetY + 2 * p), y);
            }
        }
        d.Set(LoopX, (sbyte)cols); // loop variables left behind at their past-end values
        d.Set(LoopY, (sbyte)rows);
    }

    // ---- 135D:04F5 – action toward the chosen target --------------------------------------------------------------

    // [ORIGINAL] 135D:04F5
    // [ORIGINAL] 135D:04F5 instruction count: 9 to the first test, 7 more for the field below (taken: 4); 7 to the second, 7 for
    // the field (taken: 4); 7 to each of the column tests (taken: 4), 7 to the row test (taken: 4), 6 + 4 for the half
    private static short ActionToTarget(Dgroup d, LogicCost? c)
    {
        short a = ActionToTargetCore(d, out long n);
        c?.Charge(n);
        return a;
    }

    /// <summary>The field the computer <paramref name="p"/> last chose to walk to.</summary>
    internal static (short X, short Y) Target(Dgroup d, int p) =>
        (d.S16(Int16Math.U(TargetX + 2 * p)), d.S16(Int16Math.U(TargetY + 2 * p)));

    /// <summary>
    /// 135D:04F5 once more, towards (x, y) instead of the target just chosen: target and action of the player at turn
    /// <paramref name="p"/> are replaced (<see cref="TargetLoop"/>).
    /// </summary>
    internal static void WalkTo(Dgroup d, int p, short x, short y)
    {
        d.Set(Int16Math.U(TargetX + 2 * p), x);
        d.Set(Int16Math.U(TargetY + 2 * p), y);
        d.Set(Int16Math.U(Action + p), unchecked((byte)ActionToTargetCore(d, out _)));
    }

    private static short ActionToTargetCore(Dgroup d, out long n)
    {
        int p = P(d);
        short tx = d.S16(Int16Math.U(TargetX + 2 * p)), ty = d.S16(Int16Math.U(TargetY + 2 * p));
        short rx = d.S16(RefX), ry = d.S16(RefY);
        int cell = Cell(rx, ry);
        n = 9;
        if (ty > ry)
        {
            n += 7;
            if (d.U8(Int16Math.U(FieldKind + cell + 1)) != 4) { n += 4; return 3; } // down, unless field (x, y+1) is HQ
        }
        n += 7;
        if (ty < ry)
        {
            n += 7;
            if (d.U8(Int16Math.U(FieldKind + cell)) != 4) { n += 4; return 2; }     // up, unless field (x, y) is HQ
        }
        n += 7;
        if (tx > rx) { n += 4; return 0; }                                        // right
        n += 7;
        if (tx < rx) { n += 4; return 1; }                                        // left
        n += 7;
        if (ty == ry) { n += 4; return 0x0A; }                                    // at target -> key
        n += 6 + 4;
        return Int16Math.Div(d.S16(Columns), 2) > rx ? (short)0 : (short)1;
    }

    // ---- 135D:0A59 – action in mode 4 (step the selected kind) ----------------------------------------------------

    // [ORIGINAL] 135D:0A59
    // [ORIGINAL] 135D:0A59 instruction count: 22 to the test, 2 + 2 for a step up, else 15 + 2
    private static short ActionSelectKind(Dgroup d, LogicCost? c)
    {
        int p = P(d);
        int at = Int16Math.U(Int16Math.S(p * 54) + d.S16(Int16Math.U(CandIndex + 2 * p)));
        sbyte cl = d.S8(Int16Math.U(CandKind + at));
        bool up = d.S8(Int16Math.U(Selection + p)) < cl;
        c?.Charge(22 + (up ? 2 + 2 : 15 + 2));
        if (up) return 3; // selection below the wanted kind -> step up
        d.Set(Int16Math.U(CandX + at), (byte)0xFF);          // candidate consumed
        return 0x0A;
    }

    // ---- 135D:02BD – expansion choice (mode 3) --------------------------------------------------------------------

    // [ORIGINAL] 135D:02BD
    // [ORIGINAL] 135D:02BD instruction count: 16 to the marker test; with the marker 1 + 05AF + 5, a found field 12 + 2 + 0263
    // + 3 (with a time limit 7 more), taken 17 + 5 for the return; 2 to the candidates' loop, per candidate 9 to the free test
    // (taken: 1), 9 + 0263 + 7 to the distance test (farther: 1), 10 to the kind test, rockets 6 (none: 1 more), else 16;
    // 2 for the time limit, with it 7 (too far: 1 more); 23 for the store; 1 for the increment, the loop test 9 (last 8);
    // 2 for the test of no candidate, then 22; 5 for the return
    private static void ChooseExpansion(Dgroup d, LogicCost? c)
    {
        int p = P(d);
        sbyte bestDist = 0x64; // 100
        d.Set(Int16Math.U(CandIndex + 2 * p), (short)0);
        c?.Charge(16);

        if (d.U8(Int16Math.U(Marker43FA + p)) == 1)
        {
            c?.Charge(1);
            ChooseFreeAdjacent(d, c);
            c?.Charge(5);
            if (d.U8(Int16Math.U(NoneFound + p)) == 0)
            {
                d.Set(LoopX, unchecked((sbyte)d.U16(Int16Math.U(PickX + 2 * p))));
                d.Set(LoopY, unchecked((sbyte)d.U16(Int16Math.U(PickY + 2 * p))));
                if (c is not null) c.Charge(12 + 2 + DistanceCost(d) + 3 + (d.U8(TimeLimit) == 0 ? 0 : 7));
                short dist = Distance(d);
                bool take = d.U8(TimeLimit) == 0 || d.S16(Int16Math.U(TimeLeft + 2 * p)) >= dist;
                if (take)
                {
                    c?.Charge(17 + 5);
                    d.Set(Int16Math.U(TargetX + 2 * p), (short)d.S8(LoopX));
                    d.Set(Int16Math.U(TargetY + 2 * p), (short)d.S8(LoopY));
                    return;
                }
            }
        }

        short count = d.S16(Int16Math.U(CandCount + 2 * p));
        c?.Charge(2 + 8 + 2 + 5); // loop start, last loop test, test of no candidate, return
        for (short si = 0; si <= Int16Math.S(count - 1); si++)
        {
            c?.Charge(9 + 1 + 9); // loop test with its jump, increment, free test
            int baseAt = Int16Math.U(Int16Math.S(p * 54) + si);
            sbyte lx = d.S8(Int16Math.U(CandX + baseAt));
            d.Set(LoopX, lx);
            if ((byte)lx == 0xFF)
            {
                c?.Charge(1);
                continue;
            }
            d.Set(LoopY, d.S8(Int16Math.U(CandY + baseAt)));
            if (c is not null) c.Charge(9 + DistanceCost(d) + 7);
            short dist = Distance(d);
            if (dist > bestDist)
            {
                c?.Charge(1);
                continue; // keep nearest
            }
            sbyte kind = d.S8(Int16Math.U(CandKind + baseAt));
            bool ok;
            if (kind == 3)
                ok = d.S16(Int16Math.U(Rockets + 2 * p)) != 0;
            else
            {
                int wareAt = Int16Math.U(Int16Math.S(p * 8) + Int16Math.S(d.S8(Int16Math.U(KindWare2 + kind)) * 2));
                ok = d.S16(Int16Math.U(Stock + wareAt)) >= d.S8(LimitHigh);
            }
            c?.Charge(10 + (kind == 3 ? (ok ? 6 : 7) : 16));
            if (!ok) continue;
            c?.Charge(2);
            if (d.U8(TimeLimit) == 1)
            {
                c?.Charge(7);
                if (d.S16(Int16Math.U(TimeLeft + 2 * p)) < dist)
                {
                    c?.Charge(1);
                    continue;
                }
            }
            c?.Charge(23);
            bestDist = unchecked((sbyte)dist);
            d.Set(Int16Math.U(TargetX + 2 * p), (short)d.S8(LoopX));
            d.Set(Int16Math.U(TargetY + 2 * p), (short)d.S8(LoopY));
            d.Set(Int16Math.U(CandIndex + 2 * p), si);
        }

        if (bestDist == 0x64)
        {
            c?.Charge(22);
            d.Set(Int16Math.U(TargetX + 2 * p), (short)d.S8(Int16Math.U(HqX + p)));
            d.Set(Int16Math.U(TargetY + 2 * p), (short)d.S8(Int16Math.U(HqY + p)));
        }
    }

    // ---- 135D:0480 – start choice (mode 5) ------------------------------------------------------------------------

    // [ORIGINAL] 135D:0480
    // [ORIGINAL] 135D:0480 instruction count: 4 to the test; no free field 23, else 1 + 05AF + 24; 2 for the return
    private static void ChooseStart(Dgroup d, LogicCost? c)
    {
        int p = P(d);
        if (d.U8(FreeFields) == 0)
        {
            c?.Charge(4 + 23 + 2);
            d.Set(Int16Math.U(TargetX + 2 * p), (short)d.S8(Int16Math.U(HqX + p)));
            d.Set(Int16Math.U(TargetY + 2 * p), (short)d.S8(Int16Math.U(HqY + p)));
            return;
        }
        c?.Charge(4 + 1 + 24 + 2);
        ChooseFreeAdjacent(d, c);
        d.Set(Int16Math.U(TargetX + 2 * p), d.S16(Int16Math.U(PickX + 2 * p)));
        d.Set(Int16Math.U(TargetY + 2 * p), d.S16(Int16Math.U(PickY + 2 * p)));
    }

    // ---- 135D:05AF – best free (adjacent) field -------------------------------------------------------------------

    // [ORIGINAL] 135D:05AF
    // [ORIGINAL] 135D:05AF instruction count: 8 to the loops; per row 7 for the test and 2, per field 7 for the test and 1 for
    // the increment, 11 to the owner test, 5 to the mode test, without mode 5 7 + 0609:100F + 4 (none: 1 more), 1 + 06A1 + 4
    // (lower: 1 more), 2 + 0263 + 1 + 4 (equal score: 3; farther: 1 more), 21 for the store; 6 for the last field test and 1
    // per row end, 6 for the last row test; 4 (none found) or 3, and 10 for the result and the return
    private static void ChooseFreeAdjacent(Dgroup d, LogicCost? c)
    {
        int p = P(d);
        sbyte bestDist = 0x64;
        short bestScore = -100;
        short cols = d.S16(Columns), rows = d.S16(Rows);
        c?.Charge(8 + 6 + 10);
        for (short y = 0; y <= Int16Math.S(rows - 1); y++)
        {
            c?.Charge(7 + 2 + 6 + 1);
            d.Set(LoopY, (sbyte)y);
            for (short x = 0; x <= Int16Math.S(cols - 1); x++)
            {
                c?.Charge(7 + 1 + 11);
                d.Set(LoopX, (sbyte)x);
                if (d.U8(Int16Math.U(Owner + Cell(x, y))) != 0xFF) continue;
                c?.Charge(5);
                if (d.U8(Int16Math.U(Mode + p)) != 5)
                {
                    if (c is not null) c.Charge(7 + PlantingAiHelpers.HasOwnNeighbourCost(d, x, y) + 4);
                    if (!PlantingAiHelpers.HasOwnNeighbour(d, x, y))
                    {
                        c?.Charge(1);
                        continue;
                    }
                }
                c?.Charge(1 + 4);
                sbyte score = unchecked((sbyte)ScoreField(d, c));
                if (score < bestScore)
                {
                    c?.Charge(1);
                    continue;
                }
                if (c is not null) c.Charge(2 + DistanceCost(d) + 1 + 4);
                sbyte dist = unchecked((sbyte)Distance(d));
                if (score == bestScore)
                {
                    c?.Charge(3);
                    if (dist > bestDist)
                    {
                        c?.Charge(1);
                        continue;
                    }
                }
                c?.Charge(21);
                d.Set(Int16Math.U(PickX + 2 * p), x);
                d.Set(Int16Math.U(PickY + 2 * p), y);
                bestScore = score;
                bestDist = dist;
            }
        }
        d.Set(LoopX, (sbyte)cols);
        d.Set(LoopY, (sbyte)rows);
        c?.Charge(bestScore == -100 ? 4 : 3);
        d.Set(Int16Math.U(NoneFound + p), (byte)(bestScore == -100 ? 1 : 0));
    }

    // ---- 135D:06A1 – field score -----------------------------------------------------------------------------------

    // [ORIGINAL] 135D:06A1
    // [ORIGINAL] 135D:06A1 instruction count: 8 to the test of the field count, with at most 3 fields 11 to the quality test
    // (quality 3: 2), else 26; 10 + 11 with 1 or 4 for each edge distance; 133 for the eight calls of 0851 and the return
    private static int ScoreField(Dgroup d, LogicCost? c)
    {
        int p = P(d);
        short x = d.S8(LoopX), y = d.S8(LoopY);
        int cell = Cell(x, y);
        sbyte baseV;
        if (c is not null)
        {
            bool few = d.U8(Int16Math.U(OwnedFields + p)) <= 3;
            c.Charge(8 + (few ? 11 : 0) + (few && d.S8(Int16Math.U(FieldQuality + cell)) == 3 ? 2 : 26)
                     + 10 + 11 + (Int16Math.Div(d.S16(Columns), 2) > x ? 1 : 4) + (Int16Math.Div(d.S16(Rows), 2) > y ? 1 : 4) + 133);
        }
        if (d.U8(Int16Math.U(OwnedFields + p)) <= 3 && d.S8(Int16Math.U(FieldQuality + cell)) == 3)
            baseV = 0;
        else
        {
            short q = d.S8(Int16Math.U(FieldQuality + cell));
            int qt = Int16Math.U(Int16Math.S(d.S16(Int16Math.U(WantKind + 2 * p)) * 4) + q);
            baseV = unchecked((sbyte)(d.S8(Int16Math.U(QualityTable + qt)) * 3));
        }
        byte sum = unchecked((byte)Neighbour(d, c, Int16Math.S(x + 1), y));            // right
        sum = unchecked((byte)(sum + (byte)Neighbour(d, c, Int16Math.S(x - 1), y)));   // left
        sum = unchecked((byte)(sum + (byte)Neighbour(d, c, x, Int16Math.S(y + 1))));   // down
        sum = unchecked((byte)(sum + (byte)Neighbour(d, c, x, Int16Math.S(y - 1))));   // up
        sum = unchecked((byte)(sum + (byte)Int16Math.Div(Neighbour(d, c, Int16Math.S(x + 1), Int16Math.S(y + 1)), 2)));
        sum = unchecked((byte)(sum + (byte)Int16Math.Div(Neighbour(d, c, Int16Math.S(x + 1), Int16Math.S(y - 1)), 2)));
        sum = unchecked((byte)(sum + (byte)Int16Math.Div(Neighbour(d, c, Int16Math.S(x - 1), Int16Math.S(y + 1)), 2)));
        sum = unchecked((byte)(sum + (byte)Int16Math.Div(Neighbour(d, c, Int16Math.S(x - 1), Int16Math.S(y - 1)), 2)));
        return Int16Math.S(baseV + unchecked((sbyte)sum));
    }

    // ---- 135D:0851 – neighbour contribution ------------------------------------------------------------------------

    // [ORIGINAL] 135D:0851 instruction count: 18 + 0609:10A7 to the inside test; outside 5, free 7, own 11, in mode 5 16,
    // a human's field 19, a computer's 18 (result and return included)
    private static short Neighbour(Dgroup d, LogicCost? c, short x, short y)
    {
        if (c is not null)
        {
            sbyte o = d.S8(Int16Math.U(Owner + Cell(x, y)));
            c.Charge(18 + FieldGrid.InsideCost(d, x, y) + (!FieldGrid.Inside(d, x, y) ? 5 : o == -1 ? 7 : d.S8(CurrentPlayer) == o ? 11
                : d.U8(Int16Math.U(Mode + P(d))) == 5 ? 16 : d.U8(Int16Math.U(IsComputer + (o & 0xFFFF))) == 0 ? 19 : 18));
        }
        return Neighbour(d, x, y);
    }

    // [ORIGINAL] 135D:0851
    private static short Neighbour(Dgroup d, short x, short y)
    {
        sbyte s = d.S8(Int16Math.U(Owner + Cell(x, y)));
        if (!FieldGrid.Inside(d, x, y)) return 0;
        if (s == -1) return 0;
        if (d.S8(CurrentPlayer) == s) return 0;
        if (d.U8(Int16Math.U(Mode + P(d))) == 5) return -1;
        if (d.U8(Int16Math.U(IsComputer + (s & 0xFFFF))) == 0) return Int16Math.S(d.S16(ComputerIq) + 3);
        return 0;
    }

    // ---- 135D:0935 – append a candidate (from 0609:0961 in 07D6, mode 3 after buying a field) -----------------------

    /// <summary>Instructions of 135D:0935 for the data segment before the call (computing time, #429).</summary>
    // [ORIGINAL] 135D:0935 instruction count: 33 to the marked-player test, 5 to the Fat Mike test, 7 to the rocket count test;
    // on the rocket path 3 + 11 to the quality test (not 3: 2 for a rocket base); else 19 to the yield test (none: 1 + 4),
    // 2; 12 to the kind test (same: 1), 26 for the append; 4 for the return
    public static long CommitCandidateCost(Dgroup d)
    {
        int p = P(d);
        sbyte want = unchecked((sbyte)d.U16(Int16Math.U(WantKind + 2 * p)));
        short lx = unchecked((sbyte)d.U16(Int16Math.U(PickX + 2 * p))), ly = unchecked((sbyte)d.U16(Int16Math.U(PickY + 2 * p)));
        int cell = Cell(lx, ly);
        long n = 33;
        bool rocketPath = d.U8(CurrentPlayer) == d.U8(Marker4580);
        if (!rocketPath)
        {
            n += 5;
            rocketPath = d.U8(Int16Math.U(FatMike + p)) == 1;
            if (!rocketPath)
            {
                n += 7;
                rocketPath = d.S8(Int16Math.U(T2EEA + Int16Math.U(p << 2))) < 2;
            }
        }
        sbyte cl;
        if (rocketPath && (n += 3 + 11) > 0 && d.S8(Int16Math.U(FieldQuality + cell)) != 3)
        {
            n += 2;
            cl = 3;
        }
        else
        {
            n += 19;
            short q = d.S8(Int16Math.U(FieldQuality + cell));
            if (d.S8(Int16Math.U(QualityTable + Int16Math.U(Int16Math.S(((byte)want) * 4) + q))) == 0) return n + 1 + 4;
            n += 2;
            cl = want;
        }
        n += 12;
        return n + (d.S8(Int16Math.U(FieldKind + cell)) == cl ? 1 : 26) + 4;
    }

    /// <summary>135D:0935 – decides the crop for the picked field and appends it to the player's candidate list.</summary>
    // [ORIGINAL] 135D:0935
    public static void CommitCandidate(Dgroup d)
    {
        int p = P(d);
        short si = d.S16(Int16Math.U(CandCount + 2 * p));
        sbyte want = unchecked((sbyte)d.U16(Int16Math.U(WantKind + 2 * p))); // low byte of WantKind
        d.Set(LoopX, unchecked((sbyte)d.U16(Int16Math.U(PickX + 2 * p))));
        d.Set(LoopY, unchecked((sbyte)d.U16(Int16Math.U(PickY + 2 * p))));
        short lx = d.S8(LoopX), ly = d.S8(LoopY);
        int cell = Cell(lx, ly);

        sbyte cl;
        // Rocket path: current player is the marked one, Fat Mike flag set, or DS:2EEA[p*4] < 2.
        bool rocketPath = d.S8(CurrentPlayer) == d.S8(Marker4580)
                          || d.U8(Int16Math.U(FatMike + p)) == 1
                          || d.S8(Int16Math.U(T2EEA + Int16Math.U(p << 2))) < 2;
        if (rocketPath && d.S8(Int16Math.U(FieldQuality + cell)) != 3)
            cl = 3; // rocket
        else
        {
            short q = d.S8(Int16Math.U(FieldQuality + cell));
            // 135D:09D9 (inside 135D:0935) – the quality table is indexed with the wanted kind as an unsigned byte (mov dh,0; shl dx,1 twice)
            int qt = Int16Math.U(Int16Math.S(((byte)want) * 4) + q);
            if (d.S8(Int16Math.U(QualityTable + qt)) == 0) return; // kind yields nothing here
            cl = want;
        }

        if (d.S8(Int16Math.U(FieldKind + cell)) == cl) return; // already that kind
        int listBase = Int16Math.S(p * 54);
        d.Set(Int16Math.U(CandKind + listBase + si), unchecked((byte)cl));
        d.Set(Int16Math.U(CandX + listBase + si), d.U8(LoopX));
        d.Set(Int16Math.U(CandY + listBase + si), d.U8(LoopY));
        d.Set(Int16Math.U(CandCount + 2 * p), Int16Math.S(si + 1));
    }

    // ---- 135D:0AB3 – choose the wanted crop kind (from 0609:0746, end of HQ build 069F) -----------------------------

    /// <summary>Instructions of 135D:0AB3 for the data segment before the call (computing time, #429).</summary>
    // [ORIGINAL] 135D:0AB3 instruction count: 5 + 4 * 5 + 5 * 2 for the sums, 7 to the rows; per row 13 for the test, 7, 12
    // for the last column test and 1; per field 13 for the test and 1 for the increment, 11 + 0609:10A7 (outside: 1), 12 when
    // owned, else 11 + 2 + 3 * 21 + 4 * 2; 12 for the last row test, 11, per kind 2 + 6 (higher: 11) + 1, 2, 3 for the return
    public static long ChooseWantKindCost(Dgroup d)
    {
        int p = P(d);
        Span<sbyte> sums = stackalloc sbyte[4];
        sums.Clear();
        long n = 5 + 4 * 5 + 5 * 2 + 7 + 12 + 11 + 2 + 3;
        short hx = d.S8(Int16Math.U(HqX + p)), hy = d.S8(Int16Math.U(HqY + p));
        for (short y = Int16Math.S(hy - 1); y <= Int16Math.S(hy + 1); y++)
        {
            n += 13 + 7 + 12 + 1;
            for (short x = Int16Math.S(hx - 1); x <= Int16Math.S(hx + 1); x++)
            {
                n += 13 + 1 + 11 + FieldGrid.InsideCost(d, x, y);
                if (!FieldGrid.Inside(d, x, y))
                {
                    n += 1;
                    continue;
                }
                int cell = Cell(x, y);
                if (d.U8(Int16Math.U(Owner + cell)) != 0xFF)
                {
                    n += 12;
                    continue;
                }
                n += 11 + 2 + 3 * 21 + 4 * 2;
                for (int j = 0; j <= 2; j++)
                    sums[j] = unchecked((sbyte)(sums[j] + d.S8(Int16Math.U(QualityTable + Int16Math.S(j * 4) + d.S8(Int16Math.U(FieldQuality + cell))))));
            }
        }
        sbyte best = sums[d.S16(Int16Math.U(WantKind + 2 * p)) & 3];
        for (int j = 0; j <= 2; j++)
        {
            n += 2 + 6 + 1;
            if (sums[j] > best)
            {
                n += 11;
                best = sums[j];
            }
        }
        return n;
    }

    /// <summary>135D:0AB3 – recomputes the wanted kind DS:40F6[p] from the 3x3 field around the HQ (best quality sum).</summary>
    // [ORIGINAL] 135D:0AB3
    public static void ChooseWantKind(Dgroup d)
    {
        int p = P(d);
        Span<byte> sums = stackalloc byte[4];
        sums.Clear();
        d.Set(LoopW, (short)4); // zero loop leaves 45D0 at 4

        short hx = d.S8(Int16Math.U(HqX + p)), hy = d.S8(Int16Math.U(HqY + p));
        for (short y = Int16Math.S(hy - 1); y <= Int16Math.S(hy + 1); y++)
        {
            d.Set(LoopY, (sbyte)y);
            for (short x = Int16Math.S(hx - 1); x <= Int16Math.S(hx + 1); x++)
            {
                d.Set(LoopX, (sbyte)x);
                if (!FieldGrid.Inside(d, x, y)) continue;
                int cell = Cell(x, y);
                if (d.U8(Int16Math.U(Owner + cell)) != 0xFF) continue;
                for (short j = 0; j <= 2; j++)
                {
                    d.Set(LoopW, j);
                    short q = d.S8(Int16Math.U(FieldQuality + cell));
                    int qt = Int16Math.U(Int16Math.S(j * 4) + q);
                    sums[j] = unchecked((byte)(sums[j] + (byte)d.S8(Int16Math.U(QualityTable + qt))));
                }
                d.Set(LoopW, (short)3);
            }
        }
        d.Set(LoopX, (sbyte)Int16Math.S(hx + 2)); // loop variables left behind at their past-end values
        d.Set(LoopY, (sbyte)Int16Math.S(hy + 2));

        byte best = sums[d.S16(Int16Math.U(WantKind + 2 * p)) & 3];
        for (short j = 0; j <= 2; j++)
        {
            d.Set(LoopW, j);
            if (unchecked((sbyte)sums[j]) > unchecked((sbyte)best))
            {
                best = sums[j];
                d.Set(Int16Math.U(WantKind + 2 * p), j);
            }
        }
        d.Set(LoopW, (short)3);
    }
}
