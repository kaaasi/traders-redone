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
    private const int Rate = SdlPcmOutput.DefaultSampleRate;
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"traders-sdl-{Guid.NewGuid():N}.raw");

    public void Dispose()
    {
        if (File.Exists(_file)) File.Delete(_file);
    }

    /// <summary>The samples in the driver's file so far; SDL may still be writing it (empty while it does not exist yet).</summary>
    private short[] Played()
    {
        if (!File.Exists(_file)) return [];
        using var stream = new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var copy = new MemoryStream();
        stream.CopyTo(copy);
        byte[] bytes = copy.ToArray();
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

        // Every submitted sample is odd, so zeros are the device's silence: before the first buffer and, on a loaded computer,
        // wherever the device ran empty between two Submit calls (#411). The rest is exactly what was submitted.
        Assert.Equal(sent, Played().Where(s => s != 0));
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

    private static int Loud(short[] samples) => samples.Count(s => Math.Abs((int)s) > 1000);

    /// <summary>
    /// The audio thread (#475) plays through SDL: opened here, filled there, closed here. The tone of one instruction reaches the device.
    /// The test waits for the tone itself instead of a fixed time (#411): under load the thread and the device start late.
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
            WaitUntil(() => thread.State.Instructions == 1, 30_000);
            WaitUntil(() => Loud(Played()) > Rate / 10, 30_000);
            Assert.Null(thread.State.Error);
        }
        short[] played = Played();
        int loud = Loud(played);
        Assert.True(loud > Rate / 10, $"{loud} loud samples of {played.Length}");
    }

    /// <summary>
    /// An unknown SDL2 audio driver is no sound device: none is opened and the log says so (without one the program runs on silently,
    /// <see cref="HostLoopTests"/>). SDL's own choice, whatever this computer has, does not throw either.
    /// </summary>
    [Fact]
    public void Without_a_device_none_is_opened_and_the_log_says_so()
    {
        var log = new StringWriter();
        Assert.Null(SdlPcmOutput.TryOpen(Rate, log, driver: "no-such-driver"));
        Assert.Contains("kein Tongerät", log.ToString());
        log.GetStringBuilder().Clear();
        using var usual = SdlPcmOutput.TryOpen(Rate, log);
        Assert.StartsWith(usual is null ? "Ton: kein Tongerät (" : "Ton: SDL2 (", log.ToString());
    }
}
