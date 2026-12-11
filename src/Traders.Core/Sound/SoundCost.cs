using Traders.Core.State;

namespace Traders.Core.Sound;

/// <summary>Computing time of the sound effect call 21A7:0054 (#429, docs/routines/0D73_00D3_rechenzeit.md).</summary>
public static class SoundCost
{
    /// <summary>
    /// [ORIGINAL] 21A7:0054 instruction count without the far call of the caller: 4 to the music test; with music playing
    /// (DS:10A5 ≠ 0) 1 + 218B:0153 + 2 + 21A7:000D; 2 for the sound test, then 1 + 2 with the sound off, with it on 2 + 3 + the
    /// device routine + 1 + 2 (AdLib, 0000:0750) or 2 + 3 + the device routine + 2 (other device, 2850:00CC).
    /// </summary>
    public static long Effect(Dgroup d)
    {
        bool adLib = d.S16(SoundControl.SoundDevice) == 1;
        long n = 4 + 2;
        if (d.S16(SoundControl.MusicPlaying) != 0) n += 1 + MusicStop + 2 + (adLib ? 17 + AdLibSilence + TimerSet : 24 - 9 + TimerSet);
        if (d.S16(DgroupLayout.Sound) == 0) return n + 1 + 2;
        return n + 2 + 3 + (adLib ? AdLibEffect + 1 : OtherEffect) + 2;
    }

    // [APPROX] Routines outside the game code (C library and sound driver) with the counts measured in the robot shop (RefEmu,
    // AdLib, FXDRIVER): they do not depend on the game's data there. The other device's effect routine is not counted.
    /// <summary>218B:0153 (music stop).</summary>
    public const long MusicStop = 22;

    /// <summary>0000:06FE (AdLib silence, called by 21A7:000D).</summary>
    public const long AdLibSilence = 2112;

    /// <summary>27C6:041B (timer rate, called by 21A7:000D).</summary>
    public const long TimerSet = 9;

    /// <summary>0000:0750 (AdLib effect).</summary>
    public const long AdLibEffect = 15;

    /// <summary>2850:00CC (other device), not measured.</summary>
    public const long OtherEffect = 0;
}
