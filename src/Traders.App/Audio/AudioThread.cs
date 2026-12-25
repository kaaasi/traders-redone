using System.Collections.Concurrent;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;

namespace Traders.App.Audio;

/// <summary>
/// A copy of the audio thread's counters (<see cref="AudioThread.State"/>), for the sound log. The "recent" ones cover the last ten
/// seconds. Times in seconds.
/// </summary>
/// <param name="Wakes">Wake-ups so far.</param>
/// <param name="LongestWait">Longest time between two looks at the queue, recent.</param>
/// <param name="MeanWait">Mean of it over the last wake-ups.</param>
/// <param name="LongestWork">Longest time a wake-up took to make the samples, recent.</param>
/// <param name="CoveredWait">The wait the queue is filled for from this wake-up on; its own wait counts already, up to
/// <see cref="AudioThread.MostWait"/>.</param>
/// <param name="Starved">Times the device's queue was found empty. Not always a gap in the sound: the device may just have taken the
/// last samples.</param>
/// <param name="LastStarvedWait">The wait before the last of them.</param>
/// <param name="Fill">Samples in the queue after a wake-up.</param>
/// <param name="Burst">Samples the device is taken to run ahead of its even course.</param>
/// <param name="Allowance">Time an instruction may come after its tick without being late.</param>
/// <param name="Lead">Distance of a tick from the device's even course, in samples.</param>
/// <param name="Instructions">Instructions of the game executed.</param>
/// <param name="Late">Those of them that came too late for their tick, or for the place behind an earlier late one.</param>
/// <param name="MostLate">Most ticks one of them was behind its own tick, recent.</param>
/// <param name="Shift">Ticks of the sound ahead of the game's (<see cref="ToneClock.Shift"/>).</param>
/// <param name="Shifts">Changes of it.</param>
/// <param name="Error">What stopped the sound, or null.</param>
public sealed record AudioThreadState(long Wakes, double LongestWait, double MeanWait, double LongestWork, double CoveredWait, int Starved,
    double LastStarvedWait, int Fill, int Burst, double Allowance, int Lead, long Instructions, long Late, long MostLate, long Shift,
    int Shifts, string? Error);

/// <summary>
/// The audio thread (#475, docs/analyse/AUDIOTHREAD.md §4): makes the whole sound – music driver, effect machine, OPL synthesis – and
/// keeps the device's queue filled, however long the game's thread works. It wakes every <see cref="Interval"/>, runs timer ticks of
/// its own (<see cref="ToneClock"/>) as far as the queue is to be filled and executes the game's instructions between them: one
/// given after tick t right before tick t + 1, in the game's order, none dropped. One that comes when that tick has been made
/// already is late: it runs before the next tick, and the ones behind it keep their distance to it (<see cref="Delay"/>).
/// <para>
/// The queue of instructions is the only thing shared with the game's thread; back goes only an immutable copy of the counters
/// (<see cref="State"/>), which nothing of the game reads. All rules are in <see cref="Wake"/>, which the tests call without a thread;
/// <see cref="Start"/> starts the thread that calls it. An error ends the sound, not the game.
/// </para>
/// <para>
/// While the host holds the game (<see cref="SoundHold"/>, bug report #486) the thread makes nothing: it takes the queue back from the device but
/// for the <see cref="FadeSeconds"/> in which the sound fades out, and hands the rest over, faded in, when the game goes on – behind as much
/// silence as the device has taken meanwhile. Every sample is played once and in order, and the time between is left out of the thread's own
/// (<see cref="Seconds"/>): neither the ticks nor the music jump, and the sound stays as far behind the game as it was, however often it is held.
/// </para>
/// </summary>
public sealed class AudioThread : IDisposable
{
    /// <summary>Time the thread waits between two wake-ups.</summary>
    // [APPROX] Host choice (#475): a device period of 256 samples is 5.8 ms.
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(5);

    /// <summary>Wait the queue is filled for until the thread's own waits are known.</summary>
    // [APPROX] Host choice: the interval and a tick of the Windows timer without raised resolution (15.6 ms).
    public const double FirstWait = 0.020;

    /// <summary>Wait the queue is always filled for.</summary>
    // [APPROX] Host choice: twice the interval, so that a wake-up a few ms later than all before makes no gap.
    public const double LeastWait = 0.010;

    /// <summary>
    /// Longest wait the queue is filled for. A longer one is a stall of the computer and leaves a gap; after it the queue is filled for this one.
    /// </summary>
    // [APPROX] Host choice: two ticks of the Windows timer (31 ms); more would be heard as delay for the next half minute.
    public const double MostWait = 0.035;

    /// <summary>Time a measured wait or burst counts at least (up to a third longer).</summary>
    // [APPROX] Host choice (#465): the largest bursts of the simulated WASAPI device (wake-ups up to 3 ms late) recur within it.
    public const double Hold = 30;

    /// <summary>Largest burst of the device the queue is filled for, in seconds.</summary>
    // [APPROX] Host choice (#465): a device that takes more than 0.1 s at once runs dry anyway.
    public const double MostBurst = 0.1;

    /// <summary>Time on top of the distance of the game's updates that an instruction may come after its tick.</summary>
    // [APPROX] Host choice: the usual work of an update (1–3 ms) and the frames of the computing time, which end up to 23 ms after
    // their ticks (an instruction has one tick of 13.7 ms anyway). In calm play 5 of 10656 were late with 3 ms, 1 with 6 (probe).
    public const double Spare = 0.006;

    /// <summary>Longest distance of the game's updates the allowance follows.</summary>
    // [APPROX] Host choice: a computer below 20 updates per second hears its effects late rather than all of them.
    public const double MostUpdate = 0.050;

    /// <summary>Samples per second by which <see cref="AudioThreadState.Lead"/> goes down, as a share of the rate.</summary>
    // [APPROX] Host choice: half of ToneClock.Pull, so the ticks can follow without a jump.
    public const double LeadFall = ToneClock.Pull / 2;

    /// <summary>Time in which the sound fades out and in when the game is held (#486).</summary>
    // [APPROX] Host choice: long enough that no click is heard, short enough to be silent at once.
    public const double FadeSeconds = 0.005;

    /// <summary>Longest time <see cref="Dispose"/> waits for the thread.</summary>
    public static readonly TimeSpan EndTimeout = TimeSpan.FromSeconds(1);

    private const double Recent = 10;

    private readonly ISoundPlayer _player;
    private readonly ConcurrentQueue<SoundInstruction> _instructions;
    private readonly IPcmOutput _output;
    private readonly TimeProvider _time;
    private readonly OplStream _stream;
    private readonly MenuMusicVoice? _menu;
    private readonly ToneClock _clock;
    private readonly TimerTicks _timer = new();
    private readonly Queue<SoundInstruction> _waiting = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly RecentMaximum _waits = new(Hold / 3, 3), _bursts = new(Hold / 3, 3), _recentWaits = new(Recent / 5, 5),
        _recentWork = new(Recent / 5, 5), _recentLate = new(Recent / 5, 5);
    private readonly double[] _updates = new double[64], _sorted = new double[64];
    private readonly long _start;

    private short[] _buffer = [];
    private long _wakes, _executed, _late, _delay, _lastTick, _lateTick;
    private double _last = double.NaN, _lastMark = double.NaN, _mean, _lead, _lastStarvedWait, _update = 1 / 60.0;
    private int _starved, _updateCount;
    private volatile bool _stop;
    private bool _disposed;
    private string? _error;
    private Thread? _thread;
    private AudioThreadState _state;

    private readonly int _fade;
    private readonly short[] _sent; // the last samples given to the device (before the fade-in), a ring
    private long _given;            // samples given to the device and not taken back: the place in the ring
    private int _queuedAtHold;      // samples the device had when the game was held
    private short[]? _held;         // the samples taken back while the game is held, else null
    private long _heldAt, _left;    // timestamp of the hold; timestamps of all holds so far
    private long _fadeFrom;         // where in the ring the last fade-in begins

    /// <param name="player">Makes the OPL writes; from now on only used here.</param>
    /// <param name="instructions">The game's instructions and time marks.</param>
    /// <param name="output">The sound device; closed by <see cref="Dispose"/>.</param>
    /// <param name="time">Clock of the time marks and of the thread.</param>
    public AudioThread(ISoundPlayer player, ConcurrentQueue<SoundInstruction> instructions, IPcmOutput output, TimeProvider time)
    {
        _player = player;
        _instructions = instructions;
        _output = output;
        _time = time;
        _start = time.GetTimestamp();
        _stream = new OplStream(output.SampleRate);
        Chunk = output.DeviceSamples > 0 ? output.DeviceSamples : SdlPcmOutput.RequestedDeviceSamples;
        _clock = new ToneClock(output.SampleRate, Chunk);
        // as much as the queue is ever filled to
        _sent = new short[FillFor(MostWait, output.SampleRate, Chunk, (int)(MostBurst * output.SampleRate))];
        _fade = (int)(FadeSeconds * output.SampleRate);
        _fadeFrom = -_fade; // none
        player.Written += w => _stream.Write(w.Register, w.Value);
        if (player.Menu is { } menu) _menu = new MenuMusicVoice(menu, output.SampleRate);
        _waits.Add(0, FirstWait);
        _state = Copy(0);
    }

    /// <summary>Samples per device period.</summary>
    public int Chunk { get; }

    /// <summary>Samples made so far; during a write of the player its place in the stream.</summary>
    public long Rendered => _stream.SamplesRendered;

    /// <summary>The counters after the last wake-up. The only thing other threads may read while the thread runs.</summary>
    public AudioThreadState State => Volatile.Read(ref _state);

    /// <summary>
    /// Samples the queue holds after a wake-up so that it is not empty at the next one <paramref name="wait"/> s later: the periods a device
    /// that runs up to <paramref name="burst"/> samples ahead takes meanwhile, and one spare.
    /// </summary>
    public static int FillFor(double wait, int rate, int chunk, int burst) =>
        ((int)(wait * rate + Math.Max(burst, chunk) - chunk) / chunk + 2) * chunk;

    /// <summary>Starts the thread.</summary>
    public void Start()
    {
        if (_thread is not null || _disposed) throw new InvalidOperationException("the audio thread was started already");
        _thread = new Thread(Run) { IsBackground = true, Name = "Traders sound", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <summary>Wakes the thread now instead of at its next <see cref="Interval"/>.</summary>
    public void Hurry()
    {
        if (!_disposed) _wake.Set();
    }

    private void Run()
    {
        while (!_stop)
        {
            Wake();
            _wake.WaitOne(Interval);
        }
    }

    /// <summary>
    /// One wake-up: looks how far the device is, takes the game's messages and tops the queue up. An error is kept in
    /// <see cref="AudioThreadState.Error"/>; from then on nothing is played and the messages are thrown away.
    /// </summary>
    public void Wake()
    {
        if (_error is not null)
        {
            _instructions.Clear();
            return;
        }
        try
        {
            Play();
        }
        catch (Exception e)
        {
            _error = $"{e.GetType().Name}: {e.Message}";
            _instructions.Clear();
            Volatile.Write(ref _state, State with { Error = _error });
        }
    }

    /// <summary>The thread's time: without the times the game was held.</summary>
    private double Seconds(long timestamp) => (double)(timestamp - _start - _left) / _time.TimestampFrequency;

    private void Play()
    {
        bool resumed = _held is not null;
        if (resumed && !GoesOn()) return;
        int rate = _output.SampleRate;
        // the queue and the time belong together: once more if the thread was interrupted between the two
        long before = _time.GetTimestamp(), after = before;
        int queued = 0;
        for (int i = 0; i < 3; i++)
        {
            queued = _output.QueuedSamples;
            after = _time.GetTimestamp();
            if (_time.GetElapsedTime(before, after).TotalMilliseconds < 1) break;
            before = after;
        }
        // after a hold the thread may be a moment behind the time it stopped at
        double now = double.IsNaN(_last) ? Seconds(before) : Math.Max(_last, Seconds(before));
        double wait = double.IsNaN(_last) ? 0 : now - _last;
        _last = now;
        _wakes++;
        _mean += (wait - _mean) / Math.Min(_wakes, 400);
        _recentWaits.Add(now, wait);
        _waits.Add(now, Math.Min(wait, MostWait));

        if (Rendered > 0 && queued == 0)
        {
            _starved++;
            _lastStarvedWait = wait;
        }
        if (resumed) _clock.Resume(now);
        _clock.Device(now, Rendered - queued);
        _bursts.Add(now, Math.Min(_clock.Ahead, MostBurst * rate));
        while (_instructions.TryDequeue(out var message))
            if (message.Time is { } mark) Mark(mark);
            else if (message.Hold is { Begin: true } hold)
            {
                Stop(hold);
                Volatile.Write(ref _state, Copy(0));
                return;
            }
            else if (message.Hold is null) _waiting.Enqueue(message);

        int burst = Burst, fill = FillFor(Covered, rate, Chunk, burst);
        double lead = fill + burst + Allowance * rate;
        _lead = Math.Max(lead, _lead - LeadFall * wait * rate);
        _clock.Lead = _lead;
        bool running = _clock.Running;
        _clock.Follow(Rendered);
        // the clock starts at the game's tick: every fourth is passed on, counted from the first of the game
        if (!running && _clock.Running) _timer.CounterB = (ushort)(_clock.NextTick - 1);

        int need = fill - queued;
        if (need > 0)
        {
            if (_buffer.Length < need) _buffer = new short[need];
            Render(_buffer.AsSpan(0, need));
            Submit(_buffer.AsSpan(0, need));
        }
        _recentWork.Add(now, Seconds(_time.GetTimestamp()) - now);
        Volatile.Write(ref _state, Copy(fill));
    }

    /// <summary>Keeps samples the device gets, for the next hold.</summary>
    private void Remember(ReadOnlySpan<short> samples)
    {
        foreach (short sample in samples) _sent[_given++ % _sent.Length] = sample;
    }

    /// <summary>Gives samples to the device, the first after a hold faded in.</summary>
    private void Submit(Span<short> samples)
    {
        long at = _given;
        Remember(samples);
        for (int i = 0; i < samples.Length; i++) samples[i] = FadedIn(samples[i], at + i);
        _output.Submit(samples);
    }

    /// <summary>A sample at step <paramref name="step"/> of a fade from silence (0) to full (<see cref="_fade"/>).</summary>
    private short Faded(short sample, int step) => (short)(sample * (0.5 - 0.5 * Math.Cos(Math.PI * step / _fade)));

    /// <summary>A sample as it goes to the device: within the fade-in quieter. <paramref name="place"/>: its place in the ring.</summary>
    private short FadedIn(short sample, long place) => place < _fadeFrom || place >= _fadeFrom + _fade ? sample : Faded(sample, (int)(place - _fadeFrom) + 1);

    /// <summary>The game is held: the queue fades out, what is behind it stays here.</summary>
    private void Stop(SoundHold hold)
    {
        _heldAt = hold.Timestamp;
        _held = [];
        _queuedAtHold = _output.QueuedSamples; // of a device that keeps them
        _output.Replace(queued =>
        {
            _queuedAtHold = queued = (int)Math.Min(queued, Math.Min(_given, _sent.Length));
            _given -= queued;
            var samples = new short[queued];
            for (int i = 0; i < queued; i++) samples[i] = _sent[(_given + i) % _sent.Length];
            int fade = Math.Min(_fade, queued);
            for (int i = 0; i < fade; i++) samples[i] = Faded(FadedIn(samples[i], _given + i), (int)((long)(fade - 1 - i) * _fade / fade));
            _held = samples[fade..];
            Remember(samples.AsSpan(0, fade));
            return samples[..fade];
        });
    }

    /// <summary>
    /// True when the game goes on: the samples taken back are the device's again. Before them comes silence for those it has played since the
    /// hold, so that it has as many as then: otherwise it would be ahead of the game by the fade, a little more with every hold.
    /// </summary>
    private bool GoesOn()
    {
        while (_instructions.TryDequeue(out var message))
        {
            if (message.Hold is not { Begin: false } end) continue; // nothing else comes while the game is held
            _left += end.Timestamp - _heldAt;
            var samples = _held!;
            _held = null;
            int played = _queuedAtHold - samples.Length - _output.QueuedSamples;
            if (played > 0)
            {
                var silence = new short[played];
                Remember(silence);
                _output.Submit(silence);
            }
            _fadeFrom = _given;
            Submit(samples);
            return true;
        }
        return false;
    }

    private double Covered => Math.Max(LeastWait, _waits.Value);

    private int Burst => Math.Max(Chunk, (int)Math.Ceiling(_bursts.Value));

    private double Allowance => Math.Min(_update, MostUpdate) + Spare;

    private AudioThreadState Copy(int fill) => new(_wakes, _recentWaits.Value, _mean, _recentWork.Value, Covered, _starved, _lastStarvedWait, fill,
        Burst, Allowance, (int)_lead, _executed, _late, (long)_recentLate.Value, _clock.Shift, _clock.Shifts, _error);

    /// <summary>A time mark: the game's clock, and the usual distance of its updates (the median of the last 64: long ones do not count).</summary>
    private void Mark(HostTime mark)
    {
        double at = Seconds(mark.Timestamp);
        _clock.Mark(at, mark.Clocks);
        if (!double.IsNaN(_lastMark))
        {
            _updates[_updateCount++ % _updates.Length] = at - _lastMark;
            int n = Math.Min(_updateCount, _updates.Length);
            _updates.AsSpan(0, n).CopyTo(_sorted);
            _sorted.AsSpan(0, n).Sort();
            if (n >= 8) _update = _sorted[n / 2];
        }
        _lastMark = at;
    }

    /// <summary>Makes the next samples with the ticks and instructions that fall into them.</summary>
    private void Render(Span<short> samples)
    {
        long from = Rendered, end = from + samples.Length;
        while (_clock.Running && _clock.NextPlace < end)
        {
            int to = (int)(Math.Max(Rendered, (long)_clock.NextPlace) - from);
            Render(samples, (int)(Rendered - from), to);
            Execute();
            _player.Tick(_clock.NextTick, _timer.Tick());
            _clock.Advance();
        }
        Render(samples, (int)(Rendered - from), samples.Length);
    }

    private void Render(Span<short> samples, int from, int to)
    {
        _stream.Render(samples[from..to]);
        _menu?.Add(samples[from..to]);
    }

    /// <summary>The instructions due before the next tick.</summary>
    private void Execute()
    {
        long next = _clock.NextTick;
        while (_waiting.TryPeek(out var instruction))
        {
            long tick = instruction.Tick + _clock.Shift;
            if (instruction.Menu is not null)
            {
                // news of the menu music (#502) keep their place among the instructions, but the delay of these does not see them
                if (tick + _delay >= next) break;
                _waiting.Dequeue();
                _player.Execute(instruction with { Tick = next - 1 });
                continue;
            }
            long delay = Delay(_delay, Math.Max(0, tick - _lastTick), tick - _lateTick);
            if (tick + delay >= next) break;
            _waiting.Dequeue();
            long late = next - 1 - tick;
            _delay = Math.Max(delay, late);
            _lastTick = tick;
            _executed++;
            if (late > delay)
            {
                _late++;
                _lateTick = tick;
                _recentLate.Add(_last, late);
            }
            _player.Execute(instruction with { Tick = next - 1 });
        }
    }

    /// <summary>
    /// Ticks an instruction is held back that comes <paramref name="distance"/> ticks after one held back by <paramref name="delay"/>: as
    /// many, so that the effects keep their rhythm, until a <see cref="Pause"/> lets the delay be made up unheard (at most half of the
    /// pause) or no instruction was late for <see cref="Patience"/> ticks (<paramref name="sinceLate"/>); then it is made up by a
    /// quarter of each distance.
    /// </summary>
    public static long Delay(long delay, long distance, long sinceLate) =>
        distance >= Pause ? Math.Max(0, delay - distance / 2)
        : sinceLate > Patience ? Math.Max(0, delay - (distance + 3) / 4)
        : delay;

    /// <summary>Distance of two instructions from which on a delay is made up at once: half a second.</summary>
    // [APPROX] Host choice: the original has no late effects. Probe docs/analyse/AUDIOTHREAD.md §8.
    public const long Pause = 36;

    /// <summary>Ticks without a late instruction after which a delay is made up also without a pause: ten seconds.</summary>
    // [APPROX] Host choice (as Pause): long updates that come back every few seconds then move the effects once and not every time.
    public const long Patience = 728;

    /// <summary>
    /// Ends the thread and closes the device. If the thread does not end within <see cref="EndTimeout"/> the device stays open: nothing may
    /// close it under the thread's hands, and the thread ends with the process. What is still queued is not played out.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stop = true;
        _wake.Set();
        if (_thread is not null && !_thread.Join(EndTimeout)) return;
        _output.Dispose();
        _wake.Dispose();
    }
}

/// <summary>Largest of the values of the last seconds, kept in <paramref name="buckets"/> spans of <paramref name="seconds"/> each.</summary>
internal sealed class RecentMaximum(double seconds, int buckets)
{
    // one span more than counted: the newest is not full yet
    private readonly double[] _most = new double[buckets + 1];
    private long _bucket;

    public double Value { get; private set; }

    public void Add(double now, double value)
    {
        long bucket = (long)(now / seconds);
        // a long pause clears every span once
        for (long i = Math.Max(_bucket + 1, bucket - _most.Length + 1); i <= bucket; i++) _most[i % _most.Length] = 0;
        _bucket = bucket;
        ref double most = ref _most[bucket % _most.Length];
        if (value > most) most = value;
        Value = _most.Max();
    }
}
