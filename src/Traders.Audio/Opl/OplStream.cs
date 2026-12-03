namespace Traders.Audio.Opl;

/// <summary>
/// An <see cref="Opl2"/> resampled from its native rate (3 579 545 / 72 Hz) to an output rate such as 44 100 or 48 000 Hz.
/// Linear interpolation with an exact integer step (no drift, deterministic). Register writes take effect from the next
/// native sample on, <b>one write per native sample</b>: writes given back to back (all writes of one timer tick) reach the
/// chip one after the other with a chip sample between them, as on the real card, where the CPU waits 84 master clocks
/// (23 µs, YM3812 application manual) after each data write – longer than a sample of 72 clocks. Without that a key off and
/// on in the same sample is no edge for the chip and the note is not struck again (#285–#287);
/// <see cref="SamplesRendered"/> is the position in output samples.
/// </summary>
// [APPROX] One write per chip sample (20.1 µs) instead of the original's real write timing (the driver's status-port waits,
// in the RefEmu about 35 µs per write): the writes of a tick keep their order and are spread over a few chip samples.
public sealed class OplStream
{
    private readonly long _step;    // native clocks per output sample, in units of 1/(72·rate) native samples
    private readonly long _period;  // one native sample in the same units
    private long _acc;
    private int _prev, _next;
    private bool _primed;
    private readonly Queue<(byte Register, byte Value)> _writes = new();

    public OplStream(int sampleRate, Opl2? chip = null)
    {
        if (sampleRate is < 8_000 or > 192_000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        SampleRate = sampleRate;
        Chip = chip ?? new Opl2();
        _step = Opl2.ClockHz;
        _period = (long)Opl2.ClocksPerSample * sampleRate;
    }

    public Opl2 Chip { get; }

    /// <summary>Output sample rate in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Output samples rendered so far.</summary>
    public long SamplesRendered { get; private set; }

    /// <summary>Writes waiting for their chip sample.</summary>
    public int PendingWrites => _writes.Count;

    /// <summary>Queues a register write; it reaches the chip before the next native sample that no earlier write took.</summary>
    public void Write(byte register, byte value) => _writes.Enqueue((register, value));

    /// <summary>The chip's next native sample, after the next waiting write.</summary>
    private int NextNative()
    {
        if (_writes.TryDequeue(out var w)) Chip.WriteRegister(w.Register, w.Value);
        return Chip.GenerateSample();
    }

    /// <summary>Renders the next <paramref name="output"/>.Length output samples.</summary>
    public void Render(Span<short> output)
    {
        if (!_primed)
        {
            _prev = NextNative();
            _next = NextNative();
            _primed = true;
        }
        for (int i = 0; i < output.Length; i++)
        {
            output[i] = (short)((_prev * (_period - _acc) + _next * _acc) / _period);
            _acc += _step;
            while (_acc >= _period)
            {
                _acc -= _period;
                _prev = _next;
                _next = NextNative();
            }
        }
        SamplesRendered += output.Length;
    }

    /// <summary>Renders <paramref name="count"/> samples into a new array.</summary>
    public short[] Render(int count)
    {
        var a = new short[count];
        Render(a);
        return a;
    }
}
