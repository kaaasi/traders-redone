using Traders.Core.Field;
using S = Traders.Core.Stations.StationsLayout;

namespace Traders.Core.Stations;

/// <summary>
/// The routines of the stations phase that read pixels of the draw page (docs/routines/1B03_0009_stationen.md, sections
/// "Sternfeld", "Raketenflug" and "Regelseite"): the star field 1B03:1178, the flight loop 1B03:08ED with the hit test
/// 1B03:0BE7, and the frames of the whole phase 1B03:0009 and of the flight 1B03:0705. The pixels come from the rule page
/// <see cref="Pixels"/>.
/// </summary>
public sealed partial class StationPhase
{
    private const int LastProgress = 0x59;

    private byte ReadPixel(short x, short y) =>
        (Pixels ?? throw new InvalidOperationException("The stations phase reads pixels: set StationPhase.Pixels.")).Read(x, y);

    /// <summary>
    /// 1B03:0009 – the whole stations phase: station values and the rocket check (<see cref="Begin"/>), the star field, palette
    /// and fade-in, the choice of stations, the rocket flight, the flash, lost rocket fields and the bonuses. Yields once per
    /// frame of the original (see the class remarks); the controls of the next pass come from the host.
    /// </summary>
    // [ORIGINAL] 1B03:0009
    // [ORIGINAL] 1B03:0009 instruction count: push bp, mov, call 0079; the rocket check (AnyRockets); the calls of 1178, 00D4,
    // 0705, 0CAC, 0E11 and 0EA9 one each; pop bp, retf
    public IEnumerable<FieldWait> Run()
    {
        K(3);
        DrawStationValues();
        if (!AnyRockets()) yield break;
        foreach (var w in Begin()) yield return w;
        K(1);
        StarField();
        foreach (var w in ShowScreen()) yield return w;
        K(1);
        foreach (var w in Selection()) yield return w;
        K(1);
        foreach (var w in Flight()) yield return w;
        foreach (var w in End()) yield return w;
        K(2);
    }

    /// <summary>
    /// 1B03:0705 – rocket flight: reset, messages, rocket lines, launch schedule, list emptied (<see cref="FlightBegin"/>), the
    /// flight loop 08ED, then pause, message box and the messages for total losses (<see cref="FlightEnd"/>).
    /// </summary>
    // [ORIGINAL] 1B03:0705
    // [ORIGINAL] 1B03:0705 instruction count: push bp, mov, the calls of 0740, 0763, 07C4, 0849, 0A96:001B and 08ED, 5 with the
    // call of 21FD:0185, pop, pop, the calls of 13EE and 0DC0, pop bp, retf
    public IEnumerable<FieldWait> Flight()
    {
        foreach (var w in FlightBegin()) yield return w;
        K(1);
        foreach (var w in FlightLoop()) yield return w;
        foreach (var w in FlightEnd()) yield return w;
    }

    /// <summary>
    /// 1B03:1178 – star field: the picture (atlas rows 0…199) onto the draw page; 200 times a point x = random(319),
    /// y = random(199) whose pixel is read: only a pixel of colour 1 gets a star in colour DS:0DD9[random(2)], drawn at once
    /// (the next reads see it). Then the twelve station pictures (16 × 11 from atlas x 100h + 10h·DS:0DCD[i], y C8h) at
    /// (DS:0C84[i], DS:0C9C[i]) and the draw page copied to the other page.
    /// </summary>
    // [ORIGINAL] 1B03:1178
    // [ORIGINAL] 1B03:1178 instruction count: 24 and the first test 2; per star 18 with random twice and the pixel read
    // 23CD:06DE (Disasters.Catastrophes.PixelReadCost), on colour 1 12 with random(2), 2 to the next test 2; 3 and the first
    // test 2; per station picture 21 and the test 2; 9 to the return
    public void StarField()
    {
        K(24 + 2);
        ClearList();
        Emit(StationCall.Blit, 0, 0, 0x140, 0xC8, 0, 0);
        Emit(StationCall.RunList);
        for (int si = 0; si <= 0xC7; si++)
        {
            K(18 + Disasters.Catastrophes.PixelReadCost);
            short x = Rand(0x13F);
            short y = Rand(0xC7);
            ClearList();
            if (ReadPixel(x, y) == 1)
            {
                K(12);
                Emit(StationCall.Plot, x, y, Byte(S.StarColor + Rand(2)));
            }
            Emit(StationCall.RunList);
            K(2 + 2);
        }
        K(3 + 2);
        ClearList();
        for (int si = 0; si <= 0x0B; si++)
        {
            K(21 + 2);
            Emit(StationCall.Blit, (short)((Byte(S.StationPicture + si) << 4) + 0x100), 0xC8, 0x10, 0x0B,
                Word(S.StationX + 2 * si), Byte(S.StationY + si));
        }
        K(9);
        Emit(StationCall.RunList);
        Emit(StationCall.CopyPage, Page);
    }

    /// <summary>
    /// 1B03:08ED – flight loop, one pass per frame while rockets fly (DS:53B4 &gt; 0): flip, pause 3, objects restored, the
    /// list of the last frame on this page too, list emptied, pause check; then every rocket k: done (progress &gt; 59h) is
    /// skipped, waiting (progress &lt; 0) counts up; otherwise its owner becomes DS:37AA, at progress 0 the launch sound,
    /// position 0CCF, attack decision 0B7A; the attacked rocket goes to the hit test 0BE7, every other one leaves a point of
    /// its owner's colour where the pixel under it is 1 and moves on (past 59h it has arrived). After the rockets: ship
    /// lights 12D7(3), pirates 0A62, flash 0C89, list and objects drawn. At the end the sound stops and 21FD:0665.
    /// Yields once per frame.
    /// </summary>
    // [ORIGINAL] 1B03:08ED
    // [ORIGINAL] 1B03:08ED instruction count: 3; per pass the test 2, jmp 1, the call of 21FD:051F, 5 with the call of 21FD:0185,
    // 8 with the calls of 23CD:071C, 0A96:06A8/001B and 21FD:0245, 2; per rocket the test 9, jmp 1, 6, done jmp 1, 6, waiting
    // jmp 1 and 5, flying 11, at launch 5 with the call of 21A7:0054 and 2, 11 with the call of 0CCF, 3 with the call of 0B7A,
    // 3; attacked the call of 0BE7, jmp, jmp; else 7 with the pixel read, colour 1 9, 15, past the end 1, jmp; inc 1; the last
    // test 9, 3 with the call of 12D7, pop, call 0A62, call 0C89, 4 with the calls of 0A96:06A8 and 23CD:06E9; at the end the
    // test 2, 5 with the call of 21A7:0054, pop, pop, call 21FD:0665, pop bp, retf
    public IEnumerable<FieldWait> FlightLoop()
    {
        K(3);
        while (_d.S8(S.Flying) > 0)
        {
            K(2 + 1 + 1);
            foreach (var w in Flip()) yield return w;
            K(5);
            foreach (var w in Delay(3)) yield return w;
            K(8);
            Emit(StationCall.RestoreObjects, Page);
            Emit(StationCall.RunList);
            ClearList();
            foreach (var w in Pause()) yield return w;
            K(2);
            for (_d.Set(S.RocketIndex, (byte)0); _d.S8(S.RocketIndex) <= _d.S8(S.RocketTotal) - 1; Inc(S.RocketIndex))
            {
                K(9 + 1 + 6 + 1);
                int k = _d.S8(S.RocketIndex);
                int progress = At(S.Progress + 2 * k);
                if (_d.S16(progress) > LastProgress)
                {
                    K(1);
                    continue;
                }
                K(6);
                if (_d.S16(progress) < 0)
                {
                    K(1 + 5);
                    _d.Set(progress, Int16Math.S(_d.S16(progress) + 1));
                    continue;
                }
                K(11);
                SetP(SByte(S.Owner + k));
                if (_d.S16(progress) == 0)
                {
                    K(5);
                    Sound(0, 0x12);
                    K(2);
                }
                K(11);
                RocketPosition(Word(S.Target + 2 * k), _d.S16(progress));
                K(3);
                AttackDecision();
                K(3);
                if (_d.U8(S.RocketIndex) == _d.U8(S.Attacked))
                {
                    K(1);
                    RocketHit();
                    K(1 + 1);
                    continue;
                }
                K(7 + Disasters.Catastrophes.PixelReadCost);
                short x = _d.S16(S.RocketX), y = _d.S16(S.RocketY);
                if (ReadPixel(x, y) == 1)
                {
                    K(9);
                    Emit(StationCall.Plot, x, y, Word(S.RocketColor + 2 * P));
                }
                K(15 + 1);
                short next = Int16Math.S(_d.S16(progress) + 1);
                _d.Set(progress, next);
                if (next > LastProgress)
                {
                    K(1);
                    Inc(S.Flying, -1);
                }
            }
            K(9 + 3);
            AnimateLights(3);
            K(2);
            PirateStep();
            K(1);
            foreach (var w in FlashStep()) yield return w;
            K(4);
            Emit(StationCall.RunList);
            Emit(StationCall.DrawObjects, Page);
        }
        K(2 + 5);
        Sound(0, 0);
        K(3);
        foreach (var w in LastFrame()) yield return w;
        K(2);
    }

    /// <summary>
    /// 1B03:0BE7 – the attacked rocket, once per frame. In its first frame (explosion frame 0) the flash starts (7) and the
    /// pixel under the rocket decides: 1 → the explosion is visible, object 4 shown at (x − 8, y − 6); otherwise not. While
    /// the frame is below 15 and the explosion visible, object 4 shows frame / 3; otherwise object 4 is hidden and the rocket
    /// is lost (progress 5Ah, one fewer in flight, one more lost for its owner, his count redrawn, no rocket attacked). The
    /// explosion frame counts up.
    /// </summary>
    // [ORIGINAL] 1B03:0BE7
    // [ORIGINAL] 1B03:0BE7 instruction count: 4; in the first frame 8 with the pixel read, visible 15 with the call of 21AF:0412,
    // else 1; 2, 2 for a frame below 15, shown 7; else 16 with the calls of 21AF:045E and 0D75; 3 to the return
    public void RocketHit()
    {
        K(4 + 2 + 3);
        if (_d.U8(S.ExplosionFrame) == 0)
        {
            K(8 + Disasters.Catastrophes.PixelReadCost);
            _d.Set(S.Flash, (byte)7);
            if (ReadPixel(_d.S16(S.RocketX), _d.S16(S.RocketY)) == 1)
            {
                K(15);
                _d.Set(S.ExplosionVisible, (byte)1);
                ShowObject(S.ExplosionObject, 0);
                _d.Set(S.ObjectX + Obj(S.ExplosionObject), Int16Math.S(_d.S16(S.RocketX) - 8));
                _d.Set(S.ObjectY + Obj(S.ExplosionObject), Int16Math.S(_d.S16(S.RocketY) - 6));
            }
            else
            {
                K(1);
                _d.Set(S.ExplosionVisible, (byte)0);
            }
        }
        sbyte frame = _d.S8(S.ExplosionFrame);
        if (frame < 0x0F) K(2);
        if (frame < 0x0F && _d.U8(S.ExplosionVisible) == 1)
        {
            K(7);
            _d.Set(S.ObjectFrame + Obj(S.ExplosionObject), (short)(frame / 3));
        }
        else
        {
            K(16);
            HideObject(S.ExplosionObject);
            _d.Set(At(S.Progress + 2 * _d.S8(S.RocketIndex)), (short)0x5A);
            Inc(S.Flying, -1);
            Inc(S.Lost + P);
            DrawLostCount();
            _d.Set(S.Attacked, (sbyte)-1);
        }
        Inc(S.ExplosionFrame);
    }
}
