using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Rules;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Stations.StationsLayout;

namespace Traders.Core.Stations;

/// <summary>Station choice 1B03:00D4 and its helpers (docs/routines/1B03_0009_stationen.md, section "Stationswahl").</summary>
public sealed partial class StationPhase
{
    /// <summary>
    /// 1B03:00D4 – new stations (0101), station marks (0153), pirates (01C3), cursors (0201), the choice loop (02C0), hiding
    /// the cursors (15D7) and clearing the message box (13EE). Yields once per frame.
    /// </summary>
    // [ORIGINAL] 1B03:00D4 instruction count: push bp, mov, the eight calls one each, pop bp, retf
    public IEnumerable<FieldWait> Selection()
    {
        K(3);
        foreach (var w in NewStations()) yield return w;
        K(1);
        foreach (var w in DrawStationMarks()) yield return w;
        K(1);
        foreach (var w in PlacePirates()) yield return w;
        K(1);
        foreach (var w in PlaceCursors()) yield return w;
        K(2);
        ClearList();
        foreach (var w in Choose()) yield return w;
        K(1);
        HideCursors();
        K(1);
        foreach (var w in ClearMessageBox()) yield return w;
        K(2);
    }

    /// <summary>
    /// 1B03:0101 – with chance 1/6 the stations are made anew: the three typed lines of text 192, 0E31:023D, a pause of 50
    /// retraces and the message box cleared.
    /// </summary>
    // [ORIGINAL] 1B03:0101
    // [ORIGINAL] 1B03:0101 instruction count: 5 with random(6), pop, or, jz; else jmp; 16 with the call of 0A69:0288, add, call
    // 0E31:023D, 5 with the call of 21FD:0185, pop, pop, call 13EE; pop bp, retf
    public IEnumerable<FieldWait> NewStations()
    {
        K(5);
        bool none = Rand(6) != 0;
        K(3);
        if (none)
        {
            K(1 + 2);
            yield break;
        }
        K(16);
        foreach (var w in TypedLines(0x71, 0xB4, 0x56, S.NewStationsText, Ds, 3, 7, 5)) yield return w;
        K(2);
        NewGame.CreateStations(_d, _random, Cost); // 0E31:023D
        K(5);
        foreach (var w in Delay(50)) yield return w;
        K(3);
        foreach (var w in ClearMessageBox()) yield return w;
        K(2);
    }

    /// <summary>
    /// 1B03:0153 – a mark beside every station with a value: colour 5 for value 10, else the colour of the player named by
    /// the value; then the list on both pages.
    /// </summary>
    // [ORIGINAL] 1B03:0153
    // [ORIGINAL] 1B03:0153 instruction count: 7 and the first test 2; per station 4, without value jmp, else 4 and 2 (value 10)
    // or 5, 17 for the text, then inc and the test 3; 5 with the call of 21FD:060D, 4 after it
    public IEnumerable<FieldWait> DrawStationMarks()
    {
        K(7 + 2);
        ClearList();
        for (int si = 0; si <= 11; si++)
        {
            K(4 + 3);
            short value = _d.S16(L.StationValue + 2 * si);
            if (value == -1)
            {
                K(1);
                continue;
            }
            K(4 + (value == 10 ? 2 : 5) + 17);
            short colour = value == 10 ? (short)5 : Word(S.PlayerColor + 2 * value);
            Emit(StationCall.Text, Int16Math.S(_d.S16(S.StationX + 2 * si) + 0x12), (short)(_d.U8(S.StationY + si) + 9),
                S.StationMarkText, Ds, colour, -1);
        }
        K(1);
        foreach (var w in ListOnBothPages()) yield return w;
        K(4);
    }

    /// <summary>
    /// 1B03:01C3 – with pirate presence ≥ 1 and chance 1/2 the pirates wait at position random(presence − 1) and their ship
    /// is drawn (1257, list on both pages); otherwise DS:546E = −1.
    /// </summary>
    // [ORIGINAL] 1B03:01C3
    // [ORIGINAL] 1B03:01C3 instruction count: 4 to the presence test, 6 with random(2); 10 with random(presence − 1), the calls
    // of 0A96:001B, 1257 and 21FD:060D, then jmp; else 1 for −1; pop bp, retf
    public IEnumerable<FieldWait> PlacePirates()
    {
        K(4);
        bool none = _d.S16(L.PiratePresence) < 1;
        if (!none)
        {
            K(6);
            none = Rand(2) != 0;
        }
        if (none)
        {
            K(1 + 2);
            _d.Set(S.PiratePosition, (sbyte)-1);
            yield break;
        }
        K(4);
        _d.Set(S.PiratePosition, unchecked((byte)Rand(Int16Math.S(_d.S16(L.PiratePresence) - 1))));
        K(4);
        ClearList();
        DrawShip();
        K(1);
        foreach (var w in ListOnBothPages()) yield return w;
        K(1 + 2);
    }

    /// <summary>
    /// 1B03:0201 – all stations free; per player the move delay p·3, the cursor at the kept station (marked taken, frame 1)
    /// or at station 2p (frame 0), the cursor object placed (1617) and the cursor line drawn (0548). DS:37AA ends at 4.
    /// </summary>
    // [ORIGINAL] 1B03:0201
    // [ORIGINAL] 1B03:0201 instruction count: 6 and the first test 2, per station 2 + 2; 3 with the call of 0A96:001B and the
    // first test 2; per player 21, without a kept station 11 with the call of 1617 and 7 after it, with one 6 and 7, the call
    // of 0548 and the increment 2, the test 2 and the jump 1 (not after the last); 5 with the call of 21FD:060D, 4 after it
    public IEnumerable<FieldWait> PlaceCursors()
    {
        K(6 + 2 + 12 * 4 + 3 + 2);
        for (int si = 0; si <= 11; si++) _d.Set(S.Taken + si, (byte)0);
        ClearList();
        for (SetP(0); P < 4; SetP(P + 1))
        {
            int p = P;
            K(1 + 21);
            short di = Word(L.Station + 2 * p);
            _d.Set(At(ControlReader.MoveDelay + 4 * p), (int)Int16Math.S(p * 3));
            if (di == -1)
            {
                K(11);
                _d.Set(At(S.Cursor + 2 * p), Int16Math.S(p * 2));
                PlaceCursorObject();
                K(7);
                _d.Set(At(S.ObjectFrame + Obj(p)), (short)0);
            }
            else
            {
                K(6);
                _d.Set(At(S.Cursor + 2 * p), di);
                PlaceCursorObject();
                K(7);
                _d.Set(At(S.ObjectFrame + Obj(p)), (short)1);
                _d.Set(At(S.Taken + di), (byte)1);
            }
            K(1);
            DrawCursorLine();
            K(1 + 2);
        }
        K(1);
        foreach (var w in ListOnBothPages()) yield return w;
        K(4);
    }

    /// <summary>
    /// 1B03:02C0 – the choice loop: every pass flips, restores the objects, runs and empties the list, animates the ship
    /// lights (12D7(10)), checks the pause, sets the computers' controls (05E7) and reads all controls (0E9E:000E); each player
    /// still choosing moves left or right (0413) or fires: without a station he takes the one under his cursor (04D4), with
    /// one he confirms it (state 2, the mark of text DS:0E40 in his colour) and is done. Ends with 21FD:0665 when all four
    /// confirmed. Yields once per frame (the controls of the next pass come from the host).
    /// </summary>
    // [ORIGINAL] 1B03:02C0 instruction count: 6, the first test 2, per player 7 + 2, jmp 1; per pass the test 2, jmp 1, the call
    // of 21FD:051F, 8 with the calls of 23CD:071C, 0A96:06A8/001B and 12D7, pop, the calls of 21FD:0245, 05E7 and 0E9E:000E,
    // mov, jmp; per player the test 2, jmp 1, 7, done: jmp 1; left 5 + 3 + 2, right 5 + 5 + 3 + 2, fire 5 + 5 + 5 + 6 and 2 (take) or
    // 34 (confirm), none 5 + 5 + 5; inc 1; the last test 2 and 4 with the calls of 0A96:06A8 and 23CD:06E9; at the end the test
    // 2, the call of 21FD:0665 and 3
    public IEnumerable<FieldWait> Choose()
    {
        K(6 + 2 + 4 * (7 + 2) + 1);
        bool[] choosing = [true, true, true, true]; // local byte[4] at bp-6 in the original
        int left = 4;
        for (SetP(0); P < 4; SetP(P + 1)) { }
        while (left != 0)
        {
            K(2 + 1 + 1);
            foreach (var w in Flip()) yield return w;
            K(8);
            Emit(StationCall.RestoreObjects, Page);
            Emit(StationCall.RunList);
            ClearList();
            AnimateLights(10);
            K(1 + 1);
            foreach (var w in Pause()) yield return w;
            K(1);
            SetComputerControls();
            K(1);
            ControlReader.ReadAll(_d, _devices, Cost); // 0E9E:000E
            K(2);
            for (SetP(0); P < 4; SetP(P + 1))
            {
                int p = P;
                K(2 + 1 + 7 + 1);
                if (!choosing[p])
                {
                    K(1);
                    continue;
                }
                K(5);
                if (_d.U8(ControlReader.FlagLeft + p) != 0)
                {
                    K(3);
                    MoveCursor(-1);
                    K(2);
                    continue;
                }
                K(5);
                if (_d.U8(ControlReader.FlagRight + p) != 0)
                {
                    K(3);
                    MoveCursor(1);
                    K(2);
                    continue;
                }
                K(5);
                if (_d.U8(ControlReader.FlagFire + p) != 0)
                {
                    K(6);
                    short station = Word(L.Station + 2 * p);
                    if (station == -1)
                    {
                        K(1);
                        TakeStation();
                        K(1);
                    }
                    else
                    {
                        K(34);
                        _d.Set(At(S.Taken + station), (byte)2);
                        left--;
                        choosing[p] = false;
                        Emit(StationCall.Text, 2, Int16Math.S((p << 3) + 0x0A), S.ConfirmMarkText, Ds,
                            Word(S.RocketColor + 2 * p), -1);
                    }
                }
            }
            K(2 + 4);
            Emit(StationCall.RunList);
            Emit(StationCall.DrawObjects, Page);
        }
        K(2 + 1);
        foreach (var w in LastFrame()) yield return w;
        K(3);
    }

    /// <summary>
    /// 1B03:0413(step) – a kept station is given up (free, cursor frame 0); the cursor moves by the step with wrap 11 → 0 and
    /// 0 → 11, its object follows (1617), sound 16, the line is drawn (0548), and the move delay is 43 − 10·IQ for a computer,
    /// 20 for a human.
    /// </summary>
    // [ORIGINAL] 1B03:0413
    // [ORIGINAL] 1B03:0413 instruction count: 9, 17 for a kept station, 9, above 11 2, else 2 and 1 below 0; 6 with the call of
    // 1617, 5 with the call of 21A7:0054, pop, pop, call 0548, 5; computer 8, human 1; 13 to the return
    public void MoveCursor(short step)
    {
        int p = P;
        K(9);
        short station = Word(L.Station + 2 * p);
        if (station != -1)
        {
            K(17);
            _d.Set(At(S.Taken + station), (byte)0);
            _d.Set(At(L.Station + 2 * p), (short)-1);
            _d.Set(At(S.ObjectFrame + Obj(p)), (short)0);
        }
        short si = Int16Math.S(Word(S.Cursor + 2 * p) + step);
        K(9 + 2 + (si <= 11 && si < 0 ? 1 : 0));
        if (si > 11) si = 0;
        else if (si < 0) si = 11;
        _d.Set(At(S.Cursor + 2 * p), si);
        K(6);
        PlaceCursorObject();
        K(5);
        Sound(0, 0x10);
        K(3);
        DrawCursorLine();
        K(5);
        bool computer = _d.U8(At(L.IsComputer + p)) == 1;
        K((computer ? 8 : 1) + 13);
        short delay = computer ? Int16Math.S(0x2B - _d.S16(L.ComputerIq) * 10) : (short)0x14;
        _d.Set(At(ControlReader.MoveDelay + 4 * p), (int)delay); // cwd
    }

    /// <summary>
    /// 1B03:04D4 – takes the station under the cursor if it is free: kept station, state 1, cursor frame 1, sound 17, line
    /// drawn; a human's fire delay becomes 10000.
    /// </summary>
    // [ORIGINAL] 1B03:04D4
    // [ORIGINAL] 1B03:04D4 instruction count: 10; taken: jmp and 3; else 17 with the call of 21A7:0054, pop, pop, call 0548, 5,
    // human 7, 3 to the return
    public void TakeStation()
    {
        int p = P;
        K(10);
        short si = Word(S.Cursor + 2 * p);
        if (Byte(S.Taken + si) != 0)
        {
            K(1 + 3);
            return;
        }
        K(17);
        _d.Set(At(L.Station + 2 * p), si);
        _d.Set(At(S.Taken + si), (byte)1);
        _d.Set(At(S.ObjectFrame + Obj(p)), (short)1);
        Sound(0, 0x11);
        K(3);
        DrawCursorLine();
        K(5 + 3);
        if (_d.U8(At(L.IsComputer + p)) == 0)
        {
            K(7);
            _d.Set(At(ControlReader.FireDelay + 4 * p), 10000);
        }
    }

    /// <summary>
    /// 1B03:0548 – the player's line in the message box: cleared (141D), the name of the station under the cursor at x 89h and,
    /// for a visited station, the name of its kind at x 71h, both in the player's colour.
    /// </summary>
    // [ORIGINAL] 1B03:0548
    // [ORIGINAL] 1B03:0548 instruction count: 9 with the call of 141D, 28 with the call of 0A69:004D and the visit test, 28 for the
    // kind's name, 3 to the return
    public void DrawCursorLine()
    {
        int p = P;
        K(9);
        short si = Word(S.Cursor + 2 * p);
        ClearCursorLine();
        K(28 + 3);
        short y = Int16Math.S(p * 6 + 0xB4);
        int name = At(S.StationName + 4 * si);
        Emit(StationCall.ShadowText, 0x89, y, _d.S16(name), _d.S16(At(name + 2)), PlayerColor(p), 0, -1, 0);
        if (Byte(L.StationVisited + si) != 1) return;
        K(28);
        int kind = At(S.KindName + 4 * Word(L.StationKind + 2 * si));
        Emit(StationCall.ShadowText, 0x71, y, _d.S16(kind), _d.S16(At(kind + 2)), PlayerColor(p), 0, -1, 0);
    }

    /// <summary>1B03:05E7 – every computer player fires when his cursor is on the best station (0632), else steps right.</summary>
    // [ORIGINAL] 1B03:05E7
    // [ORIGINAL] 1B03:05E7 instruction count: 4 and the first test 2; per player 5, a computer 9 with the call of 0632, 2 (fire) or
    // 1 (right) and 6; inc and the test 3; 2 to the return
    public void SetComputerControls()
    {
        K(4 + 2);
        for (SetP(0); P < 4; SetP(P + 1))
        {
            int p = P;
            K(5 + 3);
            if (_d.U8(L.IsComputer + p) != 1) continue;
            K(9);
            bool fire = BestStation() == Word(S.Cursor + 2 * p);
            K((fire ? 2 : 1) + 6);
            byte bits = fire ? (byte)ControlBits.Fire : (byte)ControlBits.Right;
            _d.Set(ControlReader.Bits + p, bits);
        }
        K(2);
    }

    /// <summary>
    /// 1B03:0632 – the computer's choice: from the cursor on, twelve stations (wrapping above 11) are scored, skipping
    /// confirmed ones and ones taken by another player unless the value names the player: not visited 3, kind 0 → 1, kind k →
    /// 2k + 3; value −1 adds 10, the player's own value 9, a value of another computer negates the score. The first station
    /// with the highest score above −1000 wins.
    /// </summary>
    // [ORIGINAL] 1B03:0632
    // [ORIGINAL] 1B03:0632 instruction count: 13; per station the test 2 and jmp 1, 2 (1 more above 11), 6; confirmed: jmp and
    // inc, inc 2; taken: 2 + 4 (+ 6 when the value is not the player's), skipped: jmp; the score 2, not visited 2, kind 0 4 + 2,
    // else 4 + 5; 3, value −1 4, the player's 4 + 4, else 4 + 3 (+ 3 for a computer); 2, not better 1, better 2; inc, inc 2;
    // the last test 2, 2 and 5 to the return
    public short BestStation()
    {
        int p = P;
        K(13);
        short best = -1000, bestIndex = 0; // [APPROX] bestIndex: uninitialised stack word in the original, always set in play
        short si = Word(S.Cursor + 2 * p);
        for (int cx = 0; cx <= 11; cx++, si++)
        {
            K(2 + 1 + 2 + 6 + 2);
            if (si > 11)
            {
                K(1);
                si = 0;
            }
            short dx = Word(L.StationValue + 2 * si);
            byte taken = Byte(S.Taken + si);
            if (taken == 2)
            {
                K(1);
                continue;
            }
            K(2);
            if (taken == 1)
            {
                K(4);
                if (p != dx)
                {
                    K(6);
                    if (Word(L.Station + 2 * p) != si)
                    {
                        K(1);
                        continue;
                    }
                }
            }
            K(2);
            short di;
            if (Byte(L.StationVisited + si) == 0)
            {
                K(2);
                di = 3;
            }
            else
            {
                short kind = Word(L.StationKind + 2 * si);
                K(4 + (kind == 0 ? 2 : 5));
                di = kind == 0 ? (short)1 : Int16Math.S((kind << 1) + 3);
            }
            K(3);
            if (dx == -1)
            {
                K(4);
                di = Int16Math.S(di + 10);
            }
            else if (p == dx)
            {
                K(4 + 4);
                di = Int16Math.S(di + 9);
            }
            else
            {
                K(4 + 3);
                if (Byte(L.IsComputer + dx) == 1)
                {
                    K(3);
                    di = Int16Math.S(-di);
                }
            }
            K(2);
            if (di <= best)
            {
                K(1);
                continue;
            }
            K(2);
            bestIndex = si;
            best = di;
        }
        K(2 + 2 + 5);
        return bestIndex;
    }

    /// <summary>1B03:1617 – the player's cursor object at the station under his cursor: x of the station, y − 2.</summary>
    // [ORIGINAL] 1B03:1617
    // [ORIGINAL] 1B03:1617 instruction count: 31 (the last 6 lie behind the segment's end, 1C68:0000)
    public void PlaceCursorObject()
    {
        K(31);
        int p = P;
        short si = Word(S.Cursor + 2 * p);
        _d.Set(At(S.ObjectX + Obj(p)), Word(S.StationX + 2 * si));
        _d.Set(At(S.ObjectY + Obj(p)), Int16Math.S(Byte(S.StationY + si) - 2));
    }

    /// <summary>1B03:15D7 – the four cursor objects hidden (DS:37AA ends at 4), both pages restored and redrawn.</summary>
    // [ORIGINAL] 1B03:15D7
    // [ORIGINAL] 1B03:15D7 instruction count: 4 and the first test 2; per player 6 with the call of 21AF:045E and the test 2; 10
    // with the calls of 23CD:071C and 0B67:01D4/0206 to the return
    public void HideCursors()
    {
        K(4 + 2 + 4 * (6 + 2) + 10);
        for (SetP(0); P < 4; SetP(P + 1)) HideObject(P);
        Emit(StationCall.RestoreObjects, Page);
        Emit(StationCall.DrawOnShownPage);
        Emit(StationCall.RestoreObjects, ShownPage);
        Emit(StationCall.DrawOnHiddenPage);
    }

    /// <summary>1B03:141D – clears the player's line of the message box (blit 60h × 6 from the atlas).</summary>
    // [ORIGINAL] 1B03:141D
    // [ORIGINAL] 1B03:141D instruction count: 26 with the call of 0A96:0030
    public void ClearCursorLine()
    {
        K(26);
        short y = Int16Math.S(P * 6 + 0xAF);
        Emit(StationCall.Blit, 0x70, y, 0x60, 6, 0x70, y);
    }

    /// <summary>1B03:13EE – clears the message box on both pages.</summary>
    // [ORIGINAL] 1B03:13EE
    // [ORIGINAL] 1B03:13EE instruction count: 18 with the calls of 0A96:001B, 0030 and 21FD:060D, pop bp, retf
    public IEnumerable<FieldWait> ClearMessageBox()
    {
        K(18);
        ClearList();
        Emit(StationCall.Blit, 0x70, 0xAF, 0x60, 0x19, 0x70, 0xAF);
        foreach (var w in ListOnBothPages()) yield return w;
        K(2);
    }
}
