namespace Traders.App.Audio;

/// <summary>
/// Real-time log probe of the host's sound path (lane ton, R12P-6), on when the environment variable TRADERS_TON_LOG is set:
/// every ten seconds of host time one line with the device's dry runs (<see cref="HostAudio.Starved"/>), the scheduler's
/// re-anchorings, corrections and jumps, the writes waiting, the queue's fill target with its lowest fill since the last line,
/// the lead (tick to device, samples), the last steering error and the longest host update interval since the last line. Diagnosis
/// only; no effect on the sound.
/// </summary>
public sealed class SoundLog(TextWriter output, TimeSpan period)
{
    public const string Variable = "TRADERS_TON_LOG";

    private TimeSpan _elapsed, _sinceLine, _longest;

    /// <summary>The log when <see cref="Variable"/> is set, else null.</summary>
    public static SoundLog? FromEnvironment(TextWriter output) =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)) ? null : new SoundLog(output, TimeSpan.FromSeconds(10));

    /// <summary>Longest update interval since the last line.</summary>
    public TimeSpan Longest => _longest;

    /// <summary>Counts one host update of <paramref name="elapsed"/>; writes a line when the period is over.</summary>
    public void Update(TimeSpan elapsed, HostAudio audio)
    {
        _elapsed += elapsed;
        _sinceLine += elapsed;
        if (elapsed > _longest) _longest = elapsed;
        if (_sinceLine < period) return;
        var s = audio.Scheduler;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        output.WriteLine(audio.IsSilent
            ? string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: kein Tongerät")
            : string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: Leerlauf {audio.Starved}, Neuverankerungen {s!.Anchorings}, ")
              + string.Create(c, $"Korrekturen {s.Corrections}, Sprünge {s.Jumps}, wartend {s.Pending}, ")
              + string.Create(c, $"Füllziel {audio.FillTarget} (kleinster Füllstand {audio.LowestQueued}), Vorlauf {audio.Lead}, ")
              + string.Create(c, $"Abweichung {s.LastError} Samples, längstes Update {_longest.TotalMilliseconds:F1} ms"));
        audio.ResetLowest();
        _sinceLine = TimeSpan.Zero;
        _longest = TimeSpan.Zero;
    }
}
