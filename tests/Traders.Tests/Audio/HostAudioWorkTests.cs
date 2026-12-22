using Traders.App.Audio;

namespace Traders.Tests.Audio;

/// <summary>
/// The host's work inside an update (fix ton-schub-stockung, #465; Windows measurement of 21.12.2026 on <c>cb67486</c>): the
/// window measures an update from start to start, the queue is topped up after the update's work. A scene change that works for
/// 30 ms once must not count as a burst of the device: measured, the fill stayed at 3072 instead of 1792 samples up to 40 s after
/// such updates and the effect of the robot shop came up to 36 ms later than in DOSBox.
/// </summary>
public class HostAudioWorkTests
{
    private const int Rate = 44_100, Chunk = 256, Period = 441;

    private sealed class ManualTime : TimeProvider
    {
        public double Seconds;
        public override long TimestampFrequency => 10_000_000;
        public override long GetTimestamp() => (long)Math.Round(Seconds * TimestampFrequency);
    }

    private sealed record Result(HostAudio Audio, SimulatedSdlDevice Device, int LeadBefore, List<int> Leads, int MaxBurst);

    /// <summary>
    /// Updates at the display's rate as <see cref="Traders.App.HostGame"/> runs them: update n starts at a frame of the display,
    /// works for <paramref name="work"/>(n) seconds, then tops the queue up; the next one starts at the first frame after that.
    /// </summary>
    private static Result Run(Func<int, double> work, int changeAt, double seconds, bool timer, double frame = 1.0 / 120)
    {
        var device = new SimulatedSdlDevice(Rate, Chunk, Period, 0.001);
        var audio = new HostAudio(device);
        var time = new ManualTime();
        var topUp = new TopUpTimer(time);
        double start = 0, previous = 0;
        int maxBurst = 0, leadBefore = 0;
        var leads = new List<int>();
        for (int n = 0; start < seconds; n++)
        {
            double w = work(n), elapsed = start - previous;
            time.Seconds = start + w;
            device.Advance(time.Seconds);
            var window = TimeSpan.FromSeconds(elapsed);
            var length = topUp.Next(window);
            audio.Update(timer ? length : window);
            if (n == changeAt - 1) leadBefore = audio.Fill + audio.Burst;
            if (n >= changeAt)
            {
                maxBurst = Math.Max(maxBurst, audio.Burst);
                leads.Add(audio.Fill + audio.Burst);
            }
            previous = start;
            start += frame * Math.Max(1, Math.Ceiling(w / frame - 1e-9));
        }
        return new Result(audio, device, leadBefore, leads, maxBurst);
    }

    private static double SceneChange(int n) => n == 6000 ? 0.030 : 0.001;

    /// <summary>
    /// 50 s at 120 Hz, one update that works for 30 ms, 45 s more: with the time between the top-ups the burst stays that of the
    /// device (at most two chunks and a WASAPI period), and once the long update has left the <see cref="HostAudio.Window"/> of 4 s
    /// the lead (fill and burst) is at most the one device buffer of <see cref="HostAudio.Extra"/> above the one before (the queue
    /// ran empty once), after <see cref="HostAudio.ExtraHold"/> the same. Counter-check with the window's length as before the fix:
    /// the work counts as a burst of about 28 ms and holds the lead more than 25 ms above for the 40 s measured.
    /// </summary>
    [Fact]
    public void Work_of_a_scene_change_is_no_burst_of_the_device()
    {
        var now = Run(SceneChange, 6000, 95, timer: true);
        Assert.InRange(now.MaxBurst, Chunk, 2 * Chunk + Period);
        Assert.All(now.Leads.Skip(5 * 120), l => Assert.InRange(l, 0, now.LeadBefore + Chunk));
        Assert.All(now.Leads.Skip(35 * 120), l => Assert.Equal(now.LeadBefore, l));
        Assert.Equal(0, now.Device.Underruns);

        var before = Run(SceneChange, 6000, 95, timer: false);
        Assert.True(before.MaxBurst >= 0.027 * Rate, $"burst {before.MaxBurst}");
        Assert.All(before.Leads.Take(35 * 120), l => Assert.True(l > before.LeadBefore + 0.025 * Rate, $"lead {before.LeadBefore} → {l}"));
    }

    /// <summary>
    /// Constant work changes nothing: the time between top-ups is the window's update length, so burst and fill are the same.
    /// </summary>
    [Fact]
    public void Constant_work_gives_the_same_output()
    {
        var a = Run(_ => 0.002, 1, 30, timer: true, frame: 1.0 / 60);
        var b = Run(_ => 0.002, 1, 30, timer: false, frame: 1.0 / 60);
        Assert.Equal(b.Audio.Fill, a.Audio.Fill);
        Assert.Equal(b.Audio.Starved, a.Audio.Starved);
        Assert.InRange(a.Audio.Burst - b.Audio.Burst, -1, 1);
    }

    [Fact]
    public void Timer_gives_the_time_between_its_calls()
    {
        var time = new ManualTime { Seconds = 5 };
        var timer = new TopUpTimer(time);
        Assert.Equal(TimeSpan.FromMilliseconds(16), timer.Next(TimeSpan.FromMilliseconds(16)));
        time.Seconds = 5.038;
        Assert.Equal(TimeSpan.FromMilliseconds(38), timer.Next(TimeSpan.FromMilliseconds(8)));
        time.Seconds = 5.046;
        Assert.Equal(TimeSpan.FromMilliseconds(8), timer.Next(TimeSpan.FromMilliseconds(38)));
    }
}
