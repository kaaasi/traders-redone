using Traders.App.Audio;
using Traders.App.Sound;
using Traders.Audio.Opl;

namespace Traders.Tests.App;

/// <summary>SDL2 audio is process-global: these tests open and close it, so they never run alongside other tests.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SdlAudioCollection
{
    public const string Name = "SDL2 audio";
}

/// <summary>
/// The host's sound device over SDL2 (fix ton-sdl2, #379): <see cref="SdlPcmOutput"/> queues 16-bit mono PCM at the given
/// rate into an SDL2 audio device. Without a sound card the tests use SDL2's "disk" driver, which plays in real time into
/// a file, so the samples that reach the device can be compared bit for bit with the samples submitted.
/// </summary>
[Collection(SdlAudioCollection.Name)]
public sealed class HostSoundSdlTests : IDisposable
{
    private const int Rate = HostAudio.DefaultSampleRate;
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"traders-sdl-{Guid.NewGuid():N}.raw");

    public void Dispose()
    {
        if (File.Exists(_file)) File.Delete(_file);
    }

    private short[] Played()
    {
        byte[] bytes = File.ReadAllBytes(_file);
        var samples = new short[bytes.Length / 2];
        for (int i = 0; i < samples.Length; i++) samples[i] = (short)(bytes[2 * i] | bytes[2 * i + 1] << 8); // S16 little-endian
        return samples;
    }

    private static void WaitUntil(Func<bool> done, int milliseconds = 5000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && sw.ElapsedMilliseconds < milliseconds) Thread.Sleep(5);
        Assert.True(done(), $"not done within {milliseconds} ms");
    }

    /// <summary>
    /// The device gets exactly the submitted samples in order (S16 little-endian, mono, 44.1 kHz, no conversion), drains its
    /// queue in real time and reports the samples still queued. Counter-check: a byte order, channel count or rate other than
    /// the device's, or a dropped or repeated buffer, breaks the comparison.
    /// </summary>
    [Fact]
    public void Sdl_output_plays_the_submitted_samples_bit_exact()
    {
        var sent = new List<short>();
        using (var output = new SdlPcmOutput(Rate, device: _file, driver: "disk"))
        {
            Assert.Equal(Rate, output.SampleRate);
            Assert.Equal(Rate, output.Frequency); // SDL_AudioSpec.freq as opened: a wrong rate would raise the pitch unnoticed
            Assert.Equal(1, output.Channels);
            Assert.Equal(0x8010, output.Format); // AUDIO_S16LSB
            Assert.Equal(0, output.QueuedSamples);
            Assert.InRange(output.DeviceSamples, 1, 8192); // SDL's obtained.samples
            var buffer = new short[Rate / 60];
            for (int b = 0; b < 12; b++)
            {
                for (int i = 0; i < buffer.Length; i++) buffer[i] = (short)((b * buffer.Length + i) * 37 % 60_000 - 30_000 | 1);
                output.Submit(buffer);
                sent.AddRange(buffer);
            }
            Assert.InRange(output.QueuedSamples, 1, 12 * buffer.Length);
            WaitUntil(() => output.QueuedSamples == 0);
            Thread.Sleep(100); // the device's own buffer
        }

        short[] played = Played();
        int start = Array.FindIndex(played, s => s != 0); // silence until the first buffer arrives
        Assert.True(start >= 0, "no sound reached the device");
        Assert.True(played.Length - start >= sent.Count, $"{played.Length - start} of {sent.Count} samples played");
        Assert.Equal(sent, played.Skip(start).Take(sent.Count));
    }

    /// <summary>
    /// <see cref="HostAudio.Create"/> opens its device over SDL2 (no OpenAL): OPL writes stamped with host ticks come out of
    /// the device as a tone, gap-free while the host tops the queue up once per update.
    /// Counter-check: the former MonoGame/OpenAL output finds no device here and runs silent.
    /// </summary>
    [Fact]
    public void Host_audio_plays_opl_writes_through_sdl()
    {
        using (var audio = HostAudio.Create(log: TextWriter.Null, driver: "disk", device: _file))
        {
            Assert.False(audio.IsSilent);
            (byte, byte)[] toneOn =
            [
                (0x20, 0x01), (0x40, 0x10), (0x60, 0xf0), (0x80, 0x77), (0x23, 0x01), (0x43, 0x00), (0x63, 0xf0), (0x83, 0x77),
                (0xc0, 0x01), (0xa0, 0x44), (0xb0, 0x32),
            ];
            foreach (var (reg, value) in toneOn) audio.Write(0, reg, value);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 600)
            {
                audio.Update();
                Thread.Sleep(8);
            }
            Assert.True(audio.Submitted >= 30, $"{audio.Submitted} buffers in 0.6 s");
        }

        short[] played = Played();
        int loud = played.Count(s => Math.Abs((int)s) > 1000);
        Assert.True(loud > Rate / 10, $"{loud} loud samples of {played.Length}");
    }

    private sealed class TonePlayer : ISoundPlayer
    {
        public event Action<OplWrite>? Written;

        public void Execute(SoundInstruction instruction)
        {
            foreach (var (register, value) in new (byte, byte)[]
                     {
                         (0x20, 0x01), (0x40, 0x10), (0x60, 0xf0), (0x80, 0x77), (0x23, 0x01), (0x43, 0x00), (0x63, 0xf0), (0x83, 0x77),
                         (0xc0, 0x01), (0xa0, 0x44), (0xb0, 0x32),
                     })
                Written?.Invoke(new OplWrite(instruction.Tick, register, value));
        }

        public void Tick(long tick, bool chained)
        {
        }
    }

    /// <summary>
    /// The audio thread (#475) plays through SDL: opened here, filled there, closed here. The tone of one instruction reaches the device.
    /// </summary>
    [Fact]
    public void The_audio_thread_plays_through_sdl()
    {
        var output = SdlPcmOutput.TryOpen(Rate, TextWriter.Null, driver: "disk", device: _file);
        Assert.NotNull(output);
        var queue = new System.Collections.Concurrent.ConcurrentQueue<SoundInstruction>();
        using (var thread = new AudioThread(new TonePlayer(), queue, output, TimeProvider.System))
        {
            thread.Start();
            queue.Enqueue(SoundInstruction.Mark(new(0, TimeProvider.System.GetTimestamp())));
            queue.Enqueue(new(0, default, null));
            WaitUntil(() => thread.State.Instructions == 1);
            Thread.Sleep(600);
            Assert.Null(thread.State.Error);
        }
        short[] played = Played();
        int loud = played.Count(s => Math.Abs((int)s) > 1000);
        Assert.True(loud > Rate / 10, $"{loud} loud samples of {played.Length}");
    }

    /// <summary>An unknown SDL2 audio driver is no sound device: the host runs on silently and says so.</summary>
    [Fact]
    public void Without_a_device_the_host_runs_silently()
    {
        var log = new StringWriter();
        using var audio = HostAudio.Create(log: log, driver: "no-such-driver");
        Assert.True(audio.IsSilent);
        audio.Write(0, 0xb0, 0x20);
        audio.Update();
        Assert.Contains("kein Tongerät", log.ToString());
    }
}
