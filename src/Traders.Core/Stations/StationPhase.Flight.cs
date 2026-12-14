using Traders.Core.Field;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Stations.StationsLayout;

namespace Traders.Core.Stations;

/// <summary>
/// Rocket flight 1B03:0705 without its frame loop (docs/routines/1B03_0009_stationen.md, section "Raketenflug"): setup,
/// messages, launch schedule, flight curve, pirate state machine and attack decision, ship drawing and palette flash. The
/// frame loop 1B03:08ED with the hit test 1B03:0BE7 reads the drawn page (rule page, StationPhase.Pixels.cs).
/// </summary>
public sealed partial class StationPhase
{
    /// <summary>1B03:0740 – flight state reset: no rocket flying or attacked, pirates waiting, no flash.</summary>
    // [ORIGINAL] 1B03:0740 instruction count: 10
    public void ResetFlight()
    {
        K(10);
        _d.Set(S.Flying, (byte)0);
        _d.Set(S.RocketTotal, (byte)0);
        _d.Set(S.Attacked, (sbyte)-1);
        _d.Set(S.PirateState, (byte)0);
        _d.Set(S.PiratesReady, (byte)0);
        _d.Set(S.Flash, (byte)0);
    }

    /// <summary>
    /// 1B03:0763 – a player whose station value names another player (not −1, not himself) gets the four lines of text 195
    /// and DS:546A = 1, every other player 0. The value is read at DS:348A + 2·station, also for station −1.
    /// </summary>
    // [ORIGINAL] 1B03:0763
    // [ORIGINAL] 1B03:0763 instruction count: 5 and the first test 2; per player 9, 4 when the value is not −1, 6 with the call of
    // 10EA and 6, else 4; inc and the test 3; 3 to the return
    public IEnumerable<FieldWait> OccupiedMessages()
    {
        K(5);
        // the loop test before every pass, inc after it: a pass with a message has waits in between
        for (SetP(0); P < 4; K(1), SetP(P + 1))
        {
            int p = P;
            K(2 + 9);
            short si = Word(L.StationValue + 2 * Word(L.Station + 2 * p));
            if (si != -1) K(4);
            if (si != -1 && p != si)
            {
                K(6);
                foreach (var w in Message(S.OccupiedText, 4)) yield return w;
                K(6);
                _d.Set(S.Occupied + p, (byte)1);
            }
            else
            {
                K(4);
                _d.Set(S.Occupied + p, (byte)0);
            }
        }
        K(2 + 3);
    }

    /// <summary>
    /// 1B03:07C4 – per player: launched and lost counts 0, the rocket fields added to the total, text 225 and the lost count
    /// (0D75) in his line; list on both pages. DS:37AA ends at 4.
    /// </summary>
    // [ORIGINAL] 1B03:07C4
    // [ORIGINAL] 1B03:07C4 instruction count: 5 and the first test 2; per player 39 with the calls of 0A69:004D and 0D75, inc and
    // the test 3; the call of 21FD:060D, pop bp, retf
    public IEnumerable<FieldWait> PrepareRockets()
    {
        K(5 + 2);
        ClearList();
        for (SetP(0); P < 4; SetP(P + 1))
        {
            int p = P;
            K(39 + 3);
            _d.Set(S.Launched + p, (byte)0);
            _d.Set(S.Lost + p, (byte)0);
            _d.Set(S.RocketTotal, unchecked((byte)(_d.U8(S.RocketTotal) + (byte)RocketFields(p))));
            Emit(StationCall.ShadowText, 0x71, Int16Math.S(p * 6 + 0xB4), _d.S16(S.LostHeaderText), _d.S16(S.LostHeaderText + 2),
                PlayerColor(p), 0, -1, 0);
            DrawLostCount();
        }
        K(1);
        foreach (var w in ListOnBothPages()) yield return w;
        K(2);
    }

    /// <summary>
    /// 1B03:0849 – launch schedule: from player random(3) on, round robin over the players with rockets left to schedule,
    /// rocket k gets start delay −5k (progress 0, −5, −10 …), target x random(299) + 10 and its owner; DS:53B4 counts the
    /// rockets in flight.
    /// </summary>
    // [ORIGINAL] 1B03:0849
    // [ORIGINAL] 1B03:0849 instruction count: 7 with random(3), 4 and the first test 3; per pass jmp 1 and 13, a rocket 9 with
    // random(299) and 22, 5 (1 more past player 3) and the test 3; 3 to the return
    public void ScheduleLaunches()
    {
        short si = 0;
        K(7);
        SetP((byte)Rand(3));
        K(4 + 3);
        _d.Set(S.RocketIndex, (byte)0);
        while (_d.S8(S.RocketIndex) < _d.S8(S.RocketTotal))
        {
            int p = P;
            K(1 + 13 + 5 + 3);
            if (RocketFields(p) > SByte(S.Launched + p))
            {
                int k = _d.S8(S.RocketIndex);
                K(9 + 22);
                _d.Set(At(S.Progress + 2 * k), si);
                si = Int16Math.S(si - 5);
                _d.Set(At(S.Target + 2 * k), Int16Math.S(Rand(0x12B) + 0x0A));
                _d.Set(At(S.Owner + k), unchecked((byte)p));
                Inc(S.Launched + p);
                Inc(S.Flying);
                Inc(S.RocketIndex);
            }
            sbyte next = unchecked((sbyte)(P + 1));
            if (next > 3) K(1);
            SetP(next > 3 ? 0 : next);
        }
        K(3);
    }

    private void Inc(int offset, int delta = 1) => _d.Set(At(offset), unchecked((byte)(Byte(offset) + delta)));

    /// <summary>
    /// 1B03:0CCF(target, progress) – position of a rocket on its curve from the player's station (x + 8, y + 7) to the target
    /// at the top: x = start + curve[t]·10 / (10000 / (target − start)) (a target equal to the start is moved left by one),
    /// at least 0; y = C7h − curve[59h − t]·10 / (10000 / (C7h − start y)). 16-bit products, signed divisions.
    /// </summary>
    // [ORIGINAL] 1B03:0CCF
    // [ORIGINAL] 1B03:0CCF instruction count: 28, 1 when the target is the start, 20, 1 below 0, 24
    public void RocketPosition(short target, short progress)
    {
        K(28 + 20 + 24);
        int p = P;
        short station = Word(L.Station + 2 * p);
        short si = Int16Math.S(Word(S.StationX + 2 * station) + 8);
        short startY = (short)(Byte(S.StationY + station) + 7);
        const short di = 0xC7;
        short cx = target;
        if (cx == si)
        {
            K(1);
            cx--;
        }
        short a = Int16Math.S(Word(S.FlightCurve + 2 * progress) * 10);
        short x = Int16Math.S(si + Int16Math.Div(a, Int16Math.Div(10000, Int16Math.S(cx - si))));
        _d.Set(S.RocketX, x);
        if (_d.S16(S.RocketX) < 0)
        {
            K(1);
            _d.Set(S.RocketX, (short)0);
        }
        short b = Int16Math.S(Word(S.FlightCurve + 2 * Int16Math.S(0x59 - progress)) * 10);
        _d.Set(S.RocketY, Int16Math.S(di - Int16Math.Div(b, Int16Math.Div(10000, Int16Math.S(di - startY)))));
    }

    /// <summary>
    /// 1B03:0A62 – pirate ship, once per flight frame. Waiting (state 0) with pirates present and no rocket attacked, the
    /// ship starts with chance 1/DS:0D14[position]. Then the state counts up; on 2 the lights and the ship's second place,
    /// on 8 the first place again, on 11 with chance 1/10 the pirates are shot down (wreck, flash 7, sound 13h, no pirates
    /// any more, state 0) or else the gun fires (sound 14h), on 14 the gun is drawn back, on 17 the pirates are ready to
    /// attack and the state returns to 0.
    /// </summary>
    // [ORIGINAL] 1B03:0A62
    // [ORIGINAL] 1B03:0A62 instruction count: 4; waiting: 2, no pirates jmp; 2, a rocket attacked jmp; 10 with the random draw,
    // jmp or 2; else 9, outside the table jmp, 2 for the table jump: 0 9 with the calls of 131B and 1345, 6 5 with 1345, 9 6 with
    // random(10) and 20 (wreck: 128D, 131B, 13C9, 21A7:0054) or 11 (gun: 139D, 21A7:0054) and jmp, 12 5 with 139D, 15 3;
    // pop bp, retf
    public void PirateStep()
    {
        K(4 + 2);
        if (_d.S8(S.PirateState) == 0)
        {
            K(2);
            sbyte position = _d.S8(S.PiratePosition);
            if (position == -1)
            {
                K(1);
                return;
            }
            K(2);
            if (_d.S8(S.Attacked) != -1)
            {
                K(1);
                return;
            }
            K(7);
            bool start = Rand((short)Byte(S.PirateChance + position)) == 0;
            K(3);
            if (!start)
            {
                K(1);
                return;
            }
            K(2);
            _d.Set(S.PirateState, (byte)1);
            return;
        }
        sbyte state = unchecked((sbyte)(_d.S8(S.PirateState) + 1));
        _d.Set(S.PirateState, state);
        K(9);
        if ((ushort)(state - 2) > 15)
        {
            K(1);
            return;
        }
        K(2);
        switch (state - 2) // jump table at 1B03:0B5A, unsigned index 0…15
        {
            case 0:
                K(3);
                DrawLights(5);
                K(4);
                DrawShipAt(1);
                K(2);
                break;
            case 6:
                K(3);
                DrawShipAt(0);
                K(2);
                break;
            case 9:
                K(3);
                bool down = Rand(10) == 0;
                K(3);
                if (down)
                {
                    K(3);
                    DrawShipPart(1);
                    K(4);
                    DrawLights(4);
                    K(2);
                    DrawWreck();
                    K(6);
                    _d.Set(S.Flash, (byte)7);
                    Sound(2, 0x13);
                    K(5);
                    _d.Set(S.PiratePosition, (sbyte)-1);
                    _d.Set(S.PirateState, (byte)0);
                }
                else
                {
                    K(3);
                    DrawGun(1);
                    K(6);
                    Sound(1, 0x14);
                    K(2);
                }
                K(1);
                break;
            case 12:
                K(3);
                DrawGun(0);
                K(2);
                break;
            case 15:
                K(3);
                _d.Set(S.PiratesReady, (byte)1);
                _d.Set(S.PirateState, (byte)0);
                break;
        }
    }

    /// <summary>
    /// 1B03:0B7A – attack decision for rocket DS:53AC of player DS:37AA. A player marked by 0763 is attacked whenever nothing
    /// else is attacked and the ship waits; without pirates every rocket is attacked with chance 1/5000 under the same
    /// conditions; with pirates only after they got ready (0A62 state 17). Only rockets up to y BEh are hit: explosion frame 0,
    /// the rocket becomes the attacked one, sound 15h, ready flag cleared.
    /// </summary>
    // [ORIGINAL] 1B03:0B7A
    // [ORIGINAL] 1B03:0B7A instruction count: 7; not marked 2, without pirates 6 with random(5000); waiting: 2, attacked jmp, 2,
    // pirates moving jmp, else jmp; not waiting: 2, not ready jmp; 2, too low jmp; 8 with the call of 21A7:0054 and 3; pop bp,
    // retf
    public void AttackDecision()
    {
        K(7 + 2);
        bool waitingAttack;
        if (Byte(S.Occupied + P) == 1) waitingAttack = true;
        else
        {
            K(2);
            if (_d.S8(S.PiratePosition) != -1) waitingAttack = false;
            else
            {
                K(3);
                waitingAttack = Rand(5000) == 0;
                K(3);
            }
        }
        if (waitingAttack)
        {
            K(2);
            if (_d.S8(S.Attacked) != -1)
            {
                K(1);
                return;
            }
            K(2);
            if (_d.S8(S.PirateState) > 0)
            {
                K(1);
                return;
            }
            K(1);
        }
        else
        {
            K(2);
            if (_d.U8(S.PiratesReady) == 0)
            {
                K(1);
                return;
            }
        }
        K(2);
        if (_d.S16(S.RocketY) > 0xBE)
        {
            K(1);
            return;
        }
        K(8);
        _d.Set(S.ExplosionFrame, (byte)0);
        _d.Set(S.Attacked, _d.U8(S.RocketIndex));
        Sound(2, 0x15);
        K(3);
        _d.Set(S.PiratesReady, (byte)0);
    }

    /// <summary>1B03:0C89 – one step of the palette flash: while DS:546F > 0 it counts down and the palette moves to grey 777h.</summary>
    // [ORIGINAL] 1B03:0C89
    // [ORIGINAL] 1B03:0C89 instruction count: 4, none jmp; 8 with the call of 21FD:03EB and pop, pop; pop bp, retf
    public IEnumerable<FieldWait> FlashStep()
    {
        K(4);
        if (_d.S8(S.Flash) <= 0)
        {
            K(1 + 2);
            yield break;
        }
        K(8);
        sbyte f = unchecked((sbyte)(_d.S8(S.Flash) - 1));
        _d.Set(S.Flash, f);
        foreach (var w in PaletteStep(0x777, f)) yield return w;
        K(2 + 2);
    }

    /// <summary>1B03:0CAC – ten flash steps with four retraces each (the flash fades out after the flight).</summary>
    // [ORIGINAL] 1B03:0CAC
    // [ORIGINAL] 1B03:0CAC instruction count: 5 and the first test 2; per step push cs, call 0C89, 5 with the call of 21FD:0185,
    // pop, pop, inc and the test 2; 3 to the return
    public IEnumerable<FieldWait> FlashOut()
    {
        K(5 + 2);
        for (int i = 0; i < 10; i++)
        {
            K(2);
            foreach (var w in FlashStep()) yield return w;
            K(5);
            foreach (var w in Delay(4)) yield return w;
            K(3 + 2);
        }
        K(3);
    }

    /// <summary>1B03:0D75 – the player's lost count (3 digits) at x ADh of his line.</summary>
    // [ORIGINAL] 1B03:0D75
    // [ORIGINAL] 1B03:0D75 instruction count: 3 with the call of 1454, 33 with the call of 0A69:011B to the return
    public void DrawLostCount()
    {
        int p = P;
        K(3 + 33);
        ClearLostCount();
        short lost = SByte(S.Lost + p);
        Emit(StationCall.ShadowNumber, 0xAD, Int16Math.S(p * 6 + 0xB4), lost, (short)(lost < 0 ? -1 : 0), 3, PlayerColor(p), 0, -1, 0);
    }

    /// <summary>1B03:1454 – clears the lost count of the player's line (blit 10h × 6).</summary>
    // [ORIGINAL] 1B03:1454
    // [ORIGINAL] 1B03:1454 instruction count: 26 with the call of 0A96:0030
    public void ClearLostCount()
    {
        K(26);
        short y = Int16Math.S(P * 6 + 0xAF);
        Emit(StationCall.Blit, 0xB0, y, 0x10, 6, 0xB0, y);
    }

    /// <summary>1B03:0DC0 – a player who lost more than three rockets and all of his rocket fields gets the seven lines of text 199.</summary>
    // [ORIGINAL] 1B03:0DC0
    // [ORIGINAL] 1B03:0DC0 instruction count: 4 and the first test 2; per player 5, more than three 13, all 6 with the call of
    // 10EA and 1; inc and the test 3; pop bp, retf
    public IEnumerable<FieldWait> AllLostMessages()
    {
        K(4);
        // the loop test before every pass, inc after it: a pass with a message has waits in between
        for (SetP(0); P < 4; K(1), SetP(P + 1))
        {
            int p = P;
            K(2 + 5);
            sbyte lost = SByte(S.Lost + p);
            if (lost <= 3) continue;
            K(13);
            if (RocketFields(p) != lost) continue;
            K(6);
            foreach (var w in Message(S.AllLostText, 7)) yield return w;
            K(1);
        }
        K(2 + 2);
    }

    /// <summary>
    /// 1B03:12D7(period) – ship lights: with pirates and the ship at its first place the counter counts up; at the period it
    /// restarts and the next of the four light frames is drawn (131B).
    /// </summary>
    // [ORIGINAL] 1B03:12D7
    // [ORIGINAL] 1B03:12D7 instruction count: 4, no pirates jmp; 2, moved jmp; 5, 6 (1 more past frame 3) and 5 with the call of
    // 131B; pop bp, retf
    public void AnimateLights(short period)
    {
        K(4 + 2);
        if (_d.S8(S.PiratePosition) == -1)
        {
            K(1);
            return;
        }
        K(2);
        if (_d.U8(S.ShipMoved) == 1)
        {
            K(1);
            return;
        }
        K(5);
        short c = Int16Math.S(_d.S16(S.LightCounter) + 1);
        _d.Set(S.LightCounter, c);
        if (c < period) return;
        K(6 + 5);
        _d.Set(S.LightCounter, (short)0);
        byte f = unchecked((byte)(_d.U8(S.LightFrame) + 1));
        if (f > 3)
        {
            K(1);
            f = 0;
        }
        _d.Set(S.LightFrame, f);
        DrawLights(f);
    }

    /// <summary>1B03:131B(frame) – one light frame (8-pixel blit at D0h + 8·frame).</summary>
    // [ORIGINAL] 1B03:131B instruction count: 20 with the call of 0A96:0311
    public void DrawLights(short frame)
    {
        K(20);
        Emit(StationCall.Blit8, Int16Math.S((frame << 3) + 0xD0), 0xE8, 0x10, 8, 0x24);
    }

    /// <summary>
    /// 1B03:1345(place) – the ship at its first (0) or second place, DS:53B1 = place, light counter 1000 (next 12D7 animates
    /// at once).
    /// </summary>
    // [ORIGINAL] 1B03:1345
    // [ORIGINAL] 1B03:1345 instruction count: 4, 15 (place 0) or 14 with the call of 0A96:0030, 5
    public void DrawShipAt(short place)
    {
        K(4 + (place == 0 ? 15 : 14) + 5);
        if (place == 0) Emit(StationCall.Blit, 0, 0xDB, 0x20, 0x10, 5, 0x33);
        else Emit(StationCall.Blit, 0xB0, 0xC8, 0x20, 0x10, 5, 0x33);
        _d.Set(S.ShipMoved, unchecked((byte)place));
        _d.Set(S.LightCounter, (short)1000);
    }

    /// <summary>1B03:1257 – the pirate ship: hull, the part by position (128D(0)) and the ship at its first place.</summary>
    // [ORIGINAL] 1B03:1257
    // [ORIGINAL] 1B03:1257 instruction count: 19 with the calls of 0A96:0030 and 128D, 4 with the call of 1345, 3
    public void DrawShip()
    {
        K(19);
        Emit(StationCall.Blit, 0, 0xC8, 0x40, 0x35, 5, 0x20);
        DrawShipPart(0);
        K(4);
        DrawShipAt(0);
        K(3);
    }

    /// <summary>1B03:128D(variant) – the ship part of the pirate position from the tables DS:0DDC/0DDF/0DE1/0DE4.</summary>
    // [ORIGINAL] 1B03:128D
    // [ORIGINAL] 1B03:128D instruction count: 34 with the call of 0A96:0030
    public void DrawShipPart(byte variant)
    {
        K(34);
        sbyte pos = _d.S8(S.PiratePosition);
        Emit(StationCall.Blit, Byte(S.PirateSourceX + pos), Byte(S.PirateSourceY + variant), Byte(S.PirateTargetX + pos), 0x19,
            Byte(S.PirateTargetY + pos), 0x1A);
    }

    /// <summary>1B03:139D(state) – the gun drawn out (1) or back (0).</summary>
    // [ORIGINAL] 1B03:139D instruction count: 21 with the call of 0A96:0030
    public void DrawGun(short state)
    {
        K(21);
        Emit(StationCall.Blit, 0xB0, Int16Math.S((state << 4) + 0xD8), 0x20, 0x10, 0x2F, 0x3A);
    }

    /// <summary>1B03:13C9 – the wreck of the pirate ship.</summary>
    // [ORIGINAL] 1B03:13C9 instruction count: 18 with the call of 0A96:0030
    public void DrawWreck()
    {
        K(18);
        Emit(StationCall.Blit, 0xD0, 0xC8, 0x30, 0x20, 0x1B, 0x33);
    }
}
