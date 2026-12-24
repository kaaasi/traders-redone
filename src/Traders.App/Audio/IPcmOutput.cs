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
