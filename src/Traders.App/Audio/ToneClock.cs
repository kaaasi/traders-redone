using Traders.App.Timing;

namespace Traders.App.Audio;

/// <summary>
/// The clock of the sound (#475, docs/analyse/AUDIOTHREAD.md §4.3): places timer ticks of its own at an even distance in the output
/// stream and tells which of them stands for a tick of the game. A tick of the game belongs <see cref="Lead"/> samples behind the
/// place the device's even course has at the tick's own time; the game's clock is known from time marks (<see cref="Mark"/>), the device's
/// from the samples it has taken (<see cref="Device"/>). What the two clocks drift apart is made up by ticks up to 1 % nearer or
/// farther; where they jump (the device ran dry, the game lost time) the ticks go on evenly – the music does not jump – and only
/// <see cref="Shift"/> changes, the distance between the numbers of the two. Not thread-safe.
/// </summary>
public sealed class ToneClock(int sampleRate, int deviceSamples)
{
    /// <summary>Time over which the device's course is taken: its lowest place is the even course, bursts lie above it.</summary>
    // [APPROX] Host choice: a hundred WASAPI periods, short enough that a device clock 0,1 % off adds only 44 samples.
    public const double CourseSeconds = 1;

    /// <summary>Time over which the device is measured to run ahead (<see cref="Ahead"/>).</summary>
    // [APPROX] Host choice: ten WASAPI periods; over a whole second the difference of the two clocks would count as a burst.
    public const double AheadSeconds = 0.1;

    /// <summary>How much nearer or farther the ticks are set at most to follow the device's clock.</summary>
    // [APPROX] Host choice: 1 % of the tempo is not heard, quartz clocks differ by a hundredth of that.
    public const double Pull = 0.01;

    /// <summary>Ticks the two clocks may be apart before <see cref="Shift"/> takes it over instead of <see cref="Pull"/>.</summary>
    // [APPROX] Host choice: 20 ms, made up in 2 s; below it no distance between two effects changes by a tick.
    public const double MostPulled = 1.5;

    private readonly Queue<(double At, double Place)> _course = new();
    private double _origin;
    private long _clocks;

    /// <summary>Samples between two ticks.</summary>
    public double TickSamples { get; } = sampleRate * (double)HostClock.TimerDivisor / HostClock.PitHz;

    /// <summary>The device's place at the start of the time scale if it went evenly: samples taken minus time.</summary>
    public double Course { get; private set; }

    /// <summary>How far the device is ahead of its lowest place within <see cref="AheadSeconds"/>, in samples: up to a burst.</summary>
    public double Ahead { get; private set; }

    /// <summary>Distance of a tick of the game from the device's even course at the tick's time, in samples.</summary>
    public double Lead { get; set; }

    /// <summary>True once the game's clock is known (<see cref="Mark"/>) and the ticks run.</summary>
    public bool Running { get; private set; }

    /// <summary>Number of the next tick.</summary>
    public long NextTick { get; private set; } = 1;

    /// <summary>Its place in the stream.</summary>
    public double NextPlace { get; private set; }

    /// <summary>What to add to a tick of the game to get the tick of this clock.</summary>
    public long Shift { get; private set; }

    /// <summary>Changes of <see cref="Shift"/> so far.</summary>
    public int Shifts { get; private set; }

    private bool _marked;
    private double _step, _resumed = double.NegativeInfinity;

    /// <summary>
    /// The device has taken <paramref name="taken"/> samples at <paramref name="now"/> (s). After it ran dry it lies lower, and so does
    /// its course at once.
    /// </summary>
    public void Device(double now, long taken)
    {
        double place = taken - now * sampleRate, low = place, near = place;
        _course.Enqueue((now, place));
        while (_course.Peek().At < now - CourseSeconds) _course.Dequeue();
        foreach (var (at, p) in _course)
        {
            if (p < low) low = p;
            if (at >= now - AheadSeconds && at >= _resumed && p < near) near = p;
        }
        Course = low;
        Ahead = place - near;
    }

    /// <summary>
    /// The game goes on at <paramref name="now"/> (s) after it was held (#486). The device takes its next period at another moment of the game's
    /// time than before; that is no running ahead.
    /// </summary>
    public void Resume(double now) => _resumed = now;

    /// <summary>The game's clock stands at <paramref name="clocks"/> PIT clocks at <paramref name="now"/> (s).</summary>
    public void Mark(double now, long clocks)
    {
        _marked = true;
        _clocks = clocks;
        _origin = (now - (double)clocks / HostClock.PitHz) * sampleRate;
    }

    /// <summary>
    /// Compares the clocks, before the ticks of a wake-up are run; <paramref name="rendered"/>: samples of the stream already made. The
    /// first call after the first mark starts the ticks with the next one of the game.
    /// </summary>
    public void Follow(long rendered)
    {
        if (!_marked) return;
        double start = Course + Lead + _origin; // the place of the game's tick 0
        if (!Running)
        {
            Running = true;
            NextTick = _clocks / HostClock.TimerDivisor + 1;
            NextPlace = Math.Max(rendered, start + NextTick * TickSamples);
        }
        double shift = NextTick - (NextPlace - start) / TickSamples, off = shift - Shift;
        if (Math.Abs(off) > MostPulled)
        {
            Shift = (long)Math.Round(shift);
            Shifts++;
            off = shift - Shift;
        }
        // in full from one device period on, below it in proportion: the ticks settle in the middle and do not swing
        _step = TickSamples * (1 + Pull * Math.Clamp(off * TickSamples / deviceSamples, -1, 1));
    }

    /// <summary>The next tick has been run.</summary>
    public void Advance()
    {
        NextTick++;
        NextPlace += _step;
    }
}
