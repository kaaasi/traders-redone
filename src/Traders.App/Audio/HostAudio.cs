using Traders.Audio.Opl;

namespace Traders.App.Audio;

/// <summary>A sound device that plays queued 16-bit mono PCM samples.</summary>
public interface IPcmOutput : IDisposable
{
    int SampleRate { get; }

    /// <summary>Samples the device takes from the queue at once (its own buffer; SDL's audio thread pulls this many per period).</summary>
    int DeviceSamples { get; }

    /// <summary>Samples submitted but not yet taken by the device.</summary>
    int QueuedSamples { get; }

    void Submit(ReadOnlySpan<short> samples);
}

/// <summary>
/// Sound output of the host: OPL2 synthesis fed by <see cref="Write"/> (writes stamped with host timer ticks) and pumped
/// into the sound device by <see cref="Update"/>, once per host update. Each update tops the device queue up to
/// <see cref="Fill"/> samples, just enough that the device does not run dry before the next update (fix ton-latenz, #447):
/// the fill follows the longest host update of the last seconds (<see cref="FillFor"/>; a slow host's rhythm above
/// <see cref="LongestUpdate"/> too, #454 F1) and grows by a device buffer after a dry run. The scheduler places a write one fill and one device period after the sample the device is playing, shifted
/// by its tick's distance from the host time (<see cref="SetHostTime"/>), and holds that lead in a band of
/// <see cref="SlackChunks"/> device periods (<see cref="OplScheduler"/>): a write sounds a fixed time after its tick, the
/// queue is never overtaken, and stalls or dry runs of the device do not add up. Before #447 the writes went a fixed
/// 3 × 1/60 s after the rendered end of a queue of up to three such buffers, and every stall or dry run below 0.3 s stayed
/// in that lead. Without a sound device (<see cref="Create"/> fails to open one) the host runs on silently: writes are
/// dropped, nothing is synthesised.
/// </summary>
public sealed class HostAudio : IDisposable
{
    public const int DefaultSampleRate = 44_100;

    /// <summary>Update length assumed before the first update (the window's 60 Hz).</summary>
    public static readonly TimeSpan DefaultUpdate = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 60);

    /// <summary>
    /// Longest update the fill is sized for as long as longer ones are rare; a longer one is a stall (window moved, another
    /// program, the first frame) that empties the queue whatever its fill – it is not followed by a longer delay for minutes.
    /// More than <see cref="StallsPerWindow"/> longer updates within the <see cref="StallWindow"/> recur: they are the host's
    /// rhythm (a slow PC below 20 frames per second, fix ton-stockung, #454 F1) or stalls that come back every few seconds (fix
    /// ton-fenster, #458 F1); then the fill follows them up to <see cref="MaxUpdate"/>.
    /// </summary>
    // [APPROX] Host choice (#447): three frames of a 60 Hz display; HostGame takes over up to 0.25 s (MaxStep).
    public static readonly TimeSpan LongestUpdate = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Updates longer than <see cref="LongestUpdate"/> within the <see cref="StallWindow"/> that still count as stalls: the
    /// fill is sized for the longest update of that window apart from this many longest ones.
    /// </summary>
    // [APPROX] Host choice (#458 F1): one stall in 10 s – the first frame after the window opens (0.25 s), a long frame now and
    // then (probe: one every 20 s) – stays a stall (latency of #447 at 60 Hz). A second one within 10 s makes the fill cover
    // the shorter of the two: stalls of 50–150 ms every 1.4–4.5 s ran the device dry 1.1 to 2.9 times as long as before #447
    // when up to two per 4 s stayed stalls (#455 review F1); with a fill for 50 ms that output lost only what the stall took
    // beyond it. A host that is slow all the time runs dry in its first update only.
    public const int StallsPerWindow = 1;

    /// <summary>
    /// Host time over which updates longer than <see cref="LongestUpdate"/> are counted (<see cref="StallsPerWindow"/>). Once
    /// they recur, the fill keeps covering them while one of them is within this time (<see cref="Update(TimeSpan)"/>).
    /// </summary>
    // [APPROX] Host choice (#458 F1, F2): the review's proposal (two in 10 s); longer than the 4.5 s of the slowest pattern of
    // F1, so such stalls are always two in the window, and the hold covers stalls up to 10 s apart without swinging (F2).
    public static readonly TimeSpan StallWindow = TimeSpan.FromSeconds(10);

    /// <summary>Longest update the fill is ever sized for (HostGame's <c>MaxStep</c>: it never takes over a longer one).</summary>
    // [APPROX] Host choice (#454 F1): a host whose rhythm is longer runs the device dry anyway.
    public static readonly TimeSpan MaxUpdate = TimeSpan.FromSeconds(0.25);

    /// <summary>Host time over which the longest update up to <see cref="LongestUpdate"/> is taken.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(4);

    /// <summary>Extra device buffers after dry runs at most; one is dropped again after <see cref="ExtraHold"/> without one.</summary>
    public const int MaxExtra = 4;

    public static readonly TimeSpan ExtraHold = TimeSpan.FromSeconds(30);

    private readonly IPcmOutput? _output;
    private readonly OplScheduler? _scheduler;
    private short[] _buffer = [];
    private readonly List<TimeSpan> _updates = [];
    private readonly List<TimeSpan> _long = [];
    private TimeSpan _windowTotal, _sinceStarved, _recurring;

    public HostAudio(IPcmOutput? output)
    {
        _output = output;
        int rate = output?.SampleRate ?? DefaultSampleRate;
        DeviceSamples = output is { DeviceSamples: > 0 } ? output.DeviceSamples : SdlPcmOutput.RequestedDeviceSamples;
        Fill = FillFor(DefaultUpdate, rate, DeviceSamples, 0);
        if (output is not null)
            _scheduler = new OplScheduler(rate, latencySamples: Fill + DeviceSamples) { SlackSamples = SlackChunks * DeviceSamples };
    }

    /// <summary>
    /// Opens the default sound device over SDL2 (<see cref="SdlPcmOutput"/>; <paramref name="driver"/> and
    /// <paramref name="device"/> as there, null for SDL's choice); on any failure (no device, no SDL2) a silent instance.
    /// </summary>
    public static HostAudio Create(int sampleRate = DefaultSampleRate, TextWriter? log = null, string? driver = null,
        string? device = null)
    {
        try
        {
            var output = new SdlPcmOutput(sampleRate, device, driver);
            log?.WriteLine($"Ton: SDL2 ({output.Driver}), {sampleRate} Hz mono, Gerätepuffer {output.DeviceSamples} Samples");
            return new HostAudio(output);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException
                                      or TypeInitializationException or InvalidOperationException or PlatformNotSupportedException)
        {
            log?.WriteLine($"Ton: kein Tongerät ({e.GetType().Name}: {e.Message}) – weiter ohne Ton");
            return new HostAudio(null);
        }
    }

    /// <summary>
    /// Reserve in the queue beyond the longest update seen: an update this much longer does not run the device dry (Windows
    /// timer and vsync jitter of a few ms, a short pause of the garbage collector).
    /// </summary>
    // [APPROX] Host choice (#447), at least one device period.
    public static readonly TimeSpan Reserve = TimeSpan.FromMilliseconds(8);

    /// <summary>
    /// Queue fill after an update for host updates up to <paramref name="longest"/>: SDL takes <paramref name="chunk"/> samples
    /// per device period, so during an update of u samples it takes at most ⌊u / chunk⌋ + 1 periods; whole periods for
    /// <see cref="Reserve"/> cover a longer update, <paramref name="extra"/> more follow dry runs. 60 Hz at 44.1 kHz: 256-sample
    /// periods (2 + 1 + 2) · 256 = 1280 samples (29 ms); 512-sample periods (1 + 1 + 1) · 512 = 1536 (34.8 ms). Sized for
    /// <see cref="MaxUpdate"/> at most.
    /// </summary>
    public static int FillFor(TimeSpan longest, int rate, int chunk, int extra)
    {
        long u = (long)Math.Ceiling(Math.Min(longest.TotalSeconds, MaxUpdate.TotalSeconds) * rate);
        long reserve = Math.Max(1, (long)Math.Ceiling(Reserve.TotalSeconds * rate / chunk));
        return (int)((u / chunk + 1 + reserve + extra) * chunk);
    }

    /// <summary>
    /// Band above the scheduler's lead, in device periods, in which a write lands without a correction: the playing sample is
    /// known only to a device period (SDL takes whole periods from the queue), so the lead of a write varies by one period
    /// against the host clock; one period more before the scheduler pulls writes back (device slower than the host clock, or
    /// it ran dry and fell behind).
    /// </summary>
    public const int SlackChunks = 2;

    /// <summary>True when no sound device is open.</summary>
    public bool IsSilent => _output is null;

    /// <summary>The scheduler (null when silent).</summary>
    public OplScheduler? Scheduler => _scheduler;

    /// <summary>Samples per device period (the device's buffer).</summary>
    public int DeviceSamples { get; }

    /// <summary>Samples the queue holds after the last update (the scheduler's lead behind the playing sample).</summary>
    public int Fill { get; private set; }

    /// <summary>Extra device buffers in <see cref="Fill"/> after dry runs.</summary>
    public int Extra { get; private set; }

    /// <summary>
    /// Update length the fill is sized for: the longest update of the last <see cref="Window"/> up to
    /// <see cref="LongestUpdate"/>; with more than <see cref="StallsPerWindow"/> longer ones in the last
    /// <see cref="StallWindow"/> the longest of those apart from the <see cref="StallsPerWindow"/> longest, if longer (the host's
    /// slow rhythm, #454 F1, or recurring stalls, #458 F1), held while one longer update is in that window (#458 F2).
    /// </summary>
    public TimeSpan Longest { get; private set; } = DefaultUpdate;

    /// <summary>Samples queued at the start of the last update (before topping up).</summary>
    public int QueuedBefore { get; private set; }

    private long? _hostNow;

    /// <summary>
    /// Host time in PIT clocks (<see cref="Timing.HostClock.Clocks"/>) for the writes that follow: a write is placed by its tick's
    /// distance from it (<see cref="OplScheduler.Enqueue(OplWrite, long, long?)"/>). Without it a write's tick counts as now.
    /// </summary>
    public void SetHostTime(long pitClocks)
    {
        if (_output is not null) _hostNow = OplClock.Pit.SampleAt(pitClocks, _output.SampleRate);
    }

    /// <summary>OPL2 register write at host timer tick <paramref name="tick"/>.</summary>
    public void Write(long tick, byte register, byte value)
    {
        if (_scheduler is null) return;
        // the sample the device is playing now: everything rendered minus what still waits in the queue
        _scheduler.Enqueue(new OplWrite(tick, register, value), _scheduler.Rendered - _output!.QueuedSamples, _hostNow);
    }

    /// <summary>Updates that found the device queue empty after the first buffer (the device ran dry: a gap in the sound).</summary>
    public int Starved { get; private set; }

    /// <summary>Submissions to the device so far.</summary>
    public long Submitted { get; private set; }

    /// <summary>Tops up the device queue assuming an update of <see cref="DefaultUpdate"/>.</summary>
    public void Update() => Update(DefaultUpdate);

    /// <summary>Tops up the device queue to <see cref="Fill"/>; call once per host update with its length <paramref name="elapsed"/>.</summary>
    public void Update(TimeSpan elapsed)
    {
        if (_output is null || _scheduler is null) return;
        int rate = _output.SampleRate;
        // longer than the queue was filled for: a stall (also the first updates of a slow rhythm, before it is taken as one)
        bool stall = elapsed > (Longest > LongestUpdate ? Longest : LongestUpdate);
        _updates.Add(elapsed);
        _windowTotal += elapsed;
        int drop = 0;
        while (_windowTotal > StallWindow && _updates.Count - drop > 1) _windowTotal -= _updates[drop++];
        _updates.RemoveRange(0, drop);
        // the longest regular update of the last Window (newest first, as long as they fit into it; the newest always) and the
        // updates beyond LongestUpdate of the StallWindow
        var longest = TimeSpan.Zero;
        var recent = TimeSpan.Zero;
        _long.Clear();
        for (int i = _updates.Count - 1; i >= 0; i--)
        {
            var u = _updates[i];
            recent += u;
            if (u > LongestUpdate) _long.Add(u);
            else if (u > longest && (recent <= Window || i == _updates.Count - 1)) longest = u;
        }
        if (_long.Count > StallsPerWindow)
        {
            // more long updates than stalls: they recur (the host's rhythm, or stalls every few seconds) – size the fill for the
            // longest apart from the stalls
            _long.Sort();
            _recurring = _long[_long.Count - 1 - StallsPerWindow];
        }
        // no long update left in the StallWindow: they no longer recur; while one is left, the recurring length is held (a
        // stall every few seconds leaves one in the window until the next comes: the fill does not swing with them, #458 F2)
        else if (_long.Count == 0) _recurring = TimeSpan.Zero;
        if (_recurring > longest) longest = _recurring;
        // a window of stalls only keeps the length of before
        if (longest > TimeSpan.Zero) Longest = longest;
        int queued = _output.QueuedSamples;
        QueuedBefore = queued;
        if (Submitted > 0 && queued == 0)
        {
            Starved++;
            // a dry run without a stall: the updates come less regularly than measured – one device buffer more
            if (!stall && Extra < MaxExtra) Extra++;
            _sinceStarved = TimeSpan.Zero;
        }
        else
        {
            _sinceStarved += elapsed;
            if (Extra > 0 && _sinceStarved >= ExtraHold)
            {
                Extra--;
                _sinceStarved = TimeSpan.Zero;
            }
        }
        Fill = FillFor(Longest, rate, DeviceSamples, Extra);
        _scheduler.LatencySamples = Fill + DeviceSamples;
        _scheduler.SlackSamples = SlackChunks * DeviceSamples;
        int need = Fill - queued;
        if (need <= 0) return;
        if (_buffer.Length < need) _buffer = new short[need];
        var span = _buffer.AsSpan(0, need);
        _scheduler.Render(span);
        _output.Submit(span);
        Submitted++;
    }

    public void Dispose() => _output?.Dispose();
}
