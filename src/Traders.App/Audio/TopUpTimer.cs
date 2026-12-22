namespace Traders.App.Audio;

/// <summary>
/// Real time from one top-up of the sound device to the next (fix ton-schub-stockung, #465): the length
/// <see cref="HostAudio.Update(TimeSpan)"/> is given. The window's update length runs from the start of the previous update to the
/// start of this one, but the queue is read after the update's work. When that work takes long (a new scene: 30 ms), the device
/// has played on meanwhile and the window's length does not contain it yet; it comes one update later. Measured against that
/// length the device seems to have taken 30 ms at once, a <see cref="HostAudio.Burst"/> that raises fill and lead for
/// <see cref="HostAudio.StallWindow"/> and <see cref="HostAudio.BurstHold"/>.
/// </summary>
public sealed class TopUpTimer(TimeProvider time)
{
    private long? _last;

    /// <summary>Time since the previous call; the first call has none and gives <paramref name="first"/>.</summary>
    public TimeSpan Next(TimeSpan first)
    {
        long now = time.GetTimestamp();
        var length = _last is { } last ? time.GetElapsedTime(last, now) : first;
        _last = now;
        return length;
    }
}
