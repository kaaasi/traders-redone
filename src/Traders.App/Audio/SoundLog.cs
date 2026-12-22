namespace Traders.App.Audio;

/// <summary>
/// Real-time log probe of the host's sound path (lane ton, R12P-6), on when the environment variable TRADERS_TON_LOG is set:
/// every ten seconds of host time one line with the device's dry runs (<see cref="HostAudio.Starved"/>), the scheduler's
/// re-anchorings and corrections, the writes waiting and the longest host update interval since the last line, and (fix
/// ton-latenz, #447) the queue fill before the updates since the last line, the fill after them and the extra device buffers.
/// Between those lines (fix ton-wasapi, #465) one line per update with a re-anchoring of the scheduler or a dry run of the
/// device, with its reason (<see cref="OplScheduler.AnchorReason"/>, <see cref="HostAudio.StarveReason"/>), the shift, the
/// queue fill before the update and after the previous one, the update length and the fill (docs/analyse/TON.md §8).
/// Every line ends with the burst the fill and the lead are sized for (<see cref="HostAudio.Burst"/>) and, with
/// <paramref name="clock"/>, the wall time between two top-ups of the queue (event: this one, else the longest since the last
/// line; #471). The update length <see cref="HostGame"/> gives is that time too (<see cref="TopUpTimer"/>, #473), taken before instead
/// of after the top-up, so the two are nearly the same and neither shows an update's work.
/// Diagnosis only; no effect on the sound.
/// <para>
/// With the audio thread (<see cref="Update(TimeSpan, AudioThreadState?)"/>, #475) the lines show its counters instead: the summary its
/// waits, gaps and late instructions, and one line per update in which a gap, a late instruction or a shift of its clock is seen.
/// </para>
/// </summary>
/// <param name="output">Receives the lines.</param>
/// <param name="period">Host time between two summary lines.</param>
/// <param name="clock">Wall clock read right after each top-up, or null.</param>
public sealed class SoundLog(TextWriter output, TimeSpan period, Func<TimeSpan>? clock = null)
{
    public const string Variable = "TRADERS_TON_LOG";

    private TimeSpan _elapsed, _sinceLine, _longest, _longestGap;
    private TimeSpan? _toppedUp;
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
        HostAudio.StarveReason.Single => "einzelnes langes Update (über dem Takt des Hosts)",
        _ => reason.ToString(),
    };

    /// <summary>The log when <see cref="Variable"/> is set, else null.</summary>
    public static SoundLog? FromEnvironment(TextWriter output) =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)) ? null
            : new SoundLog(output, TimeSpan.FromSeconds(10), () => System.Diagnostics.Stopwatch.GetElapsedTime(0));

    /// <summary>Longest update interval since the last line.</summary>
    public TimeSpan Longest => _longest;

    private AudioThreadState? _before;
    private long _wakes, _lateSummed, _instructions;

    /// <summary>
    /// Counts one host update of <paramref name="elapsed"/> with the audio thread's counters (null: no sound device); the longest wait of the
    /// summary covers ten to twelve seconds.
    /// </summary>
    public void Update(TimeSpan elapsed, AudioThreadState? state)
    {
        _elapsed += elapsed;
        _sinceLine += elapsed;
        if (elapsed > _longest) _longest = elapsed;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        if (state is not null)
        {
            string tail = string.Create(c, $", Füllung {state.Fill}, Schub {state.Burst}, Vorlauf {state.Lead} Samples, Frist {state.Allowance * 1000:F1} ms, Update {elapsed.TotalMilliseconds:F1} ms");
            void Event(string text) => output.WriteLine(string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F3} s: ") + text + tail);
            if (state.Starved != (_before?.Starved ?? 0))
                Event(string.Create(c, $"Leerlauf ×{state.Starved - (_before?.Starved ?? 0)}, Wartezeit {state.LastStarvedWait * 1000:F1} ms (gedeckt {state.CoveredWait * 1000:F1})"));
            if (state.Late != (_before?.Late ?? 0))
                Event(string.Create(c, $"verspätete Anweisungen ×{state.Late - (_before?.Late ?? 0)}, höchstens {state.MostLate} Ticks"));
            if (state.Shift != (_before?.Shift ?? 0)) Event(string.Create(c, $"Tonuhr versetzt von {_before?.Shift ?? 0} auf {state.Shift} Ticks"));
            _before = state;
        }
        if (_sinceLine < period) return;
        output.WriteLine(string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: ") + (state is null ? "kein Tongerät"
            : string.Create(c, $"Leerlauf {state.Starved}, Wartezeit längste {state.LongestWait * 1000:F1} / mittlere {state.MeanWait * 1000:F1} ms (gedeckt {state.CoveredWait * 1000:F1}), ")
              + string.Create(c, $"Rechenzeit längste {state.LongestWork * 1000:F1} ms, geweckt {state.Wakes - _wakes}×, ")
              + string.Create(c, $"Anweisungen {state.Instructions - _instructions}, verspätet {state.Late - _lateSummed} (höchstens {state.MostLate} Ticks), ")
              + string.Create(c, $"Füllung {state.Fill}, Schub {state.Burst}, Vorlauf {state.Lead} Samples, Frist {state.Allowance * 1000:F1} ms, ")
              + string.Create(c, $"Versatz {state.Shift} Ticks ({state.Shifts}×), längstes Update {_longest.TotalMilliseconds:F1} ms")
              + (state.Error is { } error ? $", beendet: {error}" : "")));
        (_wakes, _lateSummed, _instructions) = (state?.Wakes ?? 0, state?.Late ?? 0, state?.Instructions ?? 0);
        _sinceLine = TimeSpan.Zero;
        _longest = TimeSpan.Zero;
    }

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
        var gap = TimeSpan.Zero;
        if (clock is not null)
        {
            var now = clock();
            if (_toppedUp is { } last) gap = now - last;
            _toppedUp = now;
            if (gap > _longestGap) _longestGap = gap;
        }
        if (s is not null) Events(elapsed, gap, audio, s, c);
        if (_sinceLine < period) return;
        output.WriteLine(audio.IsSilent
            ? string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: kein Tongerät")
            : string.Create(c, $"Ton-Log {_elapsed.TotalSeconds:F0} s: Leerlauf {audio.Starved}, Neuverankerungen {s!.Anchorings}, ")
              + string.Create(c, $"Korrekturen {s.Corrections}, wartend {s.Pending}, längstes Update {_longest.TotalMilliseconds:F1} ms, ")
              + string.Create(c, $"Füllstand vor Update {_minQueued}–{_maxQueued}, Vorlauf {audio.Fill} Samples (+{audio.Extra} Gerätepuffer)")
              + Tail(audio, "längster Abstand", _longestGap, c));
        _sinceLine = TimeSpan.Zero;
        _longest = TimeSpan.Zero;
        _longestGap = TimeSpan.Zero;
        _minQueued = int.MaxValue;
        _maxQueued = 0;
    }

    private string Tail(HostAudio audio, string name, TimeSpan gap, IFormatProvider c) =>
        string.Create(c, $", Schub {audio.Burst} Samples")
        + (clock is null ? "" : string.Create(c, $", {name} {gap.TotalMilliseconds:F1} ms"));

    /// <summary>One line per re-anchoring reason and per dry run of this update.</summary>
    private void Events(TimeSpan elapsed, TimeSpan gap, HostAudio audio, OplScheduler s, IFormatProvider c)
    {
        string state = string.Create(c,
            $"Füllstand vor Update {audio.QueuedBefore}, nach vorigem {audio.QueuedAfterPrevious}, Update {elapsed.TotalMilliseconds:F1} ms, Vorlauf {audio.Fill} Samples (+{audio.Extra} Gerätepuffer)")
            + Tail(audio, "Abstand", gap, c);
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
