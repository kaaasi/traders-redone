using Traders.App.Audio;
using Traders.App.Timing;

namespace Traders.Tests.Audio;

/// <summary>
/// Model of an audio thread of its own (#475, probe of spur umbau/audiothread part 1) on the wall clock of a
/// <see cref="SimulatedSdlDevice"/>, without threads and without synthesis: the thread wakes on its own, tops the device's queue up
/// and runs the sound's timer ticks itself at an even distance in the stream. The game's thread only hands over instructions with
/// the tick they follow (<see cref="Send"/>); one that arrives after its tick was rendered runs before the next tick rendered.
/// </summary>
/// <remarks>
/// Tick → heard is constant by construction: <see cref="Lead"/> after the playing sample = <see cref="Fill"/> (wake-ups and
/// device) + the device's burst + <paramref name="allowance"/> (how late the game may hand an instruction over).
/// </remarks>
/// <param name="longestWait">Longest time between two wake-ups the queue is filled for, in s.</param>
/// <param name="allowance">Time an instruction may arrive after its tick without being late, in s.</param>
/// <param name="burst">Samples the device takes ahead of the clock (at least a chunk; <see cref="HostAudio.Burst"/>).</param>
/// <param name="keepDistance">Instructions behind a late one keep their distance to it (else each runs as soon as it can).</param>
/// <param name="run">Runs one tick of the sound: own tick number, stream position.</param>
internal sealed class AudioThreadModel(SimulatedSdlDevice device, double longestWait, double allowance, int burst,
    Action<long, long> run, bool keepDistance = true)
{
    /// <summary>Stream samples between two ticks.</summary>
    private readonly double _tickSamples = device.SampleRate / HostClock.TimerHz;

    // a list, not a queue: instructions of one update may arrive together
    private readonly List<(long After, double Arrival, Action Command)> _sent = [];
    private readonly short[] _silence = new short[1 << 16];
    private readonly Queue<(double At, double Offset)> _positions = new();
    private double _nextPosition = double.NaN, _behind;
    private long _rendered, _shift, _last;

    /// <summary>Samples the queue holds after a wake-up: the periods taken during the longest wait and one spare.</summary>
    public int Fill { get; } = ((int)(longestWait * device.SampleRate + burst - device.Chunk) / device.Chunk + 2) * device.Chunk;

    /// <summary>Distance of a tick from the device's even course at its own time.</summary>
    public double Lead => Fill + burst + allowance * device.SampleRate;

    /// <summary>Next tick of the sound to render (1 = the first).</summary>
    public long NextTick { get; private set; } = 1;

    /// <summary>Instructions that came after their tick was rendered, and the most ticks one was late.</summary>
    public int Late { get; private set; }

    public long MostLate { get; private set; }

    public int Sent { get; private set; }

    /// <summary>An instruction the game gave after tick <paramref name="after"/>, handed over at wall time <paramref name="arrival"/>.</summary>
    public void Send(long after, double arrival, Action command)
    {
        _sent.Add((after, arrival, command));
        Sent++;
    }

    /// <summary>The thread wakes at wall time <paramref name="now"/> (the device has run up to it) and tops the queue up.</summary>
    public void Wake(double now)
    {
        // the device takes whole chunks (in bursts): its even course is where it lags most behind the clock within a second
        _positions.Enqueue((now, _rendered - device.QueuedSamples - now * device.SampleRate));
        while (_positions.Peek().At < now - 1) _positions.Dequeue();
        _behind = _positions.Min(p => p.Offset);
        int need = Fill - device.QueuedSamples;
        if (need <= 0) return;
        long end = _rendered + need;
        double wanted = _behind + Lead + NextTick * _tickSamples;
        if (double.IsNaN(_nextPosition)) _nextPosition = Math.Max(wanted, _rendered);
        // after a gap (or with a device clock of its own) the ticks come back to their place 1 % faster or slower
        double error = _nextPosition - wanted, band = device.Chunk;
        double step = _tickSamples * (error > band ? 0.99 : error < -band ? 1.01 : 1);
        while (_nextPosition < end)
        {
            int n = 0;
            for (; n < _sent.Count && _sent[n].Arrival <= now; n++)
            {
                var (after, _, command) = _sent[n];
                // instructions behind a late one keep their distance to it and make up a quarter of it at most
                long shift = keepDistance ? Math.Max(0, _shift - (after - _last + 3) / 4) : 0;
                if (after + shift >= NextTick) break;
                long late = NextTick - 1 - after;
                _shift = Math.Max(shift, late);
                _last = after;
                if (late > 0)
                {
                    Late++;
                    MostLate = Math.Max(MostLate, late);
                }
                command();
            }
            _sent.RemoveRange(0, n);
            run(NextTick++, (long)_nextPosition);
            _nextPosition += step;
        }
        device.Submit(_silence.AsSpan(0, need));
        _rendered = end;
    }
}
