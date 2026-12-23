namespace Traders.App.Audio;

/// <summary>
/// Log of the host's sound path in real time (lane ton, R12P-6), on when the environment variable TRADERS_TON_LOG is set: every
/// ten seconds of host time one line with the counters of the audio thread (<see cref="AudioThreadState"/>, #475) – its waits, the times
/// the device's queue was empty (not always a gap in the sound), late instructions – and the longest host update since the last line;
/// between those lines one per update in which an empty queue, a late instruction or a shift of the sound's clock is seen
/// (docs/analyse/AUDIOTHREAD.md §8.5). Diagnosis only; no effect on the sound.
/// </summary>
/// <param name="output">Receives the lines.</param>
/// <param name="period">Host time between two summary lines.</param>
public sealed class SoundLog(TextWriter output, TimeSpan period)
{
    public const string Variable = "TRADERS_TON_LOG";

    private TimeSpan _elapsed, _sinceLine, _longest;

    /// <summary>The log when <see cref="Variable"/> is set, else null.</summary>
    public static SoundLog? FromEnvironment(TextWriter output) =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)) ? null : new SoundLog(output, TimeSpan.FromSeconds(10));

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
}
