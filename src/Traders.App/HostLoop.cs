using Traders.App.Audio;
using Traders.App.BugReport;
using Traders.App.Sound;
using Traders.App.Timing;

namespace Traders.App;

/// <summary>
/// What <see cref="HostGame"/> does without its window, so that it can be tested (#475, review #473 F2): counts timer ticks and frames
/// from host time, hands every frame with the held keys to the program, and connects the program's sound (<see cref="HostSound"/>) with
/// the audio thread – the thread gets the player, this side only gives instructions and one time mark per update. Without a sound
/// device there is no thread; the program runs the same.
/// </summary>
/// <param name="program">The program, or null without the original files.</param>
/// <param name="time">Clock of the time marks and of the audio thread.</param>
/// <param name="openOutput">Opens the sound device; null: there is none.</param>
/// <param name="log">Receives an error of the audio thread, once.</param>
/// <param name="soundLog">The sound log, or null.</param>
/// <param name="start">Starts the audio thread (default: <see cref="AudioThread.Start"/>; tests wake it themselves).</param>
public sealed class HostLoop(ProgramHost? program, TimeProvider time, Func<IPcmOutput?> openOutput, TextWriter log,
    SoundLog? soundLog = null, Action<AudioThread>? start = null) : IDisposable
{
    private readonly HostSound? _sound = program?.SoundHost as HostSound;
    private readonly TimerTicks _timer = new();
    private long _tick;
    private bool _loaded, _errorReported;
    private long? _updated, _released;
    private TimeSpan _before; // time of the game between its last update and the hold

    public HostClock Clock { get; } = new();

    /// <summary>The audio thread, null without a sound device or before <see cref="Load"/>.</summary>
    public AudioThread? Audio { get; private set; }

    /// <summary>Keeps pictures, keys and the sound log of the last time for a bug report (#486), or null.</summary>
    public BugReportRecorder? Recorder { get; init; }

    /// <summary>Where the game stands: last display frame, last retrace of the program, PIT clocks of the host.</summary>
    public (long Frame, long Retrace, long Clocks) Place => (HostGame.TargetFrame(Clock), program?.LastFrame ?? -1, Clock.Clocks);

    /// <summary>True between <see cref="Hold"/> and <see cref="Release"/>.</summary>
    public bool Held { get; private set; }

    /// <summary>
    /// Holds the game (bug report, #486): clock, program and computing time stand, as nothing but <see cref="Update"/> moves them, and the
    /// audio thread falls silent where it is.
    /// </summary>
    // [APPROX] bewusste Erweiterung, Nutzer 24.12.2026 (#486): the original has no such stop. The time held does not exist for the game.
    public void Hold()
    {
        if (Held) return;
        Held = true;
        long now = time.GetTimestamp();
        if (_released is { } released) _before += time.GetElapsedTime(released, now); // held again before an update
        else _before = _updated is { } updated ? time.GetElapsedTime(updated, now) : TimeSpan.Zero;
        _sound?.Hold(new SoundHold(true, now));
        Audio?.Hurry();
    }

    /// <summary>Lets the game go on at the same place.</summary>
    public void Release()
    {
        if (!Held) return;
        Held = false;
        _released = time.GetTimestamp();
        _sound?.Hold(new SoundHold(false, _released.Value));
        Audio?.Hurry();
    }

    /// <summary>Once before the first update: opens the sound device, starts the audio thread and waits for the music's tables.</summary>
    public void Load()
    {
        if (_loaded) throw new InvalidOperationException("already loaded");
        _loaded = true;
        if (_sound is null) return;
        if (openOutput() is { } output)
        {
            var (player, instructions) = _sound.HandOver();
            Audio = new AudioThread(player, instructions, output, time);
            if (start is null) Audio.Start();
            else start(Audio);
        }
        else _sound.Discard();
        // here and not in the first frame, where the wait would be a stall of the game's clock
        _sound.Game.WaitForTables();
    }

    /// <summary>
    /// One update of the host, <paramref name="elapsed"/> after the one before, with the keys held now (scancodes). At most
    /// <see cref="HostGame.MaxStep"/> of it is taken over. While the game is held an update does nothing; the first one after it takes the
    /// time from the last update to the hold and from the release to now, whatever <paramref name="elapsed"/> says.
    /// </summary>
    public void Update(TimeSpan elapsed, IReadOnlyCollection<byte> held)
    {
        if (!_loaded) throw new InvalidOperationException("the first update came before Load");
        if (Held) return;
        long now = time.GetTimestamp();
        if (_released is { } released)
        {
            elapsed = _before + time.GetElapsedTime(released, now);
            _released = null;
        }
        _updated = now;
        var (ticks, frames) = Clock.Advance(elapsed < HostGame.MaxStep ? elapsed : HostGame.MaxStep);
        // before the work: the time belongs to the start of the update, as elapsed does
        _sound?.Mark(new HostTime(Clock.Clocks, now));
        // with the computing time the program ticks its sound with the reference's timer interrupts (ProgramHost.TicksSound)
        if (program?.TicksSound != true)
            for (int i = 0; i < ticks; i++)
            {
                bool chained = _timer.Tick();
                _sound?.Tick(++_tick, chained);
            }
        // every frame passed is processed once with the keys held now: whenever an update covers more than one frame –
        // regularly, as the window updates at the monitor's rate (often 60 Hz) and the game runs at 70 Hz, and after a
        // stall up to MaxStep (17–18 frames) – ProgramHost.Frame catches up frame by frame, core and scene in step,
        // before the last one is presented
        if (frames > 0) program?.Frame(HostGame.TargetFrame(Clock), held);

        var state = Audio?.State;
        if (state?.Error is { } error && !_errorReported)
        {
            _errorReported = true;
            log.WriteLine($"Ton: Fehler im Audiothread ({error}) – weiter ohne Ton");
        }
        if (_sound is not null)
        {
            soundLog?.Update(elapsed, state);
            Recorder?.Sound(elapsed, state);
        }
        Recorder?.Update(Place, elapsed, held);
    }

    /// <summary>Ends the audio thread and closes the sound device.</summary>
    public void Dispose() => Audio?.Dispose();
}
