using Traders.App.Audio;
using Traders.App.Timing;
using Traders.Audio.Opl;

namespace Traders.Tests.Audio;

/// <summary>
/// The audio thread of the probe (<see cref="AudioThreadModel"/>, #475) without original files: a "music" with a note every 8 ticks
/// from the thread's own ticks and an "effect" of three notes (0, 3 and 6 ticks after its start) every 40 ticks on instruction of a
/// window whose updates work long now and then. Devices: even and in WASAPI bursts; the thread waits 5 ms and wakes up to 15 ms
/// late (assumption for Windows, docs/analyse/AUDIOTHREAD.md).
/// </summary>
public class AudioThreadModelTests
{
    private const int EffectEvery = 40;

    /// <summary>Upper end of the DOSBox chain, event to sound (docs/analyse/TON.md §8), in ms.</summary>
    private const double DosboxChain = 84;

    private sealed record Run(SimulatedSdlDevice Device, AudioThreadModel Thread, List<(long Tick, long Sample)> Music,
        List<(long Instruction, long Tick, long Sample)> Effects, double End);

    private static Run Play(bool bursts, int hz, double work, int cluster, int seed = 0, double seconds = 40)
    {
        var device = AudioThreadProbe.Device(bursts, 465 + seed);
        var music = new List<(long, long)>();
        var effects = new List<(long, long, long)>();
        var playing = new List<(long Instruction, long Start)>();
        var started = new List<long>();
        var thread = new AudioThreadModel(device, 0.020, 0.020, bursts ? AudioThreadProbe.WasapiPeriod + AudioThreadProbe.Chunk
            : AudioThreadProbe.Chunk, (tick, sample) =>
        {
            foreach (long i in started) playing.Add((i, tick));
            started.Clear();
            if (tick % 8 == 0) music.Add((tick, sample));
            foreach (var (i, start) in playing)
                if (tick - start is 0 or 3 or 6) effects.Add((i, tick, sample));
        });
        var random = new Random(seed);
        double wake = 0, end = 0;
        long given = 0;
        foreach (var (start, w) in AudioThreadProbe.Updates(hz, work, cluster, 5, seconds, seed))
        {
            end = start + w;
            for (; wake <= end; wake += 0.005 + 0.015 * random.NextDouble())
            {
                device.Advance(wake);
                thread.Wake(wake);
            }
            for (; given < (long)(start * HostClock.TimerHz); given++)
                if (given % EffectEvery == 0)
                {
                    long i = given;
                    thread.Send(i, end, () => started.Add(i));
                }
        }
        return new(device, thread, music, effects, end);
    }

    public static TheoryData<bool, int, int, int> Work()
    {
        var data = new TheoryData<bool, int, int, int>();
        foreach (bool bursts in new[] { false, true })
            foreach (int hz in new[] { 60, 120 })
                foreach (int ms in new[] { 20, 30, 36, 45, 66, 100 })
                    foreach (int cluster in new[] { 1, 5 }) data.Add(bursts, hz, ms, cluster);
        return data;
    }

    /// <summary>
    /// Updates that work 20–100 ms, one or five in a row every 5 s: the device never runs dry, the music's notes keep their distance
    /// to a millisecond, and so do the notes within an effect, however late its instruction came.
    /// </summary>
    [Theory]
    [MemberData(nameof(Work))]
    public void Work_in_the_update_leaves_no_gap_and_moves_no_note(bool bursts, int hz, int ms, int cluster)
    {
        for (int seed = 0; seed < 3; seed++)
        {
            var r = Play(bursts, hz, ms / 1000.0, cluster, seed);
            Assert.Equal(0, r.Device.Underruns);
            double tick = AudioThreadProbe.Rate / HostClock.TimerHz;
            // the lead settles within the first second (AudioThreadModel: 1 % faster or slower)
            foreach (var (a, b) in r.Music.Zip(r.Music.Skip(1)).Where(m => m.First.Tick > 73))
                Assert.InRange((b.Sample - a.Sample) / tick - 8, -0.081, 0.081);
            foreach (var e in r.Effects.Where(e => e.Instruction > 73).GroupBy(e => e.Instruction).Where(g => g.Count() == 3))
                Assert.Equal([0, 3, 6], e.Select(n => n.Tick - e.First().Tick));
        }
    }

    /// <summary>
    /// Usual updates: every instruction is in time (its effect starts in the first tick after it, as in the game's thread) and is
    /// heard a constant time after its tick, no later than the DOSBox chain.
    /// </summary>
    [Theory]
    [InlineData(false, 60)]
    [InlineData(false, 120)]
    [InlineData(true, 60)]
    [InlineData(true, 120)]
    public void Usual_updates_hand_over_in_time(bool bursts, int hz)
    {
        var r = Play(bursts, hz, 0, 0);
        Assert.Equal(0, r.Thread.Late);
        r.Device.Advance(r.End + 0.2);
        var starts = r.Effects.GroupBy(e => e.Instruction).Select(g => g.First()).Where(e => e.Instruction > 73).ToList();
        Assert.True(starts.Count > 50);
        Assert.All(starts, e => Assert.Equal(e.Instruction + 1, e.Tick));
        var delays = starts.Select(e => (r.Device.HeardAt(e.Sample) - e.Tick / HostClock.TimerHz) * 1000).Where(d => !double.IsNaN(d)).ToList();
        Assert.InRange(delays.Max(), 0, DosboxChain);
        Assert.InRange(delays.Max() - delays.Min(), 0, 7); // one chunk
    }

    /// <summary>
    /// The game's first 50 s (intro, menu with its music, start of a game): driver and effect machine of the audio thread, fed only with
    /// the instructions, make the same OPL writes in the same ticks as in the game's thread today, as long as none is late.
    /// Counter-check (local): an instruction sent with the tick before its own → red.
    /// </summary>
    [GameDataFact]
    public void Instructions_in_time_give_the_same_opl_writes()
    {
        var trace = AudioThreadProbe.Record(50);
        var writes = new List<OplWrite>();
        var r = AudioThreadProbe.Thread(trace, AudioThreadProbe.Device(true, 465), AudioThreadProbe.Updates(60, 0, 0, 5, 50, 0),
            0.005, 0.015, 0.020, 0, writes: writes);
        Assert.Equal(0, r.Late);
        long until = writes[^1].Tick - 1;
        Assert.True(until > 49 * HostClock.TimerHz);
        var game = trace.Writes.Select(w => w.Opl).Where(w => w.Tick <= until).ToList();
        Assert.True(game.Count > 5000, $"{game.Count} writes");
        Assert.Equal(game, writes.Where(w => w.Tick <= until));
    }

    /// <summary>
    /// A late instruction runs before the next tick rendered; the ones behind it keep their distance and make up a quarter of it at
    /// most, until they are in time again.
    /// </summary>
    [Fact]
    public void Instructions_behind_a_late_one_keep_their_distance()
    {
        var device = AudioThreadProbe.Device(false, 465);
        long now = 0;
        var ran = new List<(long After, long Before)>();
        var thread = new AudioThreadModel(device, 0.020, 0, AudioThreadProbe.Chunk, (tick, _) => now = tick);
        double wall = 0;
        void Until(double t)
        {
            for (; wall < t; wall += 0.005)
            {
                device.Advance(wall);
                thread.Wake(wall);
            }
        }
        Until(2);
        long next = thread.NextTick;
        // given after ticks 8, 5 and 1 before the next one and 7 and 23 ticks ahead, all handed over now
        foreach (long after in new[] { next - 9, next - 6, next - 2, next + 6, next + 22 })
            thread.Send(after, wall, () => ran.Add((after, now + 1)));
        Until(3);
        Assert.Equal([next - 9, next - 6, next - 2, next + 6, next + 22], ran.Select(r => r.After));
        // in time: before tick after + 1; shifts 8, 7, 6, 4, 0
        Assert.Equal([8, 7, 6, 4, 0], ran.Select(r => r.Before - r.After - 1));
    }

    /// <summary>
    /// The counter-check of the probe: the queue filled by the game's thread (<see cref="HostAudio"/>) runs dry in the same updates
    /// that work 100 ms now and then.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_queue_filled_by_the_games_thread_runs_dry(bool bursts)
    {
        var device = AudioThreadProbe.Device(bursts, 465);
        using var audio = new HostAudio(device);
        double previous = 0;
        foreach (var (start, work) in AudioThreadProbe.Updates(60, 0.100, 1, 5, 40, 0))
        {
            device.Advance(start + work);
            audio.Update(TimeSpan.FromSeconds(start + work - previous));
            previous = start + work;
        }
        Assert.True(device.Underruns > 0);
    }
}
