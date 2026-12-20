using Traders.Audio.Opl;

namespace Traders.App.Audio;

/// <summary>
/// Places OPL2 writes stamped with host timer ticks (<see cref="Timing.HostClock.Ticks"/>, PIT divisor 4000h) onto the
/// output sample stream. The output is rendered on demand of the sound device, so its position can drift against the host
/// clock (separate oscillators, stalls). Each write goes to <c>sample(tick) + offset</c>; the offset is (re)anchored to
/// "now + latency" when a write would land in the past (a stall costs one re-anchoring, never a gap in the output); when it
/// would land too far ahead while earlier writes are still waiting (device slower than the host clock) the offset is pulled
/// back in small steps. Targets never
/// go backwards, so the order of writes is kept. Single-threaded.
/// <para>
/// With <see cref="Steer"/> (the host, once per update; fix ton-latenz, #447) the offset follows the device: a write of the
/// current tick goes to the play position (render position minus queued samples) plus a lead. Small deviations are taken out
/// at <see cref="SlewPermille"/> of the samples played, so the spacing of the writes changes by at most that; a write
/// that would sound more than <see cref="JumpSamples"/> too late (the device ran dry: stall, start) moves at once together with
/// the writes still waiting, so the sound skips what the stall swallowed instead of staying late.
/// </para>
/// </summary>
public sealed class OplScheduler
{
    private readonly OplStream _stream;
    private readonly Queue<(long Sample, byte Register, byte Value)> _pending = new();
    private readonly OplClock _clock;
    private long _offset;
    private bool _anchored;
    private long _lastTarget;
    private long _lastBase;

    /// <param name="sampleRate">Output rate in Hz.</param>
    /// <param name="latencySamples">Distance between the render position and a newly anchored write.</param>
    /// <param name="clock">Unit of the write ticks (default: the game's timer tick).</param>
    public OplScheduler(int sampleRate, int latencySamples, OplClock? clock = null)
    {
        if (latencySamples < 0) throw new ArgumentOutOfRangeException(nameof(latencySamples));
        _stream = new OplStream(sampleRate);
        _clock = clock ?? OplClock.TimerTick;
        LatencySamples = latencySamples;
    }

    public int SampleRate => _stream.SampleRate;

    public int LatencySamples { get; }

    /// <summary>Output samples rendered so far.</summary>
    public long Rendered => _stream.SamplesRendered;

    /// <summary>Number of times the tick-to-sample offset was set (first write, stall or jump ahead).</summary>
    public int Anchorings { get; private set; }

    /// <summary>Writes waiting for their sample position.</summary>
    public int Pending => _pending.Count;

    /// <summary>Sample position of the most recently queued write (writes never move backwards).</summary>
    public long LastTarget => _lastTarget;

    /// <summary>Number of small offset corrections that pulled writes closer after the device played slower than the host clock.</summary>
    public int Corrections { get; private set; }

    /// <summary>Largest correction of the offset per sample played, in thousandths (1 %: a tempo change of the writes far below
    /// what is heard).</summary>
    public const int SlewPermille = 10;

    /// <summary>Lateness beyond which the offset jumps instead of gliding (50 ms).</summary>
    public int JumpSamples => SampleRate / 20;

    /// <summary>Number of jumps of the offset by <see cref="Steer"/> (sound too late after a dry device).</summary>
    public int Jumps { get; private set; }

    /// <summary>Lateness of the offset found by the last <see cref="Steer"/> before its correction (samples, negative: early).</summary>
    public long LastError { get; private set; }

    /// <summary>
    /// Steers the offset (see class remarks): <paramref name="tick"/> is the newest tick, <paramref name="queued"/> the samples
    /// rendered and not yet taken by the device, <paramref name="elapsedSamples"/> the samples played since the last call and
    /// <paramref name="lead"/> the wanted distance of a write of <paramref name="tick"/> from the play position.
    /// </summary>
    public void Steer(long tick, int queued, long elapsedSamples, int lead)
    {
        long now = Rendered;
        long desired = now - queued + lead - _clock.SampleAt(tick, SampleRate);
        if (!_steered)
        {
            _steered = true;
            if (!_anchored || _pending.Count == 0)
            {
                _offset = desired;
                _anchored = true;
                LastError = 0;
                return;
            }
        }
        long error = _offset - desired;
        LastError = error;
        if (error > JumpSamples)
        {
            // too late by more than a slow correction would take out in seconds: move the offset and the waiting writes
            _offset = desired;
            Jumps++;
            int n = _pending.Count;
            long last = long.MinValue;
            for (int i = 0; i < n; i++)
            {
                var w = _pending.Dequeue();
                long t = Math.Max(Math.Max(now, w.Sample - error), last);
                last = t;
                _pending.Enqueue((t, w.Register, w.Value));
            }
            _lastTarget = n > 0 ? last : Math.Max(now, _lastTarget - error);
            return;
        }
        long step = Math.Max(1, elapsedSamples * SlewPermille / 1000);
        _offset -= Math.Clamp(error, -step, step);
    }

    private bool _steered;

    /// <summary>Queues a register write for tick <paramref name="tick"/>.</summary>
    public void Enqueue(OplWrite write)
    {
        long baseSample = _clock.SampleAt(write.Tick, SampleRate);
        long target = baseSample + _offset;
        long now = Rendered;
        long limit = now + 4L * LatencySamples + SampleRate / 10;
        // too far ahead: re-anchoring loses nothing when no earlier write waits beyond "now + latency" or the previous write
        // is a second or more back (nothing to squeeze); otherwise correct gradually below
        // (with Steer the offset follows the device each update: no forward correction here, a late write is re-anchored)
        bool ahead = !_steered && target > limit;
        bool aheadHard = ahead && (_lastTarget <= now + LatencySamples || baseSample - _lastBase >= SampleRate);
        if (!_anchored || target < now || aheadHard)
        {
            // first write, stall or a clean jump ahead: start over at "now + latency"
            _offset = now + LatencySamples - baseSample;
            _anchored = true;
            Anchorings++;
            target = baseSample + _offset;
        }
        else if (ahead)
        {
            // the device plays slower than the host clock: pull the offset back in small steps (a quarter of the tick
            // distance to the previous write at most), so writes keep their distinct sample positions and their order
            // instead of piling up on the last target while the render position catches up
            long step = Math.Max(0, baseSample - _lastBase) / 4;
            _offset = Math.Max(now + LatencySamples - baseSample, _offset - step);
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
