using System.Collections.Concurrent;
using Traders.App.Audio;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Opl;
using Traders.Core.Sound;

namespace Traders.Tests.Audio;

/// <summary>
/// The samples the audio thread gives to the device (<see cref="AudioThread"/>, #475): a note sounds at the place of its tick, writes
/// keep their order and reach the chip one after the other. Without original files, on a simulated clock and device.
/// </summary>
public class AudioThreadSoundTests
{
    private const int Rate = SdlPcmOutput.DefaultSampleRate;

    private static readonly (byte Register, byte Value)[] ToneOn =
    [
        (0x20, 0x01), (0x40, 0x3f), (0x60, 0x00), (0x23, 0x21), (0x43, 0x00), (0x63, 0xf0), (0x83, 0x08),
        (0xc0, 0x01), (0xa0, 0x44), (0xb0, 0x32),
    ];

    /// <summary>A note that dies away while the key is still on: only a new key-on edge makes it sound again.</summary>
    private static readonly (byte Register, byte Value)[] DyingNote =
    [
        (0x20, 0x01), (0x40, 0x3f), (0x60, 0xfa), (0x80, 0xf5), (0x23, 0x01), (0x43, 0x00), (0x63, 0xfa),
        (0x83, 0xf5), (0xc0, 0x00), (0xa0, 0x44), (0xb0, 0x32),
    ];

    private static readonly (byte Register, byte Value)[] KeyOff = [(0xb0, 0x12)], KeyOn = [(0xb0, 0x32)], Mute = [(0x43, 0x3f)];

    /// <summary>Keeps the samples the queue is given.</summary>
    private sealed class RecordingDevice : IPcmOutput
    {
        private readonly SimulatedSdlDevice _device = AudioThreadProbe.Device(true, 465);
        public List<short> Samples { get; } = [];
        public int SampleRate => _device.SampleRate;
        public int DeviceSamples => _device.DeviceSamples;
        public int QueuedSamples => _device.QueuedSamples;
        public int Underruns => _device.Underruns;
        public void Advance(double seconds) => _device.Advance(seconds);

        public void Submit(ReadOnlySpan<short> samples)
        {
            Samples.AddRange(samples);
            _device.Submit(samples);
        }

        public void Dispose() { }
    }

    /// <summary>Makes given writes in given ticks (as music does) and the ones an instruction names in BX (as an effect does).</summary>
    private sealed class ScriptPlayer(Dictionary<long, (byte, byte)[]> music, (byte, byte)[][] effects) : ISoundPlayer
    {
        public AudioThread? Thread { get; set; }

        /// <summary>Place of each tick and of each instruction in the stream.</summary>
        public Dictionary<long, long> Ticks { get; } = [];
        public List<long> Instructions { get; } = [];

        public event Action<OplWrite>? Written;

        public void Execute(SoundInstruction instruction)
        {
            Instructions.Add(Thread!.Rendered);
            Write(instruction.Tick, effects[instruction.Command.Bx]);
        }

        public void Tick(long tick, bool chained)
        {
            Ticks.Add(tick, Thread!.Rendered);
            if (music.TryGetValue(tick, out var writes)) Write(tick, writes);
        }

        private void Write(long tick, (byte Register, byte Value)[] writes)
        {
            foreach (var (register, value) in writes) Written?.Invoke(new OplWrite(tick, register, value));
        }
    }

    /// <summary>Five seconds of a window at 60 Hz; <paramref name="give"/> hands instructions over in the update that reaches their tick.</summary>
    private static (short[] Samples, ScriptPlayer Player, AudioThreadState State) Play(Dictionary<long, (byte, byte)[]> music,
        (byte, byte)[][]? effects = null, params (long Given, long Tick, int Number)[] give)
    {
        var device = new RecordingDevice();
        var time = new AudioThreadProbe.ManualTime();
        var queue = new ConcurrentQueue<SoundInstruction>();
        var player = new ScriptPlayer(music, effects ?? []);
        var thread = new AudioThread(player, queue, device, time);
        player.Thread = thread;
        var simulation = new AudioThreadProbe.Simulation(thread, device.Advance, time, 0.005, 0.015, 1);
        var clock = new HostClock();
        int given = 0;
        for (int n = 0; n < 300; n++)
        {
            simulation.Until(n / 60.0);
            clock.Advance(TimeSpan.FromSeconds(n == 0 ? 0 : 1 / 60.0));
            queue.Enqueue(SoundInstruction.Mark(new(clock.Clocks, time.GetTimestamp())));
            for (; given < give.Length && give[given].Given <= clock.Ticks; given++)
                queue.Enqueue(new(give[given].Tick, new SoundCommand(SoundCommandKind.Effect, Bx: (ushort)give[given].Number), null));
        }
        Assert.Equal((null, 0, 0), (thread.State.Error, thread.State.Shift, device.Underruns));
        // what the thread has made is what the device was given, without a gap or a repetition
        Assert.Equal(thread.Rendered, device.Samples.Count);
        return ([.. device.Samples], player, thread.State);
    }

    private static int FirstLoud(short[] s, long from)
    {
        for (long i = from; i < s.Length; i++)
            if (Math.Abs((int)s[i]) > 1000) return (int)i;
        return -1;
    }

    private static int Peak(short[] s, long from, int count) => s.AsSpan((int)from, count).ToArray().Max(v => Math.Abs((int)v));

    /// <summary>
    /// The tone of tick 100 begins at the place of that tick in the samples, and the one of tick 246 after the length of 146
    /// ticks (605.6 samples each, up to <see cref="ToneClock.Pull"/> nearer or farther). Counter-check (local): the ticks of a wake-up
    /// all at its first sample → red.
    /// </summary>
    [Fact]
    public void A_note_sounds_at_the_place_of_its_tick()
    {
        var (samples, player, _) = Play(new() { [100] = ToneOn, [173] = KeyOff, [246] = KeyOn });
        long first = player.Ticks[100], second = player.Ticks[246];
        Assert.InRange((second - first) / (146.0 * 0x4000 / HostClock.PitHz * Rate), 1 - ToneClock.Pull, 1 + ToneClock.Pull);
        Assert.Equal(0, Peak(samples, 0, (int)first));
        // the resampler's delay, the rise of the sine and one chip sample for each write before the key on (OplStream)
        Assert.InRange(FirstLoud(samples, first) - first, 0, 20);
        Assert.True(Peak(samples, second - 4410, 4410) < 1000, "the first note has ended");
        Assert.InRange(FirstLoud(samples, second) - second, 0, 20);
    }

    /// <summary>
    /// Key on, then mute: the order decides between tone and silence. In one tick; and across two instructions of which the later one names
    /// an earlier tick and comes late (#256: effects and music share one chip, their writes of neighbouring ticks interleave).
    /// Counter-check (local): the writes of an instruction in reverse → red.
    /// </summary>
    [Fact]
    public void Writes_keep_their_order()
    {
        var (samples, player, _) = Play(new() { [100] = [.. ToneOn, .. Mute] });
        // the key on sounds for the one chip sample before the mute
        Assert.True(Peak(samples, player.Ticks[100] + 50, 20_000) < 100, "the mute was applied before the key on");

        (samples, player, var state) = Play([], [ToneOn, Mute], (100, 100, 0), (110, 99, 1));
        Assert.Equal((2, 1), (player.Instructions.Count, (int)state.Late));
        Assert.True(player.Instructions[0] < player.Instructions[1]);
        Assert.True(Peak(samples, player.Instructions[0] + 50, 2000) > 1000, "the tone sounds until the mute");
        Assert.True(Peak(samples, player.Instructions[1] + 50, 20_000) < 100, "the mute was applied before the key on");
    }

    /// <summary>
    /// Key off and on in one tick strike the note again: the writes reach the chip one after the other, as from the original's driver
    /// (#285–#287).
    /// </summary>
    [Fact]
    public void Key_off_and_on_in_one_tick_retrigger_the_note()
    {
        var (samples, player, _) = Play(new() { [20] = DyingNote, [100] = [.. KeyOff, .. KeyOn] });
        long again = player.Ticks[100];
        Assert.True(Peak(samples, player.Ticks[20], 4410) > 1000, "the note sounds");
        Assert.True(Peak(samples, again - 4410, 4410) < 50, "the note has died away");
        Assert.True(Peak(samples, again, 4410) > 1000, "the key-on edge was lost");
    }
}
