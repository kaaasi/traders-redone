using Traders.Audio.Opl;

namespace Traders.App.Audio;

/// <summary>
/// Places OPL2 writes stamped with host timer ticks (<see cref="Timing.HostClock.Ticks"/>, PIT divisor 4000h) onto the
/// output sample stream. The output is rendered on demand of the sound device, so its position can drift against the host
/// clock (separate oscillators, stalls, dry runs of the device). Each write goes to <c>sample(tick) + offset</c>; the offset
/// is (re)anchored to "playing sample + latency" when a write would land in the past of the rendered stream (a stall costs
/// one re-anchoring, never a gap in the output); when it would land more than <see cref="SlackSamples"/> beyond that while
/// earlier writes are still waiting (device slower than the host clock, or the device ran dry and fell behind) the offset is
/// pulled back in small steps. The playing sample is given with each write (<see cref="Enqueue(OplWrite, long)"/>: rendered
/// minus still queued, fix ton-latenz #447); without it the rendered position stands in. Targets never go backwards, so the
/// order of writes is kept. Single-threaded.
/// </summary>
public sealed class OplScheduler
{
    /// <summary>Why the offset was set anew (<see cref="Anchorings"/>; sound log, fix ton-wasapi #465).</summary>
    public enum AnchorReason
    {
        /// <summary>The first write.</summary>
        First,

        /// <summary>The write would land in the rendered past: the device or the host stalled.</summary>
        Past,

        /// <summary>Above the band, and no earlier write waits beyond the new anchor.</summary>
        AheadIdle,

        /// <summary>Above the band, and the previous write is a second or more back.</summary>
        AheadPause,
    }

    private readonly int[] _byReason = new int[4];

    private readonly OplStream _stream;
    private readonly Queue<(long Sample, byte Register, byte Value)> _pending = new();
    private readonly OplClock _clock;
    private long _offset;
    private bool _anchored;
    private long _lastTarget;
    private long _lastBase;

    /// <param name="sampleRate">Output rate in Hz.</param>
    /// <param name="latencySamples">Distance between the playing sample and a newly anchored write.</param>
    /// <param name="clock">Unit of the write ticks (default: the game's timer tick).</param>
    public OplScheduler(int sampleRate, int latencySamples, OplClock? clock = null)
    {
        if (latencySamples < 0) throw new ArgumentOutOfRangeException(nameof(latencySamples));
        _stream = new OplStream(sampleRate);
        _clock = clock ?? OplClock.TimerTick;
        LatencySamples = latencySamples;
        SlackSamples = 3 * latencySamples + sampleRate / 10;
    }

    public int SampleRate => _stream.SampleRate;

    /// <summary>Distance between the playing sample and a newly anchored write (the host sets it to its queue fill).</summary>
    public int LatencySamples
    {
        get => _latency;
        set => _latency = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Band above <see cref="LatencySamples"/> in which a write may land without a correction: writes of one host update carry
    /// ticks up to one update old. Default 3 · latency + 0.1 s (the band before fix ton-latenz, measured from the render position).
    /// </summary>
    public int SlackSamples
    {
        get => _slack;
        set => _slack = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    private int _latency, _slack;

    /// <summary>Output samples rendered so far.</summary>
    public long Rendered => _stream.SamplesRendered;

    /// <summary>Number of times the tick-to-sample offset was set (first write, stall or jump ahead).</summary>
    public int Anchorings { get; private set; }

    /// <summary>Re-anchorings for <paramref name="reason"/> so far.</summary>
    public int AnchoringsFor(AnchorReason reason) => _byReason[(int)reason];

    /// <summary>Reason of the most recent anchoring.</summary>
    public AnchorReason LastAnchorReason { get; private set; }

    /// <summary>
    /// Shift of the most recent anchoring in samples: the new target of the write minus the target it would have had with the
    /// old offset (negative: pulled closer; 0 for the first write).
    /// </summary>
    public long LastAnchorShift { get; private set; }

    /// <summary>Writes waiting for their sample position.</summary>
    public int Pending => _pending.Count;

    /// <summary>Sample position of the most recently queued write (writes never move backwards).</summary>
    public long LastTarget => _lastTarget;

    /// <summary>Number of small offset corrections that pulled writes closer after the device played slower than the host clock.</summary>
    public int Corrections { get; private set; }

    /// <summary>Queues a register write for tick <paramref name="write"/>.Tick, the rendered position taken as the playing sample.</summary>
    public void Enqueue(OplWrite write) => Enqueue(write, Rendered);

    /// <summary>
    /// Queues a register write for tick <paramref name="write"/>.Tick while the device plays sample <paramref name="playing"/>
    /// (at most <see cref="Rendered"/>) and the host clock stands at sample <paramref name="hostNow"/> of the tick clock's
    /// sample scale (<see cref="OplClock.SampleAt"/>; null: the write's tick is taken as now). With the host time a write is
    /// placed by its own tick: a tick that is older than the host time (the ticks of the past update) or ahead of it (the
    /// computing time runs the original's work of a retrace at once, #429) keeps that distance to "playing + latency".
    /// </summary>
    public void Enqueue(OplWrite write, long playing, long? hostNow = null)
    {
        long baseSample = _clock.SampleAt(write.Tick, SampleRate);
        long target = baseSample + _offset;
        long now = Rendered;
        playing = Math.Min(playing, now);
        // where the write belongs: one latency after the playing sample, shifted by its tick's distance from the host time
        long desired = playing + LatencySamples + (hostNow is long host ? baseSample - host : 0);
        // a fresh anchor never goes into the rendered past
        long anchor = Math.Max(now, desired);
        long limit = desired + SlackSamples;
        // too far ahead: re-anchoring loses nothing when no earlier write waits beyond the new anchor or the previous write
        // is a second or more back (nothing to squeeze); otherwise correct gradually below
        bool ahead = target > Math.Max(limit, anchor);
        bool aheadHard = ahead && (_lastTarget <= anchor || baseSample - _lastBase >= SampleRate);
        if (!_anchored || target < now || aheadHard)
        {
            // first write, stall or a clean jump ahead: start over at "playing + latency"
            var reason = !_anchored ? AnchorReason.First
                : target < now ? AnchorReason.Past
                : _lastTarget <= anchor ? AnchorReason.AheadIdle
                : AnchorReason.AheadPause;
            LastAnchorShift = _anchored ? anchor - target : 0;
            LastAnchorReason = reason;
            _byReason[(int)reason]++;
            _offset = anchor - baseSample;
            _anchored = true;
            Anchorings++;
            target = baseSample + _offset;
        }
        else if (ahead)
        {
            // the device plays slower than the host clock or fell behind it: pull the offset back in small steps (a quarter
            // of the tick distance to the previous write at most), so writes keep their distinct sample positions and their
            // order instead of piling up on the last target while the render position catches up
            long step = Math.Max(0, baseSample - _lastBase) / 4;
            _offset = Math.Max(anchor - baseSample, _offset - step);
            Corrections++;
            target = baseSample + _offset;
        }
        target = Math.Max(target, _lastTarget);
        _lastTarget = target;
        _lastBase = baseSample;
        _pending.Enqueue((target, write.Register, write.Value));
    }

    /// <summary>Renders the next <paramref name="output"/>.Length samples, applying due writes at their positions.</summary>
    public void Render(Span<short> output)
    {
        int done = 0;
        while (done < output.Length)
        {
            while (_pending.Count > 0 && _pending.Peek().Sample <= Rendered)
            {
                var w = _pending.Dequeue();
                _stream.Write(w.Register, w.Value);
            }
            long until = _pending.Count > 0 ? _pending.Peek().Sample : long.MaxValue;
            int n = (int)Math.Min(output.Length - done, until - Rendered);
            _stream.Render(output.Slice(done, n));
            done += n;
        }
    }
}
