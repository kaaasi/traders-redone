using Traders.App.Audio;

namespace Traders.Tests.Audio;

/// <summary>
/// An SDL2 audio device driven by <c>SDL_QueueAudio</c> as the host uses it (<see cref="SdlPcmOutput"/>), simulated on a wall
/// clock given by the caller (fix ton-latenz, #447): SDL's audio thread pulls <see cref="Chunk"/> samples from the queue every
/// <see cref="Chunk"/>/rate seconds into the device buffer; when fewer are queued it takes what is there and pads the rest with
/// silence (a gap: <see cref="Underruns"/>). A pulled chunk is heard one device period after its pull (the device plays the chunk
/// before it first). <see cref="HeardAt"/> gives the wall time at which a sample of the submitted stream is heard.
/// <para>
/// With <paramref name="burst"/> &gt; 0 the device pulls in bursts as SDL2 over WASAPI does (fix ton-wasapi, #465): WASAPI wakes
/// SDL's audio thread once per WASAPI period of <paramref name="burst"/> samples (10 ms = 441 samples at 44.1 kHz); the thread
/// then takes whole <see cref="Chunk"/>s from the queue until the stream converted for the device holds the period (441 rounded up
/// to chunks, the rest carried to the next period): mostly two chunks of 256 at once, now and then one, nothing in between. A
/// sample taken in period k is heard <paramref name="burst"/> samples after the period's start (the device's own buffer).
/// <paramref name="jitter"/> moves each wake-up late by up to that many seconds (seeded, uniform), as the audio thread is
/// scheduled by the system.
/// </para>
/// </summary>
public sealed class SimulatedSdlDevice(int sampleRate, int chunk = SdlPcmOutput.RequestedDeviceSamples, int burst = 0,
    double jitter = 0, int seed = 465) : IPcmOutput
{
    private readonly List<(long StreamStart, int Count, double Time)> _pulls = [];
    private readonly Random _random = new(seed);
    private long _submitted, _pulled;
    private long _callbacks;
    private long _deviceTaken;
    private double _nextWake = double.NaN;

    public int SampleRate => sampleRate;

    /// <summary>Samples SDL takes from the queue per callback (the device buffer).</summary>
    public int Chunk => chunk;

    /// <summary>Wall time of the device in seconds (advanced by <see cref="Advance"/>).</summary>
    public double Now { get; private set; }

    /// <summary>Callbacks that found fewer than <see cref="Chunk"/> samples queued (silence padded: a gap in the sound).</summary>
    public int Underruns { get; private set; }

    /// <summary>Wall times of the <see cref="Underruns"/>.</summary>
    public List<double> UnderrunTimes { get; } = [];

    /// <summary>Silence padded in the <see cref="Underruns"/>, in samples (the length of the gaps).</summary>
    public long GapSamples { get; private set; }

    /// <summary>Length of the gaps in seconds.</summary>
    public double GapSeconds => (double)GapSamples / sampleRate;

    /// <summary>Samples still in SDL's queue.</summary>
    public int QueuedSamples => (int)(_submitted - _pulled);

    public int DeviceSamples => chunk;

    /// <summary>Samples submitted so far (the stream position of the next submission).</summary>
    public long Submitted => _submitted;

    public void Submit(ReadOnlySpan<short> samples)
    {
        _submitted += samples.Length;
    }

    /// <summary>Samples per WASAPI period when the device pulls in bursts, else 0.</summary>
    public int Burst => burst;

    /// <summary>Runs SDL's audio thread up to wall time <paramref name="seconds"/>.</summary>
    public void Advance(double seconds)
    {
        if (burst > 0)
        {
            AdvanceBursts(seconds);
            return;
        }
        while ((_callbacks + 1) * (double)chunk / sampleRate <= seconds)
        {
            _callbacks++;
            double t = _callbacks * (double)chunk / sampleRate;
            int take = (int)Math.Min(chunk, _submitted - _pulled);
            // a callback before the first submission is the device starting up, not a gap
            if (take < chunk && _submitted > 0)
            {
                Underruns++;
                UnderrunTimes.Add(t);
                GapSamples += chunk - take;
            }
            if (take > 0) _pulls.Add((_pulled, take, t));
            _pulled += take;
        }
        Now = seconds;
    }

    private void AdvanceBursts(double seconds)
    {
        while (true)
        {
            // wake-up of period k: nominally k periods after the start, late by the jitter
            if (double.IsNaN(_nextWake)) _nextWake = Wake(_callbacks + 1);
            if (_nextWake > seconds) break;
            _callbacks++;
            double t = _nextWake;
            _nextWake = double.NaN;
            // the device's stream must hold the samples up to the end of this period: whole chunks from the queue
            long need = _callbacks * burst;
            while (_deviceTaken < need)
            {
                int take = (int)Math.Min(chunk, _submitted - _pulled);
                if (take < chunk && _submitted > 0)
                {
                    Underruns++;
                    UnderrunTimes.Add(t);
                    GapSamples += chunk - take;
                }
                // heard when the device plays it: one period after the period's nominal start, at its place in the device stream
                if (take > 0) _pulls.Add((_pulled, take, (double)(_deviceTaken + burst) / sampleRate - (double)chunk / sampleRate));
                _pulled += take;
                _deviceTaken += chunk;
            }
        }
        Now = seconds;
    }

    private double Wake(long period) => (double)period * burst / sampleRate + jitter * _random.NextDouble();

    /// <summary>Wall time at which stream sample <paramref name="sample"/> is heard, or NaN while it has not been pulled.</summary>
    public double HeardAt(long sample)
    {
        int lo = 0, hi = _pulls.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var p = _pulls[mid];
            if (sample < p.StreamStart) hi = mid - 1;
            else if (sample >= p.StreamStart + p.Count) lo = mid + 1;
            else return p.Time + (double)chunk / sampleRate + (double)(sample - p.StreamStart) / sampleRate;
        }
        return double.NaN;
    }

    public void Dispose() { }
}
