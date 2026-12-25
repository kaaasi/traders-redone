using Traders.App;
using Traders.App.Audio;
using Traders.App.Deviations;
using Traders.App.Sound;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.Tests.Audio;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// The music goes on under the clicks of the menus until a game starts (<see cref="MenuMusic"/>, #502). What the original does:
/// <see cref="OriginalMenuMusicTests"/>. The measure is the program with <c>--original-musik</c>: data segment, frames and every OPL write of the original's music
/// driver and effect machine are the same in both, and what is heard on top is, sample for sample, the music as it sounds when nobody touches the menu.
/// </summary>
public class MenuMusicTests(ITestOutputHelper output)
{
    private const double UpdateHz = 64;
    private const int Rate = SdlPcmOutput.DefaultSampleRate;
    private const byte F1 = 0x3B, F2 = 0x3C, F6 = 0x40, F7 = 0x41, F8 = 0x42, F9 = 0x43, Enter = 0x1C, S = 0x1F, L = 0x26, Backspace = 0x0E, Right = 0x4D,
        Space = 0x39, Insert = 0x52;

    private sealed class Device : IPcmOutput
    {
        private int _queued;
        private long _periods;
        public List<short> Samples { get; } = [];
        public int SampleRate => Rate;
        public int DeviceSamples => 256;
        public int QueuedSamples => _queued;

        public void Submit(ReadOnlySpan<short> samples)
        {
            Samples.AddRange(samples);
            _queued += samples.Length;
        }

        public void Advance(double seconds)
        {
            for (; (_periods + 1) * 256.0 / SampleRate <= seconds; _periods++) _queued = Math.Max(0, _queued - 256);
        }

        public void Dispose() { }
    }

    private sealed class Saves : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;
        public bool SaveGame(Dgroup state) => false;
        public bool CalibrationFailed(int stick, int step) => true;
    }

    /// <summary>The program as the window runs it, on a simulated clock and device.</summary>
    private sealed class Runner : IDisposable
    {
        private readonly AudioThreadProbe.ManualTime _time = new();
        private readonly Device _device = new();
        private readonly HostLoop _loop;
        private AudioThreadProbe.Simulation? _thread;
        private long _updates;

        public Runner(params string[] args)
        {
            Program = HostArguments.Parse(args).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]), new Saves());
            var sound = (HostSound)Program.SoundHost;
            sound.Written += Writes.Add;
            sound.Music!.WrittenAt += Music.Add;
            Menu = sound.Player.Menu;
            if (Menu is not null) Menu.Written += MenuWrites.Add;
            _loop = new HostLoop(Program, _time, () => _device, TextWriter.Null, start: t => _thread = new(t, _device.Advance, _time, 0.005, 0.002, 7));
            _loop.Load();
        }

        public ProgramHost Program { get; }
        public MenuMusic? Menu { get; }

        /// <summary>Writes of the original's music driver and effect machine; those of the driver alone; those of the menu music.</summary>
        public List<OplWrite> Writes { get; } = [];
        public List<OplWrite> Music { get; } = [];
        public List<OplWrite> MenuWrites { get; } = [];
        public List<short> Samples => _device.Samples;

        public void Update(params byte[] held)
        {
            double now = _updates++ / UpdateHz;
            _thread!.Until(now);
            _time.Seconds = now;
            _loop.Update(_updates == 1 ? TimeSpan.Zero : TimeSpan.FromSeconds(1 / UpdateHz), held);
            Assert.Null(_loop.Audio!.State.Error);
        }

        public void Dispose() => _loop.Dispose();
    }

    /// <summary>Keys for a tenth of a second each, by time.</summary>
    private static byte[] Held(double t, (double At, byte Key)[] keys) => [.. keys.Where(k => t >= k.At && t < k.At + 0.1).Select(k => k.Key)];

    private static int FirstDifference(List<short> a, List<short> b, int from = 0)
    {
        int n = Math.Min(a.Count, b.Count);
        for (int i = from; i < n; i++)
            if (a[i] != b[i]) return i;
        return n;
    }

    /// <summary>
    /// From the intro through every menu – level, settings, disk with a failed load, info, controls – into the first week. Until the first click nothing is
    /// different; from then on the untouched music lies under the clicks, sample for sample, at the same place and the same loudness; the handover adds no step
    /// larger than the music's own; nothing is cut off; and when the game starts it is gone. Game side and original writes are those of <c>--original-musik</c> all
    /// the time. Counter-checks, red: the second driver started at the click, not told of the start of the game, clicks on the second OPL2, no fade.
    /// </summary>
    [GameDataTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_music_lies_unchanged_under_the_clicks_until_the_game_starts(bool computingTime)
    {
        (double, byte)[] keys =
        [
            (6, F6), (8, F1), (8.5, F1), (9, Enter), (11, F7), (13, F1), (13.3, Right), (13.6, Enter), (15, F8), (17, L), (17.5, Enter), (19, F9), (21, Enter), (23, F1),
            (23.4, F2), (24, Enter), (26, F1), (26.5, F1), (27, Enter),
        ];
        string[] common = computingTime ? [] : [HostArguments.WithoutComputingTime];
        using var original = new Runner([.. common, HostArguments.OriginalMusicOption]);
        using var untouched = new Runner([.. common, HostArguments.OriginalMusicOption]);
        using var now = new Runner(common);
        Assert.Null(original.Menu);
        int gameStarts = 0;
        for (int i = 0; i < 34 * UpdateHz; i++)
        {
            var held = Held(i / UpdateHz, keys);
            original.Update(held);
            now.Update(held);
            untouched.Update();
            if (!original.Program.Core.Bytes.AsSpan().SequenceEqual(now.Program.Core.Bytes)) Assert.Fail($"update {i}: the data segments differ");
            Assert.Equal((original.Program.LastFrame, original.Program.Time?.VideoFrame), (now.Program.LastFrame, now.Program.Time?.VideoFrame));
            if (gameStarts == 0 && now.Program.Machine.Status == ProgramStatus.InWeek) gameStarts = now.Samples.Count;
        }
        Assert.Equal(original.Writes, now.Writes);
        Assert.Equal(original.Samples.Count, now.Samples.Count);
        Assert.InRange(gameStarts / (double)Rate, 27, 30);

        int click = FirstDifference(original.Samples, untouched.Samples), fade = (int)(MenuMusicVoice.FadeSeconds * Rate) + 1;
        Assert.InRange(click / (double)Rate, 6, 6.2);
        Assert.InRange(FirstDifference(original.Samples, now.Samples), click - 64, click + fade); // the driver's eleven voices end one chip sample after the other
        int end = click + fade;
        while (end < now.Samples.Count && now.Samples[end] - original.Samples[end] == untouched.Samples[end]) end++;
        output.WriteLine($"first click {click / (double)Rate:F3} s, music unchanged to {end / (double)Rate:F3} s, game from {gameStarts / (double)Rate:F3} s");
        Assert.InRange(end / (double)Rate, gameStarts / (double)Rate - 0.02, gameStarts / (double)Rate + 0.15);
        Assert.Equal(now.Samples.Count, FirstDifference(original.Samples, now.Samples, end + fade));

        // it is music all the way, not silence that agrees with silence; nothing is clipped
        for (int second = 7; second < 27; second++)
            Assert.True(untouched.Samples.Skip(second * Rate).Take(Rate).Max(s => Math.Abs((int)s)) > 500, $"second {second}");
        int peak = now.Samples.Max(s => Math.Abs((int)s));
        output.WriteLine($"peak {peak}, original {original.Samples.Max(s => Math.Abs((int)s))}, untouched {untouched.Samples.Max(s => Math.Abs((int)s))}");
        Assert.True(peak < short.MaxValue);
        // faded in and out: a tenth of the fade away from silence there is next to nothing
        int last = now.Samples.Count - 1;
        while (now.Samples[last] == original.Samples[last]) last--;
        int first = FirstDifference(original.Samples, now.Samples, click - 64);
        for (int i = 0; i < fade / 10; i++)
            foreach (int at in new[] { first + i, last - i })
                Assert.InRange(Math.Abs(now.Samples[at] - original.Samples[at]), 0, 400);
        Assert.InRange(last - end, fade * 9 / 10, fade);
        // no crackle where one OPL2 takes over from the other and where it ends: no step from sample to sample above those of music and click by themselves
        static int Step(List<short> s, int from, int to) => Enumerable.Range(from, to - from).Max(i => Math.Abs(s[i + 1] - s[i]));
        foreach (int at in new[] { click, end })
        {
            int step = Step(now.Samples, at - fade, at + 2 * fade), own = Step(original.Samples, at - fade, at + 2 * fade), music = Step(untouched.Samples, click - Rate, click + Rate);
            output.WriteLine($"step at {at}: {step}, original {own}, music {music}");
            Assert.True(step <= own + music, $"step {step} at {at}, original {own}, music {music}");
        }
    }

    private static List<(byte, byte)> Registers(IEnumerable<OplWrite> writes) => [.. writes.Select(w => (w.Register, w.Value))];

    /// <summary>
    /// Sound off in the settings silences everything, the music stands meanwhile; on again it goes on at the same place, on the same beat of the timer. The
    /// clicks behave as in the original. Counter-checks, red: the music plays on unheard, the sound's switch ignored.
    /// </summary>
    [GameDataFact]
    public void Sound_off_stops_the_music_and_on_lets_it_go_on_at_the_same_place()
    {
        (double, byte)[] keys = [(5, F7), (8, S), (9, F1), (13, S), (16, F1)];
        using var original = new Runner(HostArguments.OriginalMusicOption);
        using var untouched = new Runner(HostArguments.OriginalMusicOption);
        using var now = new Runner();
        int off = 0, on = 0, offWrites = 0, onWrites = 0;
        for (int i = 0; i < 20 * UpdateHz; i++)
        {
            var held = Held(i / UpdateHz, keys);
            foreach (var r in new[] { original, now }) r.Update(held);
            untouched.Update();
            bool sound = now.Program.Core.S16(DgroupLayout.Sound) != 0;
            if (off == 0 && !sound) off = now.Samples.Count;
            if (off > 0 && on == 0 && sound) on = now.Samples.Count;
            if (off > 0 && offWrites == 0 && now.Samples.Count > off + Rate / 4) offWrites = now.MenuWrites.Count;
            if (onWrites == 0 && on > 0) onWrites = now.MenuWrites.Count;
        }
        Assert.Equal(original.Writes, now.Writes);
        Assert.InRange(off / (double)Rate, 8, 8.3);
        Assert.InRange(on / (double)Rate, 13, 13.3);
        // silence: nobody plays anything between
        int quietFrom = off + Rate / 4;
        Assert.Equal(offWrites, onWrites);
        for (int i = quietFrom; i < on - 1; i++) Assert.True(now.Samples[i] == original.Samples[i], $"sample {i}");
        Assert.InRange(now.Samples.Skip(quietFrom + Rate).Take(on - quietFrom - Rate - 1).Max(s => Math.Abs((int)s)), 0, 2);
        // the same writes in the same order, only later: by the pause, which is a multiple of the music's beat
        var music = untouched.Music.SkipWhile(w => w.Tick == 0).ToList();
        var menu = now.MenuWrites.SkipWhile(w => w.Tick == 0).ToList();
        Assert.True(menu.Count > 1000);
        Assert.Equal(Registers(music).Take(menu.Count), Registers(menu));
        long[] later = [.. menu.Zip(music, (a, b) => a.Tick - b.Tick).Distinct()];
        Assert.Equal(2, later.Length);
        Assert.Equal(0, later[0]);
        Assert.InRange(later[1], 4.8 * 72.8, 5.2 * 72.8);
        Assert.Equal(0, later[1] % 4);
        Assert.True(now.Samples.Zip(original.Samples, (a, b) => Math.Abs(a - b)).Skip(on + Rate).Max() > 500);
    }

    // ------------------------------------------------------------------ without the audio thread

    /// <summary>The host's sound alone, with the commands of the original's calls (218B, 21A7).</summary>
    private sealed class Bench
    {
        private readonly SoundControl _control;
        private readonly Dgroup _state = ProgramSteps.InitialState(File.ReadAllBytes(TestGameData.Dos("T.EXE")));
        private int _done;

        private sealed class Answer(Bench bench) : IMusicDriverState
        {
            public byte PlaybackState
            {
                get
                {
                    bench.Flush();
                    return bench.Sound.PlaybackState;
                }
            }
        }

        public Bench()
        {
            Sound = HostSound.ForDirectory(TestGameData.DosDir, (segment, offset) =>
                System.Text.Encoding.ASCII.GetString(_state.Bytes, offset, Array.IndexOf(_state.Bytes, (byte)0, offset) - offset));
            Sound.UseMenuMusic();
            Sound.Music!.WrittenAt += Music.Add;
            Sound.Player.Menu!.Written += Menu.Add;
            _control = new SoundControl(new Answer(this));
            _state.Set(SoundControl.SoundDevice, (ushort)1);
            _control.Start(_state, Sound.DriverVector, Sound.Allocate);
            Flush();
        }

        public HostSound Sound { get; }
        public List<OplWrite> Music { get; } = [];
        public List<OplWrite> Menu { get; } = [];
        public long Ticks { get; private set; }

        private void Flush()
        {
            var commands = _control.Commands.Skip(_done).ToList();
            _done += commands.Count;
            if (commands.Count > 0) Sound.Execute(commands);
        }

        public void Play(ushort piece, ushort flags)
        {
            _control.PlayMusic(_state, piece, flags);
            Flush();
        }

        public void Click()
        {
            _control.PlayEffect(_state, 0, 2);
            Flush();
        }

        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) Sound.Tick(++Ticks, Ticks % 4 == 0);
        }

        public bool Heard => Sound.Player.Menu!.Heard;
    }

    /// <summary>
    /// The menu's piece started by the program: the second driver plays the same rows at the same ticks, whatever sub-tick the piece before left behind – a row
    /// begun takes up to three ticks of the music. Counter-check, red: the sub-tick not taken over.
    /// </summary>
    [GameDataTheory]
    [InlineData(400)]
    [InlineData(404)]
    [InlineData(408)]
    [InlineData(412)]
    public void Both_drivers_play_in_step(int ticks)
    {
        var bench = new Bench();
        bench.Play(0, 0);
        bench.Run(ticks);
        bench.Play(1, 2);
        long start = bench.Ticks;
        bench.Run(3000);
        Assert.False(bench.Heard);
        var music = bench.Music.Where(w => w.Tick > start).ToList();
        Assert.True(music.Count > 1000);
        Assert.Equal(music, bench.Menu.Where(w => w.Tick > start));
        bench.Click();
        Assert.False(bench.Sound.Music!.TimerActive);
        bench.Run(1);
        Assert.True(bench.Heard);
    }

    /// <summary>
    /// The intro ends of itself after more than two minutes: in the original the menu is silent from then on. Here the menu's piece follows, clicked or not, and
    /// repeats: half an hour later there is still music. The end music is none of the menu's. Counter-checks, red: nothing after the end, the intro once more.
    /// </summary>
    [GameDataTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Behind_the_intro_the_menus_piece_follows_and_repeats(bool click)
    {
        var bench = new Bench();
        bench.Play(0, 0);
        bench.Run(700);
        if (click) bench.Click();
        int minutes = 0;
        for (; minutes < 30; minutes++)
        {
            int before = bench.Menu.Count;
            bench.Run(60 * 73);
            Assert.True(bench.Menu.Count > before + 300, $"minute {minutes + 1}");
            Assert.Equal(!bench.Sound.Music!.TimerActive, bench.Heard);
            Assert.True(minutes < 4 || bench.Heard);
        }
        // the piece behind the intro is the one 218B:0094(1, 2) starts
        var alone = new Bench();
        alone.Play(1, 2);
        alone.Run(3000);
        // every voice's note after each tick; the tick the intro ends at is the one of the original's driver
        static List<(long, byte, byte)> Notes(IEnumerable<OplWrite> writes, long start) =>
            [.. writes.Where(w => w.Tick > start && w.Tick < start + 2900 && w.Register is >= 0xA0 and <= 0xB8 or 0xBD).GroupBy(w => (w.Tick, w.Register))
                .Select(g => (g.Key.Tick - start, g.Key.Register, g.Last().Value)).Where(n => n.Register == 0xBD || (n.Value & 0x20) != 0 || n.Register < 0xB0)];
        var intro = new Bench();
        intro.Play(0, 0);
        while (intro.Sound.Music!.TimerActive) intro.Run(4);
        output.WriteLine($"the intro plays {intro.Ticks / 72.82:F0} s");
        Assert.InRange(intro.Ticks / 72.82, 120, 300);
        var expected = Notes(alone.Music, 0);
        Assert.True(expected.Count > 300);
        Assert.Equal(expected, Notes(bench.Menu, intro.Ticks));

        bench.Sound.Menu(MenuMusicState.Off);
        int silent = bench.Menu.Count;
        bench.Play(2, 3);
        bench.Run(3000);
        Assert.Equal(silent, bench.Menu.Count);
        Assert.False(bench.Heard);
    }

    /// <summary>
    /// Back in the menu: after a week left with Backspace and after the end of a game the program starts the menu's piece, and it goes on under the clicks until the next game
    /// begins; with the sound turned off before, it begins when the sound is turned on. Counter-checks, red: not told of the way back, the piece not begun with
    /// the sound.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Back_in_the_menu_the_music_goes_on_as_well(bool gameOver)
    {
        var program = HostArguments.Parse([HostArguments.WithoutComputingTime, HostArguments.WithoutRobots]).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]), new Saves());
        var sound = (HostSound)program.SoundHost;
        var menu = sound.Player.Menu!;
        int begun = 0;
        menu.Restarted += () => begun++;
        long tick = 0;
        void Run(int frames, params byte[] held)
        {
            for (int i = 0; i < frames; i++)
            {
                program.Frame(program.LastFrame + 1, held);
                sound.Tick(++tick, tick % 4 == 0);
            }
        }
        void Press(byte key, int after = 60)
        {
            Run(6, key);
            Run(after);
        }
        void Play()
        {
            Press(Enter, 200);
            for (int i = 0; program.Machine.Status != ProgramStatus.InWeek; i++)
            {
                Assert.True(i < 1000);
                Run(1, i % 200 < 10 ? [0x31] : []); // N: a new game, where the menu asks
            }
            Run(20);
            Assert.False(menu.Playing);
            Assert.False(menu.Heard);
        }
        void Back()
        {
            if (gameOver)
            {
                program.Core.Set(DgroupLayout.Target, 0);
                for (int i = 0; program.MenuReturn!.Returns == 0; i++)
                {
                    Assert.True(i < 100_000);
                    Run(1, i % 100 < 5 && program.GameOver ? [Space] : []);
                    Assert.False(menu.Heard);
                }
                Run(1);
            }
            else
            {
                for (int i = 0; program.Machine.Status == ProgramStatus.InWeek; i++)
                {
                    Assert.True(i < 10_000);
                    Run(1, i % 20 < 10 ? [Backspace] : [Backspace, Space, Insert]);
                }
            }
            Run(300);
            Assert.Equal(ProgramLoop.MainMenu, program.Machine.NextStep);
        }

        Run(300);
        Press(F1);
        Assert.True(menu.Heard);
        Press(F1);
        Play();
        Back();
        Assert.True(sound.Music!.TimerActive); // the original's own start of the menu's piece
        Assert.False(menu.Heard);
        Press(F2);
        Assert.False(sound.Music.TimerActive);
        Assert.True(menu.Heard);
        if (gameOver) return; // a second end in one session takes the end screens 65,536 frames per bow (docs/routines/20B3_008E_ende.md)
        Press(F2);
        Press(F7, 200);
        Press(S);
        Assert.False(menu.Heard);
        Press(Enter, 200);
        Play();
        Back();
        Assert.False(sound.Music.TimerActive);
        Assert.False(menu.Playing);
        Press(F7, 200);
        Assert.Equal(2, begun); // intro, menu's piece
        Press(S);
        Assert.True(menu.Heard);
        Assert.Equal(3, begun); // from its beginning, not where the music stopped before the game
    }
}
