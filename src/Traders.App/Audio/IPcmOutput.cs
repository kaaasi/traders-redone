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

    /// <summary>
    /// Puts other samples in the place of all that are queued, with the device taking none in between (bug report, #486):
    /// <paramref name="replacement"/> gets the number of samples queued. A device that cannot take them back plays them out (default).
    /// </summary>
    void Replace(Func<int, short[]> replacement)
    {
    }
}
