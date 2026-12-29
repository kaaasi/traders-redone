using Traders.Core.Events;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;
using S = Traders.Core.Stations.StationsLayout;

namespace Traders.Core.Stations;

/// <summary>
/// Stations phase 1B03:0009 (docs/routines/1B03_0009_stationen.md): station draw, choice of a station by every player (humans
/// through the controls 0E9E, computers through 1B03:0632), rocket flight with pirates, lost rocket fields and the weekly
/// bonuses. Works on the data segment like the original; every call into the output layers is reported as a
/// <see cref="StationEvent"/> in the original order, random numbers come from <see cref="OriginalRandom"/>. The coroutines
/// halt at every frame of the original: one <see cref="FieldWait.Retrace"/> per retrace wait (21FD:0185, the flips of
/// 21FD:051F/060D/0665 and of the typed texts 0A69:01AD, the fades 21FD:037D/0329 and the palette step 21FD:03EB), one
/// <see cref="FieldWait.Poll"/> per busy poll of the pause 21FD:0245; the events reported before a wait belong to its frame.
/// The star field 1B03:1178, the flight loop 1B03:08ED and the hit test 1B03:0BE7 read the drawn page: the core reads
/// its rule page <see cref="Pixels"/> instead (R6P-1).
/// </summary>
public sealed partial class StationPhase
{
    private readonly Dgroup _d;
    private readonly OriginalRandom _random;
    private readonly IControlDevices _devices;
    private readonly List<StationEvent> _events = [];

    public StationPhase(Dgroup state, OriginalRandom random, IControlDevices devices)
    {
        _d = state;
        _random = random;
        _devices = devices;
    }

    /// <summary>
    /// Rule page of the phase: every output call is also played onto it; the star field, the flight loop and the
    /// hit test read their pixels there. Required for <see cref="StarField"/>, <see cref="FlightLoop"/> and <see cref="Run"/>.
    /// </summary>
    public Pixels.StationsPage? Pixels { get; init; }

    /// <summary>
    /// Receiver of every output call at the moment it is reported (the scene plays it with the data segment of that moment:
    /// object records, key table). Optional; <see cref="Events"/> keeps the calls either way.
    /// </summary>
    public Action<StationEvent>? Output { get; init; }

    /// <summary>
    /// strlen of a typed text by far pointer (offset, segment), for the frames of 0A69:01AD; by default from the text buffer of
    /// <see cref="Pixels"/>.
    /// </summary>
    public Func<ushort, ushort, int>? TextLength { get; init; }

    /// <summary>
    /// Receiver of the computing time of the phase (#429 A063, spur rechenzeit-phasen part 1): every routine of 1B03 charges
    /// the instructions the original executes for the same data segment – its own, those of the far calls into the game's
    /// logic (random 21FD:01BA, 0E31:023D, 0E9E:000E, 0609:10D2, LDIV, 21AF:0412/045E/022B/00CA, the palette copy 21FD:026C,
    /// the pixel reads 23CD:06DE), the own instructions of 21FD:060D and 21FD:0245, the typewriter 0A69:0288/0243/01AD and the
    /// sound calls 21A7:0054; the output layers count the drawing routines, fades, retrace waits and flips themselves. Null
    /// charges nothing.
    /// </summary>
    public LogicCost? Cost { get; init; }

    /// <summary>
    /// Instructions charged so far for routines the stations harness replaces by a far return (the typewriter, the own
    /// instructions of 21FD:060D and 21FD:0245, the bodies of 21A7:0054 and the pixel reads), for the cost tests.
    /// </summary>
    public long StubInstructions { get; private set; }

    private void K(long instructions) => Cost?.Charge(instructions);

    /// <summary>Charges instructions of a routine the stations harness replaces (see <see cref="StubInstructions"/>).</summary>
    private void Stub(long instructions)
    {
        if (Cost is null) return;
        StubInstructions += instructions;
        Cost.Charge(instructions);
    }

    /// <summary>random(n) 21FD:01BA with its instruction count (from its entry to its return).</summary>
    private short Rand(short n)
    {
        // [APPROX] random(0) (01C3 with pirate presence 1) re-seeds from time() 0000:3405 of the C runtime: 01BA's own 4 + 11
        // + 8 to the return and time() with its DOS calls as measured in the RefEmu on its date, 1 June 1991 (427). The count
        // depends on the date: 0000:3477 adds up the days of the months before (34F2–34FC, 6 instructions per month) and, for
        // daylight saving, 0000:451F looks the month up again (4545–4551, 5 per month, April and October more). Another date moves
        // one wait by at most about 75 instructions, below 0.2 % of a frame (measured in the RefEmu, review PR #525): no random
        // number and no step of the game depends on it (user 15.12.2026, #443)
        if (Cost is not null) K(n == 0 ? ClockReseedCost : OriginalRandom.Cost(_random.Seed, n));
        return _random.Next(n);
    }

    /// <summary>Instructions of random(0) (21FD:01BA re-seeding from time(), A089); also used by the week incidents.</summary>
    public const long ClockReseedCost = 4 + 11 + 8 + 427;

    /// <summary>21A7:0054(channel, sound): the effect with its point in the work (the caller charges its call).</summary>
    private void Sound(short channel, short sound)
    {
        if (Cost is not null)
        {
            long n = SoundCost.Effect(_d);
            StubInstructions += n;
            Cost.ChargeSound(n);
        }
        Emit(StationCall.Sound, channel, sound);
    }

    /// <summary>Page flips 21FD:051F called by 1B03 itself so far (the controls of the next pass are read after each).</summary>
    public int Flips { get; private set; }

    /// <summary>Output calls reported so far.</summary>
    public IReadOnlyList<StationEvent> Events => _events;

    /// <summary>Returns and clears the reported output calls.</summary>
    public List<StationEvent> DrainEvents()
    {
        var list = new List<StationEvent>(_events);
        _events.Clear();
        return list;
    }

    private const short Ds = StationEvent.DataSegment;

    private void Emit(StationCall call, params short[] args)
    {
        var e = new StationEvent(call, args);
        _events.Add(e);
        Pixels?.Apply(e);
        Output?.Invoke(e);
    }

    private sbyte P => _d.S8(L.ActivePlayer);

    private void SetP(int p) => _d.Set(L.ActivePlayer, unchecked((sbyte)p));

    // Effective addresses wrap at 64 KB like the original's 16-bit index arithmetic.
    private static int At(int offset) => Int16Math.U(offset);

    private static int Obj(int p) => Int16Math.U(Int16Math.S(p * S.ObjectSize));

    private short Word(int offset) => _d.S16(At(offset));

    private byte Byte(int offset) => _d.U8(At(offset));

    private sbyte SByte(int offset) => _d.S8(At(offset));

    /// <summary>[082E], the draw page index: the rule page's (the core's data segment leaves it to the output layers).</summary>
    private short Page => Pixels?.DrawIndex ?? _d.S16(S.DrawPage);

    /// <summary>[0830], the shown page index: the rule page's.</summary>
    private short ShownPage => Pixels?.ShownIndex ?? _d.S16(S.ShownPage);

    /// <summary>The rocket fields of player p (DS:2EE7 + 4p + 3, i.e. DS:2EEA + 4p).</summary>
    private sbyte RocketFields(int p) => SByte(L.FieldsByKind + 4 * p + 3);

    private short PlayerColor(int p) => Word(S.PlayerColor + 2 * p);

    // ------------------------------------------------------------------ 21FD helpers reported as calls

    // Retraces per stage of the fades 21FD:037D (0185(4)) and 21FD:0329 (0185(3)), as in Planting.
    private const int FadeOutRetraces = 4, FadeInRetraces = 3;

    /// <summary>21FD:0185(n, 0) – n retraces (the high word is 0 at every call in 1B03: xor ax, ax).</summary>
    // [ORIGINAL] 21FD:0185
    private IEnumerable<FieldWait> Delay(short retraces)
    {
        Emit(StationCall.Delay, retraces, 0);
        foreach (var w in Planting.Retraces(retraces, 0)) yield return w;
    }

    /// <summary>21FD:051F called by 1B03 – flip with its retraces (<see cref="Planting.Flip"/>); counted in <see cref="Flips"/>.</summary>
    // [ORIGINAL] 21FD:051F
    private IEnumerable<FieldWait> Flip()
    {
        Emit(StationCall.Flip);
        Flips++;
        foreach (var w in Planting.Flip(_d)) yield return w;
    }

    /// <summary>21FD:060D – list, flip (its retraces), list.</summary>
    // [ORIGINAL] 21FD:060D – 0A96:06A8, 21FD:051F, 0A96:06A8
    // [ORIGINAL] 21FD:060D instruction count: 5 up to its flip (with its first call of 0A96:06A8 and the call of 051F), 3 after
    // it (charged here, not by the output)
    private IEnumerable<FieldWait> ListOnBothPages()
    {
        Stub(5);
        Emit(StationCall.ListOnBothPages);
        foreach (var w in Planting.Flip(_d)) yield return w;
        Stub(3);
    }

    /// <summary>21FD:0665 – flip (its retraces), restore, list, objects.</summary>
    // [ORIGINAL] 21FD:0665 – 21FD:051F, 23CD:071C, 0A96:06A8, 23CD:06E9
    private IEnumerable<FieldWait> LastFrame()
    {
        Emit(StationCall.LastFrame);
        foreach (var w in Planting.Flip(_d)) yield return w;
    }

    /// <summary>21FD:0245 – pause check: busy polls while P is held, released, pressed again (<see cref="Planting.Pause"/>).</summary>
    // [ORIGINAL] 21FD:0245
    private IEnumerable<FieldWait> Pause()
    {
        Stub(Planting.PauseCheckCost);
        Emit(StationCall.Pause);
        foreach (var w in Planting.Pause(_d)) yield return w;
    }

    /// <summary>21FD:037D(rgb12) – fade out: eight stages of 03EB and 0185(4) (<see cref="Planting.Fade"/>).</summary>
    // [ORIGINAL] 21FD:037D
    private IEnumerable<FieldWait> FadeOut(short rgb12)
    {
        Emit(StationCall.FadeOut, rgb12);
        foreach (var w in Planting.Fade(_d, FadeOutRetraces)) yield return w;
    }

    /// <summary>21FD:0329 – fade in: eight stages of 03EB and 0185(3).</summary>
    // [ORIGINAL] 21FD:0329
    private IEnumerable<FieldWait> FadeIn()
    {
        Emit(StationCall.FadeIn);
        foreach (var w in Planting.Fade(_d, FadeInRetraces)) yield return w;
    }

    /// <summary>21FD:03EB(rgb12, steps) – one palette step; on VGA (DS:090E = 1) the DAC through 2295:00C5 (one retrace).</summary>
    // [ORIGINAL] 21FD:03EB – 2295:00C5 only when DS:090E = 1
    private IEnumerable<FieldWait> PaletteStep(short rgb12, short steps)
    {
        Emit(StationCall.PaletteStep, rgb12, steps);
        if (_d.S16(Planting.CardMode) == 1) yield return FieldWait.Retrace;
    }

    /// <summary>
    /// 0A69:0243(x, y, w, far text, colour, wait, final wait) – centred typed text: nothing for a null pointer, else per
    /// character (0A69:01AD) 21FD:060D (flip), the key click 21A7:0054(1, 16h) except for blanks (event
    /// <see cref="StationCall.Sound"/>), 21FD:0245 and 21FD:0185(wait); then 0185(final wait) if it
    /// is &gt; 0. The text is read from the text buffer of <see cref="Pixels"/>.
    /// </summary>
    // [ORIGINAL] 0A69:0243, 0A69:01AD
    private IEnumerable<FieldWait> TypedText(short x, short y, short w, short offset, short segment, short colour, short wait,
        short finalWait)
    {
        Emit(StationCall.TypedText, x, y, w, offset, segment, colour, wait, finalWait);
        if (offset == 0 && segment == 0)
        {
            Stub(7);
            yield break;
        }
        foreach (var f in Typewriter(offset, segment, wait, finalWait)) yield return f;
    }

    /// <summary>
    /// 0A69:0288(x, y, w, far lines, count, colour, wait) – the lines i = 0 … count − 1 (signed) of the far pointer table, each
    /// typed with 0A69:0243 and final wait −1.
    /// </summary>
    // [ORIGINAL] 0A69:0288 – instruction counts in TypewriterCost
    private IEnumerable<FieldWait> TypedLines(short x, short y, short w, short lines, short segment, short count, short colour,
        short wait)
    {
        Emit(StationCall.TypedLines, x, y, w, lines, segment, count, colour, wait);
        Stub(TypewriterCost.Entry);
        for (short i = 0; i < count; i++)
        {
            Stub(TypewriterCost.Line);
            int entry = Int16Math.U(lines + 4 * i); // the table lies in DS at every call in 1B03
            short offset = _d.S16(entry), textSegment = _d.S16(Int16Math.U(entry + 2));
            if (offset == 0 && textSegment == 0)
            {
                Stub(TypewriterCost.NullLine);
                continue;
            }
            foreach (var f in Typewriter(offset, textSegment, wait, -1)) yield return f;
            Stub(4); // 0288's add, inc and its next loop test
        }
        Stub(TypewriterCost.Exit);
    }

    /// <summary>The characters of a typed text (far pointer), by default from the text buffer of <see cref="Pixels"/>.</summary>
    public Func<ushort, ushort, byte[]>? TextBytes { get; init; }

    /// <summary>
    /// The numbers 2295:0001 has written into the texts in this phase. The text buffer itself gets them from the output layers
    /// (event <see cref="StationCall.NumberText"/>); which characters are blanks, and so click, must not depend on them (#262).
    /// </summary>
    private readonly NumberMemory _numbers = new();

    private sealed class NumberMemory : ITextMemory
    {
        private readonly Dictionary<(ushort Segment, ushort Offset), byte> _written = [];

        public byte Read(ushort segment, ushort offset) => _written[(segment, offset)];

        public void Write(ushort segment, ushort offset, byte value) => _written[(segment, offset)] = value;

        /// <summary>Puts the characters written into <paramref name="text"/>, read at the far address.</summary>
        public void CopyTo(byte[] text, ushort offset, ushort segment)
        {
            for (int i = 0; i < text.Length; i++)
                if (_written.TryGetValue((segment, Int16Math.U(offset + i)), out byte c)) text[i] = c;
        }
    }

    // [ORIGINAL] 0A69:0243 from its null test on (not null) and 0A69:01AD – strlen(text) passes of 060D, 21A7:0054 (not for a
    // blank), 21FD:0245, 21FD:0185(wait); 0185(final wait) if > 0. Instruction counts in TypewriterCost (0243 without 0288's
    // add, inc and test)
    private IEnumerable<FieldWait> Typewriter(short offset, short segment, short wait, short finalWait)
    {
        ushort seg = unchecked((ushort)segment);
        byte[] text = TextLength is { } length ? new byte[length((ushort)offset, seg)]
            : TextBytes?.Invoke((ushort)offset, seg)
              ?? (Pixels ?? throw new InvalidOperationException("Typed texts need the text buffer: set StationPhase.Pixels."))
                  .Text((ushort)offset, seg);
        _numbers.CopyTo(text, (ushort)offset, seg);
        Stub(TypewriterCost.LineStart(seg));
        for (int i = 0; i < text.Length; i++)
        {
            Stub(TypewriterCost.BeforeFlip(seg));
            foreach (var f in Planting.Flip(_d)) yield return f;
            Stub(TypewriterCost.AfterFlip);
            if (text[i] != (byte)' ')
            {
                Stub(TypewriterCost.ClickBefore);
                Sound(1, 0x16);
                Stub(TypewriterCost.ClickAfter);
            }
            Stub(TypewriterCost.PauseCall + Planting.PauseCheckCost + TypewriterCost.DelayCall);
            foreach (var f in Planting.Pause(_d)) yield return f;
            foreach (var f in Planting.Retraces(wait, (short)(wait >> 15))) yield return f;
            Stub(TypewriterCost.AfterDelay);
        }
        // 01AD's last test (TypewriterCost.LineEnd without its returns and 0288's part): strlen, cmp, ja; cmp, jng
        Stub(7 + TypewriterCost.Strlen(seg) + 2);
        if (finalWait > 0)
        {
            Stub(5);
            foreach (var f in Planting.Retraces(finalWait, (short)(finalWait >> 15))) yield return f;
            Stub(2);
        }
        Stub(3 + 3); // 01AD: pop si, pop bp, retf; 0243: add sp, pop bp, retf
    }

    private void ClearList() => Emit(StationCall.ClearList);

    // ------------------------------------------------------------------ 21AF core parts

    /// <summary>21AF:0412(object, frame) – core part: frame (+18h) and active (+0); restore records are the output's.</summary>
    // [ORIGINAL] 21AF:0412 – core part only (object records +0, +18h)
    // [ORIGINAL] 21AF:0412 instruction count: 32
    private void ShowObject(int obj, short frame)
    {
        K(32);
        Emit(StationCall.ShowObject, (short)obj, frame);
        _d.Set(At(S.ObjectFrame + Obj(obj)), frame);
        _d.Set(At(S.Objects + Obj(obj)), (byte)1);
    }

    /// <summary>21AF:045E(object) – inactive (+0 = 0).</summary>
    // [ORIGINAL] 21AF:045E
    // [ORIGINAL] 21AF:045E instruction count: 9
    private void HideObject(int obj)
    {
        K(9);
        Emit(StationCall.HideObject, (short)obj);
        _d.Set(At(S.Objects + Obj(obj)), (byte)0);
    }

    // ------------------------------------------------------------------ 1B03:0009 entry

    /// <summary>
    /// 1B03:0079 – four times a random station 0…10: a station without value gets 10 (chance 1/2) or random(3), a station with
    /// a value loses it (−1). Station 11 is never drawn.
    /// </summary>
    // [ORIGINAL] 1B03:0079 instruction count: 6 and the first loop test 2; per pass 9 with random(11), for a station without
    // value 6 with random(2), then 2 (10) or 4 with random(3), and 4 for the store, else 3; inc and the loop test 3; 4 to the
    // return
    public void DrawStationValues()
    {
        K(6 + 2);
        for (int i = 0; i <= 3; i++)
        {
            K(9);
            short si = Rand(11);
            int at = At(L.StationValue + 2 * si);
            if (_d.S16(at) == -1)
            {
                K(6);
                short value;
                if (Rand(2) != 0)
                {
                    K(2);
                    value = 10;
                }
                else
                {
                    K(4);
                    value = Rand(3);
                }
                K(4);
                _d.Set(at, value);
            }
            else
            {
                K(3);
                _d.Set(at, (short)-1);
            }
            K(1 + 2);
        }
        K(4);
    }

    /// <summary>True when any player has a rocket field (1B03:0009 checks DS:2EEA, 2EEE, 2EF2, 2EF6).</summary>
    // [ORIGINAL] 1B03:0009 instruction count from 0011: cmp, jnz per player up to the first with rocket fields; none: 8, jmp, pop bp, retf
    public bool AnyRockets()
    {
        for (int p = 0; p < L.PlayerCount; p++)
        {
            K(2);
            if (RocketFields(p) != 0) return true;
        }
        K(1 + 2);
        return false;
    }

    /// <summary>
    /// 1B03:148B – object setup: the explosion object 4 (layer 13, save buffers, five frames) and one rocket object per player
    /// (layer 15, save buffers, two frames, shown with frame 0); DS:37AA ends at 4.
    /// </summary>
    // [ORIGINAL] 1B03:148B instruction count: 18 with the call of 21AF:022B; per explosion frame 20 with 21AF:00CA and the loop
    // test 2 (3 + 2 passes, 2 + 2 + 2 for the starts and last tests); per player 76 with 022B, 00CA twice and 21AF:0412, the
    // test 2 and the jump 1 (not after the last), 2 for the last test; 3 to the return
    public void SetUpObjects()
    {
        K(18);
        _d.Set(S.ObjectLayer + Obj(S.ExplosionObject), (short)0x0D);
        if (Cost is not null) Stub(ObjectRoutineCost.Buffers(_d, 0, 0x78, 0, 0x85));
        Emit(StationCall.ObjectBuffers, 4, 0, 0x78, 0, 0x85);
        K(2);
        for (short si = 0; si < 3; si++)
        {
            K(20 + 2);
            if (Cost is not null) Stub(ObjectRoutineCost.Image(_d, Int16Math.S((si << 4) + 0x100), 0xD3));
            Emit(StationCall.ObjectImage, 4, si, Int16Math.S((si << 4) + 0x100), 0xD3, Int16Math.S((si << 4) + 0x50), 0x28);
        }
        K(2 + 2);
        for (short si = 0; si < 2; si++)
        {
            K(24 + 2);
            if (Cost is not null) Stub(ObjectRoutineCost.Image(_d, Int16Math.S(0x110 - (si << 4)), 0xD3));
            Emit(StationCall.ObjectImage, 4, Int16Math.S(si + 3), Int16Math.S(0x110 - (si << 4)), 0xD3, Int16Math.S(0x60 - (si << 4)), 0x28);
        }
        K(2);
        for (SetP(0); P < 4; SetP(P + 1))
        {
            int p = P;
            K(2 + 1 + 76);
            _d.Set(At(S.ObjectLayer + Obj(p)), (short)0x0F);
            if (Cost is not null) Stub(ObjectRoutineCost.Buffers(_d, 0, Int16Math.S(p * 15), 0, Int16Math.S(p * 15 + 0x3C)));
            Emit(StationCall.ObjectBuffers, (short)p, 0, Int16Math.S(p * 15), 0, Int16Math.S(p * 15 + 0x3C));
            if (Cost is not null) Stub(ObjectRoutineCost.Image(_d, Int16Math.S((p << 4) + 0x100), 0xE2));
            Emit(StationCall.ObjectImage, (short)p, 0, Int16Math.S((p << 4) + 0x100), 0xE2, Int16Math.S(p << 4), 0x28);
            if (Cost is not null) Stub(ObjectRoutineCost.Image(_d, Int16Math.S((p << 4) + 0x100), 0xF1));
            Emit(StationCall.ObjectImage, (short)p, 1, Int16Math.S((p << 4) + 0x100), 0xF1, 0x40, 0x28);
            ShowObject(p, 0);
        }
        K(2 + 3); // the last test, the return
    }

    /// <summary>
    /// 1B03:0009 after the rocket check (<see cref="AnyRockets"/>) up to the star field: picture, objects and the fade-out.
    /// </summary>
    // part of 1B03:0009 (marker at Run)
    // [ORIGINAL] 1B03:0009 instruction count from 002F: push, call 186C:0002, pop (the load pause), call 148B; mov, push, call 21FD:037D,
    // pop
    public IEnumerable<FieldWait> Begin()
    {
        K(2);
        Emit(StationCall.LoadPicture, Word(S.Picture));
        K(1 + 1);
        SetUpObjects();
        K(3);
        foreach (var w in FadeOut(2)) yield return w;
        K(1);
    }

    /// <summary>1B03:0009 after the star field 1B03:1178: palette and fade-in, then the selection 1B03:00D4 follows.</summary>
    // [ORIGINAL] 1B03:0009 instruction count from 004D: push ds, mov, push, call 21FD:026C (its count Planting.PaletteCopyCost), pop, pop,
    // call 21FD:0329
    public IEnumerable<FieldWait> ShowScreen()
    {
        K(4);
        Stub(Planting.PaletteCopyCost);
        Emit(StationCall.BasePalette, S.Palette, Ds);
        K(2 + 1);
        foreach (var w in FadeIn()) yield return w;
    }
}
