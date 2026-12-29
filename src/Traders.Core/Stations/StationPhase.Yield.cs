using Traders.Core.Events;
using Traders.Core.Field;
using Traders.Core.Rules;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Stations.StationsLayout;

namespace Traders.Core.Stations;

/// <summary>
/// End of the stations phase (docs/routines/1B03_0009_stationen.md, section "Ertrag"): the frame-free parts of 1B03:0705,
/// lost rocket fields 1B03:0E11, weekly bonuses 1B03:0EA9 and the message box 1B03:10EA.
/// </summary>
public sealed partial class StationPhase
{
    /// <summary>1B03:0705 up to its flight loop 08ED: reset (0740), messages (0763), rocket lines (07C4), schedule (0849), list cleared.</summary>
    // part of 1B03:0705 (marker at Flight)
    public IEnumerable<FieldWait> FlightBegin()
    {
        K(3);
        ResetFlight();
        K(1);
        foreach (var w in OccupiedMessages()) yield return w;
        K(1);
        foreach (var w in PrepareRockets()) yield return w;
        K(1);
        ScheduleLaunches();
        K(1);
        ClearList();
    }

    /// <summary>1B03:0705 after its flight loop: pause of 100 retraces, message box cleared, messages for total losses (0DC0).</summary>
    public IEnumerable<FieldWait> FlightEnd()
    {
        K(5);
        foreach (var w in Delay(100)) yield return w;
        K(3);
        foreach (var w in ClearMessageBox()) yield return w;
        K(1);
        foreach (var w in AllLostMessages()) yield return w;
        K(2);
    }

    /// <summary>1B03:0009 after the flight: flash out (0CAC), lost rocket fields (0E11), bonuses (0EA9).</summary>
    public IEnumerable<FieldWait> End()
    {
        K(1);
        foreach (var w in FlashOut()) yield return w;
        K(1);
        RemoveLostFields();
        K(1);
        foreach (var w in Bonuses()) yield return w;
    }

    /// <summary>
    /// 1B03:0E11 – every field in the order x = i mod columns, y = i / columns (DS:2EB0, DS:2F00) up to columns·rows − 1:
    /// a rocket field (kind 3) of a player with lost rockets left becomes empty land of the same owner (0609:10D2(x, y,
    /// owner, −2)) and his count goes down. DS:37AA holds the owner of the last field.
    /// </summary>
    // [ORIGINAL] 1B03:0E11
    // [ORIGINAL] 1B03:0E11 instruction count: 5 and the first test 5; per field jmp 1 and 21, no owner jmp; 5, nothing lost; 11,
    // not a rocket field; 12 with the call of 0609:10D2 and 5; inc and the test 5; 3 to the return
    public void RemoveLostFields()
    {
        K(5 + 5);
        for (short si = 0; Int16Math.S(_d.S16(L.FieldColumns) * _d.S16(L.FieldRows) - 1) >= si; si++)
        {
            K(1 + 21 + 1 + 5);
            short columns = _d.S16(L.FieldColumns);
            _d.Set(L.LoopX, unchecked((byte)Int16Math.Mod(si, columns)));
            _d.Set(L.LoopY, unchecked((byte)Int16Math.Div(si, columns)));
            int cell = At(Int16Math.S(_d.S8(L.LoopX) * 6) + _d.S8(L.LoopY));
            sbyte owner = SByte(L.FieldOwner + cell);
            SetP(owner);
            if (owner == -1)
            {
                K(1);
                continue;
            }
            K(5);
            if (SByte(S.Lost + owner) <= 0) continue;
            K(11);
            if (SByte(L.FieldKind + cell) != 3) continue;
            if (Cost is not null) K(12 + FieldGrid.SetCost(_d, _d.S8(L.LoopX), _d.S8(L.LoopY), owner, -2) + 5);
            FieldGrid.Set(_d, _d.S8(L.LoopX), _d.S8(L.LoopY), owner, -2);
            Inc(S.Lost + owner, -1);
        }
        K(3);
    }

    /// <summary>
    /// 1B03:0EA9 – per player with rocket fields, by rank r (DS:3D42): random(22 − 4r) = 5 with gem trading adds
    /// random(2·gem price factor) + 2 to the gem credit (at most 2000, texts 210…213); random(22 − 4r) = 0 with oil
    /// consumption adds random(20) + 2 oil (at most 40, texts 206…209); random(49 − 6r) = 0 for r &gt; 0 adds random(30) + 100
    /// below 1000 cash, else cash / (10 − r), to the cash (texts 214…224). Each amount is written into its text (2295:0001).
    /// DS:37AA ends at 4.
    /// </summary>
    // [ORIGINAL] 1B03:0EA9
    // [ORIGINAL] 1B03:0EA9 instruction count: 5 and the first test 2; per player jmp 1 and 7, no rocket fields jmp; 11 with
    // random(22 − 4r) and 3; for 5: 2, with gem trading 4 with the random draw, 12 with the call of 2295:0001, 7 with the call
    // of 10EA and 16, above 2000 5; 11 with random(22 − 4r) and 3; for 0: 2, with oil 3 with random(20), 12, 7 and 16, above
    // 40 5; 11 with random(49 − 6r) and 3; not 0: jmp; 5, rank 0: jmp; 7, high word 0: 1 + 2; below 1000 8 with random(30),
    // else 20 with LDIV 0000:4F89 and 2; 27 with the calls of 2295:0001 and 10EA; inc and the test 3; 3 to the return
    public IEnumerable<FieldWait> Bonuses()
    {
        K(5);
        // the loop test, jmp and 7 before every pass, inc after it: a pass with a message has waits in between
        for (SetP(0); P < 4; K(1), SetP(P + 1))
        {
            int p = P;
            K(2 + 1 + 7);
            if (RocketFields(p) == 0)
            {
                K(1);
                continue;
            }
            byte rank = _d.U8(L.Rank + p);
            K(11);
            bool gem = Rand(Int16Math.S(0x16 - (rank << 2))) == 5;
            K(3);
            if (gem)
            {
                K(2);
                gem = _d.U8(L.GemTrading) == 1;
            }
            if (gem)
            {
                K(4);
                short amount = Int16Math.S(Rand(Int16Math.S(_d.S16(L.GemPriceFactor) << 1)) + 2);
                K(12);
                NumberText(amount, 0, 3, S.GemNumberText);
                K(7);
                foreach (var w in Message(S.GemBonusText, 4)) yield return w;
                K(16);
                short credit = Int16Math.S(_d.S16(L.GemCredit + 2 * p) + amount);
                _d.Set(L.GemCredit + 2 * p, credit);
                if (credit > 2000)
                {
                    K(5);
                    _d.Set(L.GemCredit + 2 * p, (short)2000);
                }
            }
            K(11);
            bool oil = Rand(Int16Math.S(0x16 - (rank << 2))) == 0;
            K(3);
            if (oil)
            {
                K(2);
                oil = _d.U8(L.OilConsumption) == 1;
            }
            if (oil)
            {
                K(3);
                short amount = Int16Math.S(Rand(20) + 2);
                K(12);
                NumberText(amount, 0, 3, S.OilNumberText);
                K(7);
                foreach (var w in Message(S.OilBonusText, 4)) yield return w;
                K(16);
                short stock = Int16Math.S(_d.S16(L.Oil + 2 * p) + amount);
                _d.Set(L.Oil + 2 * p, stock);
                if (stock > 40)
                {
                    K(5);
                    _d.Set(L.Oil + 2 * p, (short)40);
                }
            }
            K(11);
            bool cashBonus = Rand(Int16Math.S(0x31 - rank * 6)) == 0;
            K(3);
            if (!cashBonus)
            {
                K(1);
                continue;
            }
            K(5);
            if (rank == 0)
            {
                K(1);
                continue;
            }
            int cash = _d.S32(L.Cash + 4 * p);
            K(7);
            if (cash >> 16 == 0) K(1 + 2);
            else if (cash < 0) K(1);
            int bonus;
            if (cash < 1000)
            {
                K(3);
                bonus = Rand(30) + 100;
                K(5);
            }
            else
            {
                if (Cost is not null) K(20 + LongMath.DivCost(cash, 10 - rank) + 2);
                bonus = LongMath.Div(cash, 10 - rank); // 0000:4F89
            }
            K(10);
            NumberText(Int16Math.S(bonus), Int16Math.S(bonus >> 16), 5, Int16Math.S(_d.S16(S.CashNumberText) + 2),
                _d.S16(S.CashNumberText + 2));
            K(16);
            _d.Set(L.Cash + 4 * p, unchecked(cash + bonus));
            foreach (var w in Message(S.CashBonusText, 11)) yield return w;
            K(1);
        }
        K(2 + 3);
    }

    private void NumberText(short low, short high, short width, int text) =>
        NumberText(low, high, width, _d.S16(text), _d.S16(text + 2));

    /// <summary>2295:0001(low, high, width, text, segment): reported, and kept for the characters of the typed text.</summary>
    // [ORIGINAL] 2295:0001 – IncidentText.FormatNumber
    private void NumberText(short low, short high, short width, short offset, short segment)
    {
        uint number = (uint)(unchecked((ushort)low) | unchecked((ushort)high) << 16);
        IncidentText.FormatNumber(_d, _numbers, number, width, unchecked((ushort)offset), unchecked((ushort)segment));
        Emit(StationCall.NumberText, low, high, width, offset, segment);
    }

    /// <summary>
    /// 1B03:10EA(lines, count) – typed message in the player's colour: lines from the far pointer table, four per box (after
    /// four a pause of 20 retraces and the box cleared), at least one line; then a pause of 50 retraces and the box cleared.
    /// </summary>
    // [ORIGINAL] 1B03:10EA
    // [ORIGINAL] 1B03:10EA instruction count: 6; per line 26 with the call of 0A69:0243, 6; the last jmp; else 5, not the fourth
    // jmp; else 5 with the call of 21FD:0185, pop, pop, call 13EE, xor and jmp; 5 with the call of 21FD:0185, pop, pop, call
    // 13EE, 4 to the return
    public IEnumerable<FieldWait> Message(int table, short count)
    {
        K(6);
        short di = 0, si = 0;
        while (true)
        {
            K(26);
            int at = At(table + 4 * di);
            foreach (var w in TypedText(0x71, Int16Math.S(si * 6 + 0xB4), 0x56, _d.S16(at), _d.S16(At(at + 2)), PlayerColor(P), 5, -1))
                yield return w;
            K(6);
            di++;
            if (di >= count)
            {
                K(1);
                break;
            }
            K(5);
            si++;
            if (si < 4)
            {
                K(1);
                continue;
            }
            K(5);
            foreach (var w in Delay(20)) yield return w;
            K(3);
            foreach (var w in ClearMessageBox()) yield return w;
            K(1 + 1);
            si = 0;
        }
        K(5);
        foreach (var w in Delay(50)) yield return w;
        K(3);
        foreach (var w in ClearMessageBox()) yield return w;
        K(4);
    }
}
