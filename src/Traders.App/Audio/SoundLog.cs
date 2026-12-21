namespace Traders.App.Audio;

/// <summary>
/// Real-time log probe of the host's sound path (lane ton, R12P-6), on when the environment variable TRADERS_TON_LOG is set:
/// every ten seconds of host time one line with the device's dry runs (<see cref="HostAudio.Starved"/>), the scheduler's
/// re-anchorings and corrections, the writes waiting and the longest host update interval since the last line, and (fix
/// ton-latenz, #447) the queue fill before the updates since the last line, the fill after them and the extra device buffers.
/// Between those lines (fix ton-wasapi, #465) one line per update with a re-anchoring of the scheduler or a dry run of the
/// device, with its reason (<see cref="OplScheduler.AnchorReason"/>, <see cref="HostAudio.StarveReason"/>), the shift, the
/// queue fill before the update and after the previous one, the update length and the fill (docs/analyse/TON.md §8). Every line ends
/// with <see cref="HostAudio.Burst"/>: a write's lead is the fill and the burst (fix ton-schub-stockung, #465).
/// Diagnosis only; no effect on the sound.
/// </summary>
public sealed class SoundLog(TextWriter output, TimeSpan period)
{
    public const string Variable = "TRADERS_TON_LOG";

    private TimeSpan _elapsed, _sinceLine, _longest;
    private int _minQueued = int.MaxValue, _maxQueued;
    private int _starved;
    private readonly int[] _anchorings = new int[Enum.GetValues<OplScheduler.AnchorReason>().Length];

    /// <summary>Text of an anchoring reason in the log.</summary>
    public static string Text(OplScheduler.AnchorReason reason) => reason switch
    {
        OplScheduler.AnchorReason.First => "erste Schreibung",
        OplScheduler.AnchorReason.Past => "Stockung (Ziel in der gerenderten Vergangenheit)",
        OplScheduler.AnchorReason.AheadIdle => "über dem Band, nichts wartend",
        OplScheduler.AnchorReason.AheadPause => "über dem Band, vorige Schreibung ≥ 1 s zurück",
        _ => reason.ToString(),
    };

    /// <summary>Text of a dry-run reason in the log.</summary>
    public static string Text(HostAudio.StarveReason reason) => reason switch
    {
        HostAudio.StarveReason.Stall => "Stockung (Update länger als bemessen)",
        HostAudio.StarveReason.Irregular => "Unterlauf bei bemessener Updatelänge",
        HostAudio.StarveReason.Burst => "Schub (Gerät nahm mehr als bemessen)",
        _ => reason.ToString(),
    };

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
        _minQueued = Math.Min(_minQueued, audio.QueuedBefore);
        _maxQueued = Math.Max(_maxQueued, audio.QueuedBefore);
        var s = audio.Scheduler;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        if (s is not null) Events(elapsed, audio, s, c);
        if (_sinceLine < period) return;
        output.WriteLine(audio.IsSilent
            ? string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: kein Tongerät")
            : string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: Leerlauf {audio.Starved}, Neuverankerungen {s!.Anchorings}, ")
              + string.Create(c, $"Korrekturen {s.Corrections}, wartend {s.Pending}, längstes Update {_longest.TotalMilliseconds:F1} ms, ")
              + string.Create(c, $"Füllstand vor Update {_minQueued}–{_maxQueued}, Vorlauf {audio.Fill} Samples (+{audio.Extra} Gerätepuffer), Schub {audio.Burst} Samples"));
        _sinceLine = TimeSpan.Zero;
        _longest = TimeSpan.Zero;
        _minQueued = int.MaxValue;
        _maxQueued = 0;
    }

    /// <summary>One line per re-anchoring reason and per dry run of this update.</summary>
    private void Events(TimeSpan elapsed, HostAudio audio, OplScheduler s, IFormatProvider c)
    {
        string state = string.Create(c,
            $"Füllstand vor Update {audio.QueuedBefore}, nach vorigem {audio.QueuedAfterPrevious}, Update {elapsed.TotalMilliseconds:F1} ms, Vorlauf {audio.Fill} Samples (+{audio.Extra} Gerätepuffer), Schub {audio.Burst} Samples");
        foreach (var reason in Enum.GetValues<OplScheduler.AnchorReason>())
        {
            int n = s.AnchoringsFor(reason), d = n - _anchorings[(int)reason];
            _anchorings[(int)reason] = n;
            if (d == 0) continue;
            string shift = reason == s.LastAnchorReason ? string.Create(c, $", Verschiebung {s.LastAnchorShift} Samples") : "";
            output.WriteLine(string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F3} s: Neuverankerung {Text(reason)} ×{d}{shift}, ") + state);
        }
        if (audio.Starved != _starved)
        {
            _starved = audio.Starved;
            output.WriteLine(string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F3} s: Leerlauf {Text(audio.LastStarveReason)}, ") + state);
        }
    }
}
