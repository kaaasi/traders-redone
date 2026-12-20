using Traders.Audio.Opl;

namespace Traders.App.Audio;

/// <summary>A sound device that plays queued 16-bit mono PCM.</summary>
public interface IPcmOutput : IDisposable
{
    int SampleRate { get; }

    /// <summary>Samples submitted and not yet taken by the device (the device's own buffer not counted).</summary>
    int QueuedSamples { get; }

    /// <summary>Samples the device takes from the queue at a time (its own buffer).</summary>
    int DeviceSamples { get; }

    void Submit(ReadOnlySpan<short> samples);
}

/// <summary>
/// Sound output of the host: OPL2 synthesis fed by <see cref="Write"/> (writes stamped with timer ticks) and pumped into the
/// sound device by <see cref="Update"/>, once per host update. The queue is kept at a fill target that follows the host's
/// update intervals (fix ton-latenz, #447): the longest interval of the last <see cref="Window"/> plus one device buffer and
/// <see cref="MarginSamples"/>, raised by <see cref="BoostStep"/> after every dry run of the device and lowered again after
/// <see cref="BoostDecay"/> without one, between <see cref="MinFillSamples"/> and <see cref="MaxFillSamples"/>. The scheduler
/// is steered each update so that a write of the current tick leaves the queue <see cref="Lead"/> samples later (fill target
/// plus <see cref="GuardSamples"/>): the delay from the tick to the device is that lead, also after the device ran dry.
/// Without a sound device (<see cref="Create"/> fails to open one) the host runs on silently: writes are dropped.
/// </summary>
// [APPROX] Host part, no counterpart in the original (OPL2 written directly, sound at once). Bounds of #447:
// fill target ≥ longest update + one device buffer, so the device never takes from an empty queue between two updates;
// intervals over StallSeconds (window moved, debugger, start) are stalls, not the update rate, and only raise the boost.
public sealed class HostAudio : IDisposable
{
    public const int DefaultSampleRate = 44_100;

    /// <summary>Reserve of the fill target beyond the longest update and one device buffer (about 5.8 ms).</summary>
    public const int MarginSamples = 256;

    /// <summary>Distance between the queue's end after an update and a write of that update's tick (about 2.9 ms).</summary>
    public const int GuardSamples = 128;

    /// <summary>Raise of the fill target after a dry run of the device.</summary>
    public const int BoostStep = 256;

    /// <summary>Largest raise of the fill target by dry runs.</summary>
    public const int MaxBoost = 2048;

    /// <summary>Update intervals of this length count for the fill target.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(2);

    /// <summary>One <see cref="BoostStep"/> of the raise is taken back after this time without a dry run.</summary>
    public static readonly TimeSpan BoostDecay = TimeSpan.FromSeconds(10);

    /// <summary>Update intervals above this are stalls: they do not count for the fill target.</summary>
    public const double StallSeconds = 0.1;

    private readonly IPcmOutput? _output;
    private readonly OplScheduler? _scheduler;
    private readonly short[] _buffer;
    private readonly int _rate;
    private readonly Queue<(TimeSpan At, long Samples)> _intervals = new();
    private TimeSpan _time, _sinceDry;

    public HostAudio(IPcmOutput? output)
    {
        _output = output;
        _rate = output?.SampleRate ?? DefaultSampleRate;
        _buffer = new short[_rate / 60];
        DeviceSamples = Math.Max(1, output?.DeviceSamples ?? SdlPcmOutput.DeviceSamplesRequested);
        MinFillSamples = DeviceSamples + MarginSamples;
        MaxFillSamples = Math.Max(MinFillSamples, _rate / 10);
        FillTarget = Math.Clamp(_rate / 30 + DeviceSamples + MarginSamples, MinFillSamples, MaxFillSamples);
        if (output is not null) _scheduler = new OplScheduler(_rate, latencySamples: GuardSamples);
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

    /// <summary>True when no sound device is open.</summary>
    public bool IsSilent => _output is null;

    /// <summary>The scheduler (null when silent).</summary>
    public OplScheduler? Scheduler => _scheduler;

    /// <summary>Samples of the device's buffer (taken from the queue at a time).</summary>
    public int DeviceSamples { get; }

    /// <summary>Smallest fill target: one device buffer and the margin.</summary>
    public int MinFillSamples { get; }

    /// <summary>Largest fill target: 100 ms.</summary>
    public int MaxFillSamples { get; }

    /// <summary>Samples the queue is filled to by the last update.</summary>
    public int FillTarget { get; private set; }

    /// <summary>Delay in samples from a write's tick to the moment its sample leaves the queue (fill target plus guard).</summary>
    public int Lead => FillTarget + GuardSamples;

    /// <summary>Current raise of the fill target by dry runs.</summary>
    public int Boost { get; private set; }

    /// <summary>Samples found in the queue by the last update before topping it up.</summary>
    public int LastQueued { get; private set; }

    /// <summary>Smallest <see cref="LastQueued"/> since <see cref="ResetLowest"/> (the sound log's band), −1 before the first.</summary>
    public int LowestQueued { get; private set; } = -1;

    /// <summary>Starts a new period for <see cref="LowestQueued"/>.</summary>
    public void ResetLowest() => LowestQueued = -1;

    /// <summary>OPL2 register write at host timer tick <paramref name="tick"/>.</summary>
    public void Write(long tick, byte register, byte value) => _scheduler?.Enqueue(new OplWrite(tick, register, value));

    /// <summary>Updates that found the device queue empty after the first submission (the device ran dry: a gap in the sound).</summary>
    public int Starved { get; private set; }

    /// <summary>Submissions so far.</summary>
    public long Submitted { get; private set; }

    /// <summary>
    /// Tops the device queue up to the fill target; call once per host update with the timer tick reached
    /// (<paramref name="tick"/>, the tick of the newest writes) and the host time since the last update.
    /// </summary>
    public void Update(long tick, TimeSpan elapsed)
    {
        if (_output is null || _scheduler is null) return;
        int queued = _output.QueuedSamples;
        LastQueued = queued;
        if (Submitted > 0) LowestQueued = LowestQueued < 0 ? queued : Math.Min(LowestQueued, queued);
        long elapsedSamples = elapsed.Ticks * _rate / TimeSpan.TicksPerSecond;
        _time += elapsed;
        if (Submitted > 0 && queued == 0)
        {
            Starved++;
            Boost = Math.Min(MaxBoost, Boost + BoostStep);
            _sinceDry = TimeSpan.Zero;
        }
        else
        {
            _sinceDry += elapsed;
            if (_sinceDry >= BoostDecay && Boost > 0)
            {
                Boost -= BoostStep;
                _sinceDry = TimeSpan.Zero;
            }
        }
        if (elapsed.TotalSeconds <= StallSeconds && Submitted > 0) _intervals.Enqueue((_time, elapsedSamples));
        while (_intervals.Count > 0 && _time - _intervals.Peek().At > Window) _intervals.Dequeue();
        long longest = _intervals.Count > 0 ? _intervals.Max(i => i.Samples) : _rate / 30;
        FillTarget = (int)Math.Clamp(longest + DeviceSamples + MarginSamples + Boost, MinFillSamples, MaxFillSamples);

        _scheduler.Steer(tick, queued, elapsedSamples, Lead);
        for (int need = FillTarget - queued; need > 0;)
        {
            var chunk = _buffer.AsSpan(0, Math.Min(need, _buffer.Length));
            _scheduler.Render(chunk);
            _output.Submit(chunk);
            Submitted++;
            need -= chunk.Length;
        }
    }

    public void Dispose() => _output?.Dispose();
}
