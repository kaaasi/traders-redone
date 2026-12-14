namespace Traders.Audio.Music;

/// <summary>
/// AdLib layer of FXDRIVER (FXDRIVER.md §5): voices, operators and the register writes. The routines the timer tick reaches
/// count the original's instructions (<see cref="FxMusicDriver.TickInstructions"/>, #429 A073): each one its own from the
/// entry to its retf, the caller the pushes, the call and what follows the return.
/// </summary>
public sealed partial class FxMusicDriver
{
    /// <summary>Register write (CS:0008): register to the port at DS:01D6, value to the port + 1; the read delays carry no data.</summary>
    /// <remarks>[ORIGINAL-FX] 2928</remarks>
    private void Out(int register, int value)
    {
        // [ORIGINAL-FX] 2928 – frame, out, 6 reads, out, 35 reads, retf (56)
        I(56);
        Written?.Invoke((byte)register, (byte)value);
        WrittenAt?.Invoke(new Opl.OplWrite(CurrentTick, (byte)register, (byte)value));
    }

    /// <summary>Melodic (9 voices) or percussion mode (6 melodic + 5 drums).</summary>
    /// <remarks>[ORIGINAL-FX] 2A3F</remarks>
    private void SetMode(int mode)
    {
        if (mode != 0)
        {
            SetB(Note + 8, 0x18);
            SetW(Bend + 2 * 8, 0x2000);
            SetFrequency(8);
            SetB(Note + 7, 0x1F);
            SetW(Bend + 2 * 7, 0x2000);
            SetFrequency(7);
        }
        SetB(Percussion, mode);
        SetW(VoiceCount, mode != 0 ? 0x0B : 0x09);
        SetB(Rhythm, 0);
        DefaultOperators();
        WriteRhythm();
    }

    /// <summary>Wave select enable (register 01h bit 5) and all wave forms 0.</summary>
    /// <remarks>[ORIGINAL-FX] 2AA1</remarks>
    private void SetWaveSelect(int on)
    {
        SetW(WaveSelect, on != 0 ? 0x20 : 0);
        for (int slot = 0; slot < 0x12; slot++) Out(0xE0 + B(SlotOffset + slot), 0);
        Out(1, W(WaveSelect));
    }

    /// <remarks>[ORIGINAL-FX] 2AF5</remarks>
    private void SetPitchRange(int range) => SetW(PitchRange, Math.Clamp(range, 1, 0x0C));

    /// <summary>AM depth, vibrato depth and note select (registers BDh and 08h).</summary>
    /// <remarks>[ORIGINAL-FX] 2B1D</remarks>
    private void SetGlobalParameters(int am, int vib, int noteSelect)
    {
        SetB(AmDepth, am);
        SetB(VibDepth, vib);
        SetB(NoteSelect, noteSelect);
        WriteRhythm();
        WriteNoteSelect();
    }

    /// <summary>Instrument at DS:<paramref name="instrument"/> (69-byte record) for the one or two operators of a voice.</summary>
    /// <remarks>[ORIGINAL-FX] 2B45</remarks>
    private void SetVoiceTimbre(int voice, int instrument)
    {
        // [ORIGINAL-FX] 2B45 – frame, cmp [168], jc (9); past the voices: jmp, exit (1 + 4)
        I(9);
        if (voice >= W(VoiceCount))
        {
            I(1 + 4);
            return;
        }
        int wave1 = W(instrument + 0x34), wave2 = W(instrument + 0x36);
        int slots = (Perc ? PercussionSlots : MelodicSlots) + 2 * voice;
        // [ORIGINAL-FX] 2B5D – wave forms, pointers, cmp [1530], jz (19); slot table pointer (6 percussion, 5 melodic); pushes,
        // call 05DA (9), nop, add sp (2); 2BD0 – cmp FFh, jz (3); second operator 9 + 2; exit (4)
        I(19 + (Perc ? 6 : 5) + 9);
        SetSlotParameters(B(slots), instrument, wave1);
        I(2 + 3);
        if (B(slots + 1) != 0xFF)
        {
            I(9);
            SetSlotParameters(B(slots + 1), instrument + 0x1A, wave2);
            I(2);
        }
        I(4);
    }

    /// <remarks>[ORIGINAL-FX] 2BFA</remarks>
    private void SetVoiceVolume(int voice, int volume)
    {
        // [ORIGINAL-FX] 2BFA – frame, cmp [168], jc (9); past the voices: jmp, exit (1 + 4)
        I(9);
        if (voice >= W(VoiceCount))
        {
            I(1 + 4);
            return;
        }
        // [ORIGINAL-FX] 2C11 – cmp 7Fh, jna (2), limit (1); 2C1C – store, cmp [1530], jz (5); slot table pointer (6/5); 2C4B –
        // operator, call 075D (6), nop, pop (2); cmp FFh, jz (3); second 6 + 2; exit (4)
        I(2);
        if ((ushort)volume > 0x7F)
        {
            I(1);
            volume = 0x7F;
        }
        SetB(Volume + voice, volume);
        int slots = (Perc ? PercussionSlots : MelodicSlots) + 2 * voice;
        I(5 + (Perc ? 6 : 5) + 6);
        WriteLevel(B(slots));
        I(2 + 3);
        if (B(slots + 1) != 0xFF)
        {
            I(6);
            WriteLevel(B(slots + 1));
            I(2);
        }
        I(4);
    }

    /// <remarks>[ORIGINAL-FX] 2C79</remarks>
    private void SetVoicePitch(int voice, int bend)
    {
        // [ORIGINAL-FX] 2C79 – frame, [1530], jnz (9); melodic: cmp 9, jc (2); cmp 6, ja (2); exit (3)
        I(9);
        bool on;
        if (!Perc)
        {
            I(2);
            on = voice < 9 || Check6();
        }
        else on = Check6();
        bool Check6()
        {
            I(2);
            return voice <= 6;
        }
        if (!on)
        {
            I(3);
            return;
        }
        // [ORIGINAL-FX] 2C97 – cmp 3FFFh, jna (2), limit (1); 2CA3 – store, call 0AA8 (7), nop, pop (2), exit (3)
        I(2);
        if ((ushort)bend > 0x3FFF)
        {
            I(1);
            bend = 0x3FFF;
        }
        SetW(Bend + 2 * voice, bend);
        I(7);
        SetFrequency(voice);
        I(2 + 3);
    }

    /// <summary>Note on; in percussion mode the drums share the pitch of voices 7/8 and set their rhythm bit.</summary>
    /// <remarks>[ORIGINAL-FX] 2CBB</remarks>
    private void NoteOn(int voice, int note)
    {
        // [ORIGINAL-FX] 2CBB – frame, note − 12, jnl (8), 0 (1); 2CD3 – [1530], jnz (4); melodic: cmp 9, jc (2); cmp 6, jnc (2)
        I(8);
        note -= 12;
        if (note < 0)
        {
            I(1);
            note = 0;
        }
        I(4);
        bool melodic;
        if (!Perc)
        {
            I(2);
            melodic = voice < 9 || Below6();
        }
        else melodic = Below6();
        bool Below6()
        {
            I(2);
            return voice < 6;
        }
        if (melodic)
        {
            // [ORIGINAL-FX] 2CE8 – note, key bit, call 0AA8 (8), nop, pop, jmp (3), exit (3)
            I(8);
            SetB(Note + voice, note);
            SetB(KeyOn + voice, 0x20);
            SetFrequency(voice);
            I(3 + 3);
            return;
        }
        // [ORIGINAL-FX] 2D05 – cmp [1530], jz (2); cmp 0Ah, ja (2); exit (3)
        I(2);
        if (!Perc)
        {
            I(3);
            return;
        }
        I(2);
        if (voice > 10)
        {
            I(3);
            return;
        }
        // [ORIGINAL-FX] 2D12 – cmp 6, jnz (2); bass drum: note, call 0AA8 (5), nop, pop, jmp (3)
        I(2);
        if (voice == 6)
        {
            I(5);
            SetB(Note + 6, note);
            SetFrequency(6);
            I(3);
        }
        else
        {
            // [ORIGINAL-FX] 2D29 – cmp 8, jz (2); cmp 7, jnz (2); 2D35 – tom note against [178], jz (4); 2D3F – note, call 0AA8
            // for voice 8 (6), nop, pop (2)
            I(2);
            bool tom = voice == 8;
            if (!tom)
            {
                I(2);
                tom = voice == 7;
            }
            if (tom)
            {
                I(4);
                if (B(Note + 8) != note)
                {
                    I(6);
                    SetB(Note + 8, note);
                    SetFrequency(8);
                    I(2);
                }
            }
        }
        // [ORIGINAL-FX] 2D4F – note, call 0AA8 for voice 7 (6), nop, pop, rhythm bit, call 0A06 (8), nop (1), exit (3)
        I(6);
        SetB(Note + 7, note);
        SetFrequency(7);
        I(8);
        SetB(Rhythm, B(Rhythm) | B(PercussionMask + voice - 6));
        WriteRhythm();
        I(1 + 3);
    }

    /// <remarks>[ORIGINAL-FX] 2D75</remarks>
    private void NoteOff(int voice)
    {
        // [ORIGINAL-FX] 2D75 – frame, [1530], jnz (9); melodic: cmp 9, jc (2); cmp 6, jnc (2)
        I(9);
        bool melodic;
        if (!Perc)
        {
            I(2);
            melodic = voice < 9 || Below6();
        }
        else melodic = Below6();
        bool Below6()
        {
            I(2);
            return voice < 6;
        }
        if (melodic)
        {
            // [ORIGINAL-FX] 2D93 – key bit, B0h shadow, pushes, call 0008 (13), pops, jmp (3), exit (3)
            I(13);
            SetB(KeyOn + voice, 0);
            SetB(BlockShadow + voice, B(BlockShadow + voice) & 0xDF);
            Out(0xB0 + voice, B(BlockShadow + voice));
            I(3 + 3);
            return;
        }
        // [ORIGINAL-FX] 2DBC – cmp [1530], jz (2); cmp 0Ah, ja (2); exit (3)
        I(2);
        if (!Perc)
        {
            I(3);
            return;
        }
        I(2);
        if (voice > 10)
        {
            I(3);
            return;
        }
        // [ORIGINAL-FX] 2DC9 – rhythm bit off, call 0A06 (7), nop (1), exit (3)
        I(7);
        SetB(Rhythm, B(Rhythm) & ~B(PercussionMask + voice - 6));
        WriteRhythm();
        I(1 + 3);
    }

    /// <summary>Default parameters for all 18 operators (modulator/carrier), in percussion mode the drum defaults.</summary>
    /// <remarks>[ORIGINAL-FX] 2DE1 – tables DS:1536/1544 (5D46/5D54) and DS:1552…1598 (5D62…5DA8).</remarks>
    private void DefaultOperators()
    {
        for (int slot = 0; slot < 0x12; slot++)
            SetSlotFromBytes(slot, B(Carrier + slot) != 0 ? DefaultCarrier : DefaultModulator);
        if (!Perc) return;
        SetSlotFromBytes(0x0C, 0x1552);
        SetSlotFromBytes(0x0F, 0x1560);
        SetSlotFromBytes(0x10, 0x156E);
        SetSlotFromBytes(0x0E, 0x157C);
        SetSlotFromBytes(0x11, 0x158A);
        SetSlotFromBytes(0x0D, 0x1598);
    }

    /// <summary>13 byte parameters at DS:<paramref name="table"/>, wave form 0.</summary>
    /// <remarks>[ORIGINAL-FX] 2F55</remarks>
    private void SetSlotFromBytes(int slot, int table)
    {
        Span<byte> p = stackalloc byte[13];
        for (int i = 0; i < 13; i++) p[i] = B(table + i);
        StoreSlot(slot, p, 0);
    }

    /// <summary>13 word parameters at DS:<paramref name="words"/> (low bytes used).</summary>
    private void SetSlotParameters(int slot, int words, int wave)
    {
        Span<byte> p = stackalloc byte[13];
        for (int i = 0; i < 13; i++) p[i] = B(words + 2 * i);
        StoreSlot(slot, p, wave);
    }

    /// <summary>Parameters into the operator store DS:1332, then all registers of the operator.</summary>
    /// <remarks>[ORIGINAL-FX] 2EFA, 3031</remarks>
    private void StoreSlot(int slot, ReadOnlySpan<byte> p, int wave)
    {
        // [ORIGINAL-FX] 2EFA – frame and pointers (14), 13 × copy (7) with 14 × cmp, jl (2), wave form, call 0711 (7), nop, pop,
        // exit (6)
        I(14 + 13 * 7 + 14 * 2 + 7 + 6);
        int at = SlotParams + slot * SlotSize;
        for (int i = 0; i < 13; i++) SetB(at + i, p[i]);
        SetB(at + 13, wave & 3);
        // [ORIGINAL-FX] 3031 – frame (5), the eight calls with their pushes, nops and pops (2 + 3 + 4 + 5 × 5), exit (5)
        I(5 + 2);
        WriteRhythm();
        I(3);
        WriteNoteSelect();
        I(4);
        WriteLevel(slot);
        I(5);
        WriteFeedback(slot);
        I(5);
        WriteAttackDecay(slot);
        I(5);
        WriteSustainRelease(slot);
        I(5);
        WriteCharacter(slot);
        I(5);
        WriteWave(slot);
        I(5);
    }

    /// <summary>Register 40h: key scale level and the level scaled with the voice volume.</summary>
    /// <remarks>[ORIGINAL-FX] 307D</remarks>
    private void WriteLevel(int slot)
    {
        // [ORIGINAL-FX] 307D – frame, cmp [1530], jz (8); voice of the operator (5 percussion, 4 melodic); level, cmp [1530],
        // jz (12); percussion: cmp 6, jna (2), 1 and jmp (2) or 0 (1); melodic: 0 (1)
        I(8 + (Perc ? 5 : 4) + 12);
        int voice = B((Perc ? PercussionVoice : MelodicVoice) + slot);
        int t = 0x3F - (P(slot, 8) & 0x3F);
        bool single = Perc && voice > 6;
        I(Perc ? 2 + (voice > 6 ? 2 : 1) : 1);
        // [ORIGINAL-FX] 30D9 – carrier, jnz (4); 30E6 – connection, jz (8); 30FA – single, jz (2); 3100 – scaled (8)
        I(4);
        bool scale = B(Carrier + slot) != 0;
        if (!scale)
        {
            I(8);
            scale = P(slot, 12) == 0;
            if (!scale)
            {
                I(2);
                scale = single;
            }
        }
        if (scale)
        {
            I(8);
            t = (ushort)(B(Volume + voice) * t + 0x40) >> 7;
        }
        // [ORIGINAL-FX] 3116 – 3Fh − level, KSL, register, call 0008 (20), pops, exit (6)
        I(20);
        t = 0x3F - t;
        t |= P(slot, 0) << 6;
        Out(0x40 + B(SlotOffset + slot), t);
        I(6);
    }

    /// <remarks>[ORIGINAL-FX] 3151</remarks>
    private void WriteNoteSelect()
    {
        // [ORIGINAL-FX] 3151 – frame, cmp [150], jz (7), 40h and jmp (2) or 0 (1), pushes, call (5), pops, exit (5)
        I(7 + (B(NoteSelect) != 0 ? 2 : 1) + 5);
        Out(8, B(NoteSelect) != 0 ? 0x40 : 0);
        I(5);
    }

    /// <summary>Register C0h of the voice (modulator only): feedback and connection.</summary>
    /// <remarks>[ORIGINAL-FX] 3176</remarks>
    private void WriteFeedback(int slot)
    {
        // [ORIGINAL-FX] 3176 – frame, carrier, jz (10); carrier: jmp, exit (1 + 4); 318D – feedback, connection, jz (14),
        // 0 and jmp (2) or 1 (1); 31BA – register, call 0008 (9), pops (2), exit (4)
        I(10);
        if (B(Carrier + slot) != 0)
        {
            I(1 + 4);
            return;
        }
        I(14 + (P(slot, 12) != 0 ? 2 : 1) + 9);
        Out(0xC0 + B(MelodicVoice + slot), P(slot, 2) << 1 | (P(slot, 12) == 0 ? 1 : 0));
        I(2 + 4);
    }

    /// <remarks>[ORIGINAL-FX] 31D8</remarks>
    private void WriteAttackDecay(int slot)
    {
        // [ORIGINAL-FX] 31D8 – frame (7), attack (9), decay (8), register, call (8), pops, exit (6)
        I(7 + 9 + 8 + 8);
        Out(0x60 + B(SlotOffset + slot), P(slot, 3) << 4 | P(slot, 6) & 0x0F);
        I(6);
    }

    /// <remarks>[ORIGINAL-FX] 322B</remarks>
    private void WriteSustainRelease(int slot)
    {
        // [ORIGINAL-FX] 322B – frame (7), sustain (9), release (8), register, call (8), pops, exit (6)
        I(7 + 9 + 8 + 8);
        Out(0x80 + B(SlotOffset + slot), P(slot, 4) << 4 | P(slot, 7) & 0x0F);
        I(6);
    }

    /// <summary>Register 20h: AM, vibrato, sustain, KSR, multiplier.</summary>
    /// <remarks>[ORIGINAL-FX] 327E</remarks>
    private void WriteCharacter(int slot)
    {
        // [ORIGINAL-FX] 327E – frame (7); per flag 9, 10, 5, 11: test, jz (6), value and jmp (2) or 0 (1), store (1); 32F5 –
        // multiplier (8), register, call (8), pops, exit (6)
        I(7 + 4 * 7 + 8 + 8);
        foreach (int f in (ReadOnlySpan<int>)[9, 10, 5, 11]) I(P(slot, f) != 0 ? 2 : 1);
        int v = (P(slot, 9) != 0 ? 0x80 : 0) + (P(slot, 10) != 0 ? 0x40 : 0) + (P(slot, 5) != 0 ? 0x20 : 0)
            + (P(slot, 11) != 0 ? 0x10 : 0) + (P(slot, 1) & 0x0F);
        Out(0x20 + B(SlotOffset + slot), v);
        I(6);
    }

    /// <remarks>[ORIGINAL-FX] 3326</remarks>
    private void WriteRhythm()
    {
        // [ORIGINAL-FX] 3326 – frame, cmp [132A], jz (9); per flag (AM, vibrato, percussion) value and jmp (2) or 0 (1), then
        // store/or, cmp, jz (3) twice; rhythm bits, pushes, call (9), pops, exit (6)
        I(9 + 3 + 3 + 9);
        I(B(AmDepth) != 0 ? 2 : 1);
        I(B(VibDepth) != 0 ? 2 : 1);
        I(Perc ? 2 : 1);
        Out(0xBD, (B(AmDepth) != 0 ? 0x80 : 0) | (B(VibDepth) != 0 ? 0x40 : 0) | (Perc ? 0x20 : 0) | B(Rhythm));
        I(6);
    }

    /// <remarks>[ORIGINAL-FX] 337E</remarks>
    private void WriteWave(int slot)
    {
        // [ORIGINAL-FX] 337E – frame, cmp [16E], jz (9); wave form and jmp (9) or 0 (1); register, call (8), pops, exit (6)
        I(9 + (W(WaveSelect) != 0 ? 9 : 1) + 8);
        Out(0xE0 + B(SlotOffset + slot), W(WaveSelect) != 0 ? P(slot, 13) & 3 : 0);
        I(6);
    }

    /// <summary>Frequency of a voice from its note, bend and key bit; remembers register B0h.</summary>
    /// <remarks>[ORIGINAL-FX] 33C8</remarks>
    private void SetFrequency(int voice)
    {
        // [ORIGINAL-FX] 33C8 – frame, key bit, bend, note, call 0B8D (19); nop, add sp, store B0h, exit (7)
        I(19);
        SetB(BlockShadow + voice, Frequency(voice, B(Note + voice), (short)W(Bend + 2 * voice), B(KeyOn + voice)));
        I(7);
    }

    /// <summary>F-number and block (CS:0B8D) with the linear bend towards the neighbour note at the pitch range.</summary>
    /// <remarks>[ORIGINAL-FX] 34AD – F-numbers from DS:0028 (4838), indexed like the original also below the table for
    /// notes under the range.</remarks>
    private int Frequency(int voice, int note, short bend, int keyOn)
    {
        // [ORIGINAL-FX] 34AD – frame, block, F-number, cmp 2000h, jnz (22); no bend: jmp (1); cmp, jng (2)
        I(22);
        int block = note / 12 - 1;
        ushort f = W(FNumbers + 2 * (note % 12));
        if (bend == 0x2000) I(1);
        else
        {
            I(2);
            if (bend > 0x2000)
            {
                // [ORIGINAL-FX] 34EB – neighbour above, cmp, jnc (13), shl (1); 3513 – difference, mul, 13 × (clc, rcr, rcr,
                // loop) (6 + 52), add, jmp (2); per check cmp, ja (2), per shift shr, inc (2); jmp (1)
                I(13);
                ushort b = (ushort)(bend - 0x2000);
                ushort g = W(FNumbers + 2 * ((note + W(PitchRange)) % 12));
                if (g < f)
                {
                    I(1);
                    g = (ushort)(g << 1);
                }
                I(6 + 52 + 2 + 2);
                g = (ushort)(g - f);
                f = (ushort)(f + (ushort)((uint)(g * b) >> 13));
                while (f > 0x3FF)
                {
                    I(2 + 2);
                    f >>= 1;
                    block++;
                }
                I(1);
            }
            else
            {
                // [ORIGINAL-FX] 3540 – neighbour below, cmp, jna (15), shr (1); 356C – difference, mul, 13 × (clc, rcr, rcr,
                // loop) (6 + 52), sub, jmp (2); per check mov, cmp, jc (3), per shift shl, dec (2)
                I(15);
                ushort b = (ushort)(0x2000 - bend);
                ushort g = W(FNumbers + 2 * ((note - W(PitchRange)) % 12));
                if (g > f)
                {
                    I(1);
                    g >>= 1;
                }
                I(6 + 52 + 2 + 3);
                g = (ushort)(f - g);
                f = (ushort)(f - (ushort)((uint)(g * b) >> 13));
                while (f < W(FNumbers))
                {
                    I(2 + 3);
                    f = (ushort)(f << 1);
                    block--;
                }
            }
        }
        // [ORIGINAL-FX] 3599 – A0h: pushes, call (6), pops and B0h value (18 with the next pushes and call), exit (8)
        I(6);
        Out(0xA0 + voice, f);
        I(18);
        int b0 = keyOn | block << 2 | f >> 8;
        Out(0xB0 + voice, b0);
        I(8);
        return b0 & 0xFF;
    }
}
