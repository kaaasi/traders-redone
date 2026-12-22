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
/// <see cref="LongestUpdate"/> too, #454 F1) and the device's bursts (<see cref="Burst"/>, #465), and grows by a device buffer
/// after a dry run that no burst explains. A single long update (30–50 ms in a menu at 120 Hz) is covered without that reserve on
/// top (<see cref="Rhythm"/>, fix ton-extra, #471). The scheduler places a write one fill and one burst (at least a device period) after the sample the device is playing, shifted
/// by its tick's distance from the host time (<see cref="SetHostTime"/>), and holds that lead in a band of
/// <see cref="SlackFor"/> (<see cref="OplScheduler"/>): a write sounds a fixed time after its tick, the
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

    /// <summary>
    /// Share of the updates of the last <see cref="Window"/> that may be longer than the host's rhythm by more than
    /// <see cref="Reserve"/> and still count as single long updates (<see cref="Rhythm"/>).
    /// </summary>
    // [APPROX] Host choice (#471 F2): 14 of the 480 updates of 4 s at 120 Hz, 7 of 240 at 60 Hz – a long update every 0.6 s or
    // rarer is single; below 34 updates per window (a slow host, the first second) every update belongs to the rhythm.
    public const double SingleShare = 0.03;

    /// <summary>
    /// Lead (fill and burst) up to which a single long update is covered with a spare device period; above it the spare one is
    /// left out if the lead then stays within it (<see cref="CoverFor"/>).
    /// </summary>
    // [APPROX] Host choice (#471 F2): the DOSBox chain is heard 73–84 ms after the event (docs/analyse/TON.md §8); the simulated
    // WASAPI device plays a write up to 16 ms after its lead (its period of 10 ms and one of 256 samples): 84 − 16 ms.
    public static readonly TimeSpan MostSingleLead = TimeSpan.FromMilliseconds(68);

    private readonly IPcmOutput? _output;
    private readonly OplScheduler? _scheduler;
    private short[] _buffer = [];
    private readonly List<TimeSpan> _updates = [];
    private readonly List<TimeSpan> _long = [];
    private readonly List<TimeSpan> _top = [];
    private TimeSpan _windowTotal, _sinceStarved, _recurring, _dry;

    public HostAudio(IPcmOutput? output)
    {
        _output = output;
        int rate = output?.SampleRate ?? DefaultSampleRate;
        DeviceSamples = output is { DeviceSamples: > 0 } ? output.DeviceSamples : SdlPcmOutput.RequestedDeviceSamples;
        Fill = FillFor(DefaultUpdate, rate, DeviceSamples, 0);
        Burst = DeviceSamples;
        if (output is not null)
            _scheduler = new OplScheduler(rate, latencySamples: Fill + Burst) { SlackSamples = SlackFor(DeviceSamples, Burst) };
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
    /// <remarks>
    /// A device that pulls in bursts (SDL2 over WASAPI: two periods at once every 10 ms, fix ton-wasapi #465) takes up to
    /// <paramref name="burst"/> samples more than an update's length (<see cref="Burst"/>); with <paramref name="burst"/> at most
    /// one period (0: one period) the fill is the one above.
    /// </remarks>
    public static int FillFor(TimeSpan longest, int rate, int chunk, int extra, int burst = 0)
    {
        long u = (long)Math.Ceiling(Math.Min(longest.TotalSeconds, MaxUpdate.TotalSeconds) * rate);
        long reserve = ReservePeriods(rate, chunk);
        // periods the device takes during an update of u samples: ⌊(u + burst − chunk) / chunk⌋ + 1 (⌊u / chunk⌋ + 1 for one period)
        long over = Math.Max(burst, chunk) - chunk;
        return (int)(((u + over) / chunk + 1 + reserve + extra) * chunk);
    }

    private static int ReservePeriods(int rate, int chunk) => Math.Max(1, (int)Math.Ceiling(Reserve.TotalSeconds * rate / chunk));

    /// <summary>
    /// Queue fill that covers a single long update of <paramref name="update"/> (<see cref="Rhythm"/>): the periods the device
    /// takes during it as in <see cref="FillFor"/> and one spare instead of <see cref="Reserve"/> and the extra ones (the jitter
    /// they are for is that of the rhythm). The spare one is left out where that keeps the lead within <see cref="MostSingleLead"/>.
    /// </summary>
    public static int CoverFor(TimeSpan update, int rate, int chunk, int burst)
    {
        int fill = FillFor(update, rate, chunk, 1 - ReservePeriods(rate, chunk), burst);
        double most = MostSingleLead.TotalSeconds * rate - Math.Max(burst, chunk);
        return fill > most && fill - chunk <= most ? fill - chunk : fill;
    }

    /// <summary>Band above the scheduler's lead for device periods of <paramref name="chunk"/> and bursts of <paramref name="burst"/>.</summary>
    public static int SlackFor(int chunk, int burst) => (SlackChunks - 1) * chunk + Math.Max(burst, chunk);

    /// <summary>
    /// Band above the scheduler's lead, in device periods, in which a write lands without a correction: the playing sample is
    /// known only to a device period (SDL takes whole periods from the queue), so the lead of a write varies by one period
    /// against the host clock; one period more before the scheduler pulls writes back (device slower than the host clock, or
    /// it ran dry and fell behind).
    /// </summary>
    public const int SlackChunks = 2;

    /// <summary>
    /// How far the device ran ahead of the host clock at most (at least one device period, at most <see cref="MaxBurst"/>): the
    /// largest rise of its position (samples taken from the queue) against the host time within <see cref="RiseWindow"/>, over the
    /// updates of the last <see cref="StallWindow"/>; a larger one counts at once, one a device period or more smaller after
    /// <see cref="BurstHold"/>.
    /// SDL takes whole periods, so the playing sample (rendered minus queued) runs ahead of the host clock by up to one period;
    /// SDL2 over WASAPI takes two periods at once every 10 ms and nothing in between (Windows measurement #447, fix ton-wasapi
    /// #465), so it runs ahead by up to a burst and the WASAPI period. The fill covers it (<see cref="FillFor"/>), the scheduler
    /// places writes one fill and one burst after the playing sample (one period before #465) and lets them vary by a burst and a
    /// period (<see cref="SlackFor"/>; two periods before) – the lead does not follow the device's bursts by re-anchoring. With
    /// one period it is the output of #447–#459 unchanged.
    /// </summary>
    public int Burst { get; private set; }

    /// <summary>Largest burst <see cref="Burst"/> takes into account.</summary>
    // [APPROX] Host choice (#465): a device that takes more than 0.1 s at once beyond the update runs dry anyway.
    public static readonly TimeSpan MaxBurst = TimeSpan.FromSeconds(0.1);

    private readonly List<double> _excess = [];
    private readonly List<(TimeSpan At, double Deviation)> _rises = [];
    private double _deviation;
    private TimeSpan _sinceRise, _sinceBurst;

    /// <summary>Host time a <see cref="Burst"/> is held while the device takes a period or more less (as <see cref="ExtraHold"/>).</summary>
    // [APPROX] Host choice (#465): the largest bursts of the simulated WASAPI device (wake-ups up to 3 ms late) recur within it.
    public static readonly TimeSpan BurstHold = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Host time over which the rise of the device's position against the host clock is taken for <see cref="Burst"/>: a burst and
    /// the quiet time before it (WASAPI: 10 ms), short enough that a device clock 1 % fast adds only a few samples.
    /// </summary>
    // [APPROX] Host choice (#465): five WASAPI periods.
    public static readonly TimeSpan RiseWindow = TimeSpan.FromMilliseconds(50);

    /// <summary>True when no sound device is open.</summary>
    public bool IsSilent => _output is null;

    /// <summary>The scheduler (null when silent).</summary>
    public OplScheduler? Scheduler => _scheduler;

    /// <summary>Samples per device period (the device's buffer).</summary>
    public int DeviceSamples { get; }

    /// <summary>Samples the queue holds after the last update (the scheduler's lead behind the playing sample).</summary>
    public int Fill { get; private set; }

    /// <summary>
    /// Extra device buffers after dry runs. After dry runs in single long updates only (<see cref="StarveReason.Single"/>) they
    /// raise <see cref="Fill"/> no further than such an update needs (<see cref="CoverFor"/>).
    /// </summary>
    public int Extra { get; private set; }

    /// <summary>
    /// Update length the fill is sized for: the longest update of the last <see cref="Window"/> up to
    /// <see cref="LongestUpdate"/>; with more than <see cref="StallsPerWindow"/> longer ones in the last
    /// <see cref="StallWindow"/> the longest of those apart from the <see cref="StallsPerWindow"/> longest, if longer (the host's
    /// slow rhythm, #454 F1, or recurring stalls, #458 F1), held while one longer update is in that window (#458 F2).
    /// </summary>
    public TimeSpan Longest { get; private set; } = DefaultUpdate;

    /// <summary>
    /// The host's rhythm: <see cref="Longest"/> without single long updates, i.e. the longest update of the last
    /// <see cref="Window"/> that is at most <see cref="Reserve"/> longer than all but <see cref="SingleShare"/> of them. The fill
    /// keeps its reserve and the extra device buffers for the rhythm; a longer single update (30–50 ms while a menu runs at
    /// 120 Hz) only has to be covered itself (<see cref="CoverFor"/>). Before fix ton-extra (#471 F2) reserve and extra buffers
    /// came on top of it: the key-on was heard up to 98 ms after its tick, later than in DOSBox (73–84 ms).
    /// </summary>
    public TimeSpan Rhythm { get; private set; } = DefaultUpdate;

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

    /// <summary>Why the device ran dry (sound log, fix ton-wasapi #465).</summary>
    public enum StarveReason
    {
        /// <summary>The update was longer than the fill was sized for (<see cref="Longest"/>, at least <see cref="LongestUpdate"/>).</summary>
        Stall,

        /// <summary>An update within the rhythm: the updates came less regularly than measured (one more device buffer).</summary>
        Irregular,

        /// <summary>The device took more beyond the update's length than <see cref="Burst"/> (bursts; no extra buffer, #465).</summary>
        Burst,

        /// <summary>
        /// A single update up to <see cref="LongestUpdate"/> but longer than the rhythm and its reserve (<see cref="Rhythm"/>; one
        /// more device buffer, at most up to the fill for such an update, #471).
        /// </summary>
        Single,
    }

    /// <summary>Reason of the most recent dry run (<see cref="Starved"/>).</summary>
    public StarveReason LastStarveReason { get; private set; }

    /// <summary>Samples the queue held after the previous update (the fill the device ran down in the last update).</summary>
    public int QueuedAfterPrevious { get; private set; }

    private int _queuedAfter;

    /// <summary>Submissions to the device so far.</summary>
    public long Submitted { get; private set; }

    /// <summary>Tops up the device queue assuming an update of <see cref="DefaultUpdate"/>.</summary>
    public void Update() => Update(DefaultUpdate);

    /// <summary>
    /// Tops up the device queue to <see cref="Fill"/>; call once per host update, after its work, with the time since the last top-up
    /// <paramref name="elapsed"/> (<see cref="TopUpTimer"/>, #473).
    /// </summary>
    public void Update(TimeSpan elapsed)
    {
        if (_output is null || _scheduler is null) return;
        int rate = _output.SampleRate;
        // longer than the queue was filled for: a stall (also the first updates of a slow rhythm, before it is taken as one)
        bool stall = elapsed > (Longest > LongestUpdate ? Longest : LongestUpdate);
        int queued = _output.QueuedSamples;
        // samples the device took during this update beyond its length (a lower bound when it ran dry)
        double excess = double.NegativeInfinity;
        if (Submitted > 0)
        {
            // the device's position against the host clock (samples taken from the queue minus host time; a lower bound when it
            // ran dry) and how far it rose within the last RiseWindow: a burst taken ahead of the clock
            double low = _deviation;
            _deviation += _queuedAfter - queued - elapsed.TotalSeconds * rate;
            _sinceRise += elapsed;
            foreach (var (at, d) in _rises)
                if (_sinceRise - at <= RiseWindow && d < low) low = d;
            excess = _deviation - low;
            _rises.RemoveAll(r => _sinceRise - r.At > RiseWindow);
            _rises.Add((_sinceRise, _deviation));
        }
        int burstBefore = Burst;
        var rhythmBefore = Rhythm;
        _updates.Add(elapsed);
        _excess.Add(excess);
        _windowTotal += elapsed;
        int drop = 0;
        while (_windowTotal > StallWindow && _updates.Count - drop > 1) _windowTotal -= _updates[drop++];
        _updates.RemoveRange(0, drop);
        _excess.RemoveRange(0, drop);
        // the longest regular update of the last Window (newest first, as long as they fit into it; the newest always) and the
        // updates beyond LongestUpdate of the StallWindow
        var longest = TimeSpan.Zero;
        var recent = TimeSpan.Zero;
        double burst = DeviceSamples;
        _long.Clear();
        for (int i = _updates.Count - 1; i >= 0; i--)
        {
            var u = _updates[i];
            recent += u;
            if (u > LongestUpdate) _long.Add(u);
            else if (u > longest && (recent <= Window || i == _updates.Count - 1)) longest = u;
            if (_excess[i] > burst) burst = _excess[i];
        }
        int windowBurst = (int)Math.Ceiling(Math.Min(burst, MaxBurst.TotalSeconds * rate) - 1e-6); // rounding of the host times
        // a larger burst counts at once; a smaller one only when the bursts of the last StallWindow stayed a device period or
        // more below the held one for BurstHold (the largest bursts come now and then: the fill and the lead do not swing with
        // them)
        _sinceBurst += elapsed;
        if (windowBurst > Burst - DeviceSamples)
        {
            Burst = Math.Max(Burst, windowBurst);
            _sinceBurst = TimeSpan.Zero;
        }
        else if (_sinceBurst >= BurstHold)
        {
            Burst = windowBurst;
            _sinceBurst = TimeSpan.Zero;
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
        var rhythm = _recurring > longest ? _recurring : RhythmOf(longest);
        if (_recurring > longest) longest = _recurring;
        // a window of stalls only keeps the length of before
        if (longest > TimeSpan.Zero) (Longest, Rhythm) = (longest, rhythm);
        QueuedBefore = queued;
        QueuedAfterPrevious = _queuedAfter;
        if (Submitted > 0 && queued == 0)
        {
            Starved++;
            // the device took more beyond the update's length than the fill was sized for: a burst (the fill follows it through
            // Burst), not a reason for an extra device buffer
            bool burstRun = !stall && excess > burstBefore;
            bool single = elapsed > rhythmBefore + Reserve;
            LastStarveReason = stall ? StarveReason.Stall : burstRun ? StarveReason.Burst
                : single ? StarveReason.Single : StarveReason.Irregular;
            // a dry run without a stall: the updates come less regularly than measured – one device buffer more; if only single
            // long updates ran dry, no more than the longest of them needs
            if (!stall && !burstRun)
            {
                if (Extra < MaxExtra) Extra++;
                if (!single) _dry = TimeSpan.MaxValue;
                else if (elapsed > _dry) _dry = elapsed;
            }
            _sinceStarved = TimeSpan.Zero;
        }
        else
        {
            _sinceStarved += elapsed;
            if (Extra > 0 && _sinceStarved >= ExtraHold)
            {
                if (--Extra == 0) _dry = TimeSpan.Zero;
                _sinceStarved = TimeSpan.Zero;
            }
        }
        Fill = FillFor(Rhythm, rate, DeviceSamples, Extra, Burst);
        if (Extra > 0 && _dry < TimeSpan.MaxValue)
        {
            int enough = Math.Max(FillFor(Rhythm, rate, DeviceSamples, 0, Burst), CoverFor(_dry, rate, DeviceSamples, Burst));
            Fill = Math.Min(Fill, enough);
        }
        if (Longest > Rhythm) Fill = Math.Max(Fill, CoverFor(Longest, rate, DeviceSamples, Burst));
        _scheduler.LatencySamples = Fill + Burst;
        _scheduler.SlackSamples = SlackFor(DeviceSamples, Burst);
        int need = Fill - queued;
        _queuedAfter = Math.Max(queued, Fill);
        if (need <= 0) return;
        if (_buffer.Length < need) _buffer = new short[need];
        var span = _buffer.AsSpan(0, need);
        _scheduler.Render(span);
        _output.Submit(span);
        Submitted++;
    }

    /// <summary><see cref="Rhythm"/> for the updates held, <paramref name="longest"/> being the longest regular one.</summary>
    private TimeSpan RhythmOf(TimeSpan longest)
    {
        int count = 0;
        var recent = TimeSpan.Zero;
        for (int i = _updates.Count - 1; i >= 0 && (recent += _updates[i]) <= Window; i--)
            if (_updates[i] <= LongestUpdate) count++;
        // the longest updates of the window, longest first: the single ones allowed and the next, which the rhythm reaches
        int keep = (int)(count * SingleShare) + 1;
        _top.Clear();
        recent = TimeSpan.Zero;
        for (int i = _updates.Count - 1; i >= 0 && (recent += _updates[i]) <= Window; i--)
        {
            var u = _updates[i];
            if (u > LongestUpdate || (_top.Count == keep && u <= _top[^1])) continue;
            int at = _top.Count;
            while (at > 0 && _top[at - 1] < u) at--;
            _top.Insert(at, u);
            if (_top.Count > keep) _top.RemoveAt(keep);
        }
        if (_top.Count == 0) return longest;
        var most = _top[^1] + Reserve;
        return _top.Find(u => u <= most);
    }

    public void Dispose() => _output?.Dispose();
}
