using System.Text.Json;
using Microsoft.Xna.Framework.Input;
using Traders.App;
using Traders.App.Audio;
using Traders.App.BugReport;
using Traders.App.Input;
using Traders.App.Rendering;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.Tests.Audio;
using Xunit.Abstractions;

namespace Traders.Tests.App.BugReport;

/// <summary>
/// The bug report in the running program (#486), through the host's own loop (<see cref="HostLoop"/>, <see cref="BugReportControl"/>) on a
/// simulated clock and sound device: the game does not notice a report, and a report holds the game as it stands.
/// </summary>
public sealed class ReportGameTests(ITestOutputHelper output) : IDisposable
{
    private const double UpdateHz = 64; // a step that has no remainder in any of the clocks

    private readonly string _folder = Directory.CreateTempSubdirectory("traders-bericht-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The simulated device, with its queue given back for a hold.</summary>
    private sealed class Device : IPcmOutput
    {
        private readonly Queue<short> _queue = new();
        private long _periods;
        public int SampleRate => SdlPcmOutput.DefaultSampleRate;
        public int DeviceSamples => 256;
        public int QueuedSamples => _queue.Count;

        public void Submit(ReadOnlySpan<short> samples)
        {
            foreach (short s in samples) _queue.Enqueue(s);
        }

        public void Replace(Func<int, short[]> replacement)
        {
            var samples = replacement(_queue.Count);
            _queue.Clear();
            Submit(samples);
        }

        public void Advance(double seconds)
        {
            for (; (_periods + 1) * 256.0 / SampleRate <= seconds; _periods++)
                for (int i = 0; i < 256 && _queue.TryDequeue(out _); i++) { }
        }

        public void Dispose() { }
    }

    /// <summary>The program as <see cref="HostGame"/> runs it.</summary>
    private sealed class Host : IDisposable
    {
        private readonly HostKeyboard _keyboard = new(new HostOptions());
        private AudioThreadProbe.Simulation? _thread;
        private long _updates;

        public Host(string folder, bool computingTime, bool sound, bool recorder = true)
        {
            Program = HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime]).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]), new NoSaves());
            if (sound)
            {
                var played = (Traders.App.Sound.HostSound)Program.SoundHost;
                played.Written += Writes.Add;
                played.Player.Menu!.Written += MenuWrites.Add;
            }
            Recorder = new BugReportRecorder(() => new ShownPicture(Program.ShownVram, Program.ShownDisplayStart, Program.ShownDac), new RecentLines(100));
            var device = new Device();
            Loop = new HostLoop(Program, Time, () => sound ? device : null, TextWriter.Null, start: t => _thread = new(t, device.Advance, Time, 0.005, 0.002, 7))
            {
                Recorder = recorder ? Recorder : null,
            };
            Loop.Load();
            Control = new BugReportControl(Loop, Program, Recorder, () => new("0.9.0", "abc", "", "Linux", "Fenster", "Ton", Privacy.Here()),
                new ReportStore([folder]), () => "", () => new DateTime(2026, 12, 24));
        }

        public ProgramHost Program { get; }
        public BugReportRecorder Recorder { get; }
        public HostLoop Loop { get; }
        public BugReportControl Control { get; }
        public AudioThreadProbe.ManualTime Time { get; } = new();
        public List<OplWrite> Writes { get; } = [];

        /// <summary>Those of the music that goes on under the clicks of the menu (#502).</summary>
        public List<OplWrite> MenuWrites { get; } = [];

        /// <summary>Updates of the game so far.</summary>
        public int Played { get; private set; }

        public void Update(params Keys[] pressed)
        {
            double now = _updates++ / UpdateHz;
            _thread?.Until(now);
            Time.Seconds = now;
            bool held = Loop.Held;
            Control.Update(true, UsKeyboard.Hold(pressed), TimeSpan.FromSeconds(1 / UpdateHz), keys =>
            {
                if (!Loop.Held) Played++;
                Loop.Update(_updates == 1 ? TimeSpan.Zero : TimeSpan.FromSeconds(1 / UpdateHz), _keyboard.Update(keys));
            });
            if (held != Loop.Held) Loop.Audio?.Wake(); // the thread is woken at once (AudioThread.Hurry)
        }

        /// <summary>The picture on the screen.</summary>
        public uint[] Shown()
        {
            var pixels = new uint[320 * 200];
            FramePresenter.Present(Program.ShownVram, Program.ShownDisplayStart, Program.ShownDac, pixels);
            return pixels;
        }

        public void Dispose() => Loop.Dispose();
    }

    private sealed class NoSaves : Traders.Core.Menus.IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;
        public bool SaveGame(Dgroup state) => false;
    }

    /// <summary>Keys of a game from the intro through the menu into week 0, by the update of the game they are held in.</summary>
    private static Keys[] Played(int update)
    {
        double t = update / UpdateHz;
        foreach (var (at, key) in new[] { (8.0, Keys.F6), (10, Keys.F1), (12, Keys.Enter), (14, Keys.Enter), (22, Keys.Space), (26, Keys.Enter), (30, Keys.Space), (31, Keys.Enter) })
            if (t >= at && t < at + 0.1) return [key];
        return [];
    }

    /// <summary>
    /// A run with bug reports opened, typed into, saved and closed is bit for bit the run without: data segment with DS:10D2, picture, retraces and
    /// display frames after every update of the game, the OPL writes with their ticks. Reports in the intro, on a key of the game, in the
    /// menu, while the original computes, in the week; one of them for more than a minute, two right behind each other. Keys the
    /// original would take are pressed in the window all the time. Counter-checks (local), all red: <see cref="HostLoop.Hold"/> without effect; F12 mapped
    /// again; no block of the keys after closing; the thread not told of the hold (OPL); the recorder drawing a random number.
    /// </summary>
    [GameDataTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void A_run_with_reports_is_the_run_without(bool computingTime, bool sound)
    {
        const int updates = 45 * 64;
        // before update n of the game: a report open for m updates, saved or not
        var reports = new Dictionary<int, (int Length, bool Save)>
        {
            [2] = (5, false), [150] = (40, true), [151] = (3, false), [517] = (70, false), [650] = (4000, false), [777] = (10, true), [900] = (6, false),
            [1200] = (30, true), [1700] = (20, false), [2100] = (90, true), [2500] = (33, false),
        };
        using var plain = new Host(_folder, computingTime, sound, recorder: false);
        using var host = new Host(_folder, computingTime, sound);
        Keys[] typed = [Keys.Space, Keys.Enter, Keys.F1, Keys.A, Keys.Up, Keys.Back];
        while (plain.Played < updates)
        {
            var keys = Played(plain.Played);
            int next = plain.Played + 1;
            plain.Update(keys);
            if (reports.TryGetValue(next, out var report))
            {
                host.Update([.. keys, Keys.F12]);
                Assert.True(host.Loop.Held);
                for (int i = 0; i < report.Length; i++)
                {
                    host.Update([typed[i / 3 % typed.Length]]);
                    host.Control.Type('ü');
                }
                host.Update();
                if (report.Save)
                {
                    host.Update(Keys.LeftControl, Keys.Enter);
                    Assert.NotNull(host.Control.Window!.SavedTo);
                    host.Update(Keys.LeftControl);
                    host.Update(Keys.LeftControl, Keys.Space); // closes; the key is still held afterwards
                }
                else host.Update(Keys.Escape);
                Assert.False(host.Loop.Held);
            }
            else host.Update(keys);
            Assert.Equal(plain.Played, host.Played);
            string where = $"update {next}";
            if (!host.Program.Core.Bytes.AsSpan().SequenceEqual(plain.Program.Core.Bytes)) Assert.Fail($"{where}: the data segments differ");
            Assert.True(plain.Program.LastFrame == host.Program.LastFrame && plain.Program.Time?.VideoFrame == host.Program.Time?.VideoFrame, $"{where}: frames differ");
            if (!plain.Shown().AsSpan().SequenceEqual(host.Shown())) Assert.Fail($"{where}: the pictures differ");
        }
        Assert.Equal(reports.Values.Count(r => r.Save), Directory.GetFiles(_folder, "*.zip").Length);
        Assert.Equal(ProgramStatus.InWeek, host.Program.Machine.Status);
        output.WriteLine($"week {host.Program.Machine.WeekMachine!.Week}, call {host.Program.Machine.WeekMachine.NextStep}, {host.Writes.Count} OPL writes");
        if (!sound) return;
        foreach (var h in new[] { plain, host }) Assert.Equal((null, 0, 0), (h.Loop.Audio!.State.Error, h.Loop.Audio.State.Late, h.Loop.Audio.State.Shifts));
        long until = Math.Min(plain.Writes[^1].Tick, host.Writes[^1].Tick) - 1;
        Assert.True(until > 44 * Traders.App.Timing.HostClock.TimerHz);
        var expected = plain.Writes.Where(w => w.Tick <= until).ToList();
        Assert.True(expected.Count > 1500);
        Assert.Equal(expected, host.Writes.Where(w => w.Tick <= until));
        // the music of the menu stands and goes on with the game: 8 s to 14 s are clicks, with reports before, between and on them
        Assert.True(plain.MenuWrites[^1].Tick > 13 * Traders.App.Timing.HostClock.TimerHz);
        Assert.Equal(plain.MenuWrites, host.MenuWrites);
    }

    private static string OpenAndSave(Host host)
    {
        host.Update(Keys.F12);
        host.Update();
        host.Update(Keys.LeftControl, Keys.Enter);
        string file = host.Control.Window!.SavedTo!;
        Assert.NotNull(file);
        return UnpackedReport.Folder(file);
    }

    private static void CloseWindow(Host host)
    {
        host.Update();
        host.Update(Keys.Escape);
        host.Update();
    }

    /// <summary>
    /// Reports from the start, the menu and the week: the data segment, the picture and the place in the files are the program's, SAVEGAME.DAT comes
    /// where the original goes on with it, and taking the report changes nothing.
    /// </summary>
    [GameDataFact]
    public void A_report_holds_the_game_as_it_stands()
    {
        using var host = new Host(_folder, computingTime: true, sound: true);
        var seen = new List<string>();
        void Check(string phase, bool save)
        {
            byte[] before = [.. host.Program.Core.Bytes];
            string folder = OpenAndSave(host);
            string name = Path.GetFileName(folder);
            seen.Add(name);
            Assert.Contains(phase, name);
            var core = host.Program.Core;
            if (!File.ReadAllBytes(Path.Combine(folder, Report.SegmentFile)).AsSpan().SequenceEqual(core.Bytes)) Assert.Fail($"{name}: data segment");
            Assert.Equal(host.Shown(), PngReader.Colours(File.ReadAllBytes(Path.Combine(folder, Report.PictureFile))));
            using var state = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, Report.StateFile)));
            var json = state.RootElement;
            Assert.Equal($"{core.U32(DgroupLayout.RandomSeed):X8}", json.GetProperty("random").GetString());
            Assert.Equal((host.Loop.Clock.Frames - 1, host.Program.LastFrame), (json.GetProperty("displayFrame").GetInt64(), json.GetProperty("retrace").GetInt64()));
            Assert.Equal(host.Program.Machine.NextStep, json.GetProperty("programStep").GetInt32());
            Assert.Equal(Enumerable.Range(0, 4).Select(core.RobotLoot), json.GetProperty("robotLoot").EnumerateArray().Select(x => x.GetInt32()));
            string save1 = Path.Combine(folder, Report.SaveFile);
            Assert.Equal(save, File.Exists(save1));
            string text = File.ReadAllText(Path.Combine(folder, Report.TextFile));
            Assert.Equal(save, !text.Contains("nicht möglich"));
            Assert.Contains($"Zufall `{core.U32(DgroupLayout.RandomSeed):X8}`", text);
            if (save)
            {
                // read back it is the game: every saved value
                var loaded = new Dgroup(new byte[DgroupLayout.Size]);
                Assert.True(SaveGame.Read(File.ReadAllBytes(save1), loaded));
                Assert.All(SaveGame.Slots, slot => Assert.Equal(core.Bytes.AsSpan(slot.Offset, slot.Width).ToArray(), loaded.Bytes.AsSpan(slot.Offset, slot.Width).ToArray()));
            }
            // keys and pictures of the time before, the last picture of the past at most a quarter second old
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(folder, Report.PastFolder)));
            CloseWindow(host);
            output.WriteLine(name);
        }

        for (int i = 0; i < 3; i++) host.Update();
        Check("programmstart|hauptmenue".Split('|')[host.Program.Machine.NextStep < ProgramLoop.MainMenu ? 0 : 1], save: false);
        while (host.Played < 9 * 64) host.Update(Played(host.Played));
        Check("hauptmenue", save: false);
        while (host.Program.Machine.WeekMachine is null) host.Update(Played(host.Played));
        host.Update();
        Check("woche-0-", save: host.Program.Machine.WeekMachine.NextStep <= WeekSteps.ReportCall);
        while (host.Program.Machine.WeekMachine.NextStep < WeekSteps.StationsCall) host.Update(host.Played % 64 < 6 ? [Keys.Enter] : []);
        host.Update();
        host.Program.Core.SetRobotLoot(1, 70_000); // more than its word in the data segment holds (#541)
        Check("woche-0-stationen", save: false);
        string keys = File.ReadAllText(Path.Combine(_folder, "entpackt", seen[^1], Report.KeyFile));
        Assert.Contains("  1C  gedrückt\n", keys);
        Assert.Contains("  52  gedrückt\n", keys); // Enter as fire (#490)
        Assert.Contains("  40  losgelassen\n", keys); // F6 in the menu
        Assert.DoesNotContain("  58  ", keys);
        Assert.Contains("Ton-Log 10 s: ", File.ReadAllText(Path.Combine(_folder, "entpackt", seen[^1], Report.SoundFile)));
        Assert.Contains("Spieler 1: Computer, Steuerung Pfeiltasten, ", File.ReadAllText(Path.Combine(_folder, "entpackt", seen[^1], Report.TextFile)));
        Assert.Contains("Spieler 2: Computer, Steuerung Tasten W, A, S, D, Leertaste, ", File.ReadAllText(Path.Combine(_folder, "entpackt", seen[^1], Report.TextFile))); // #501
        Assert.Contains("Spieler 3: Computer, Steuerung keine (Art 0), ", File.ReadAllText(Path.Combine(_folder, "entpackt", seen[^1], Report.TextFile))); // #536
        Assert.Contains("1E (A) links", keys);
    }

    /// <summary>
    /// SAVEGAME.DAT only up to the week report: from call 4 on (the disasters) the week is changed, and the original would start it again (review F5).
    /// The program is put at each call as a report of there is loaded. Counter-check (local), red: also in call 4.
    /// </summary>
    [GameDataFact]
    public void The_save_game_comes_up_to_the_week_report_only()
    {
        using var host = new Host(_folder, computingTime: false, sound: false);
        while (host.Program.Machine.WeekMachine is null) host.Update(Played(host.Played));
        string folder = OpenAndSave(host);
        foreach (int step in new[] { 1, 4, 5, 11, 30 })
        {
            File.WriteAllText(Path.Combine(folder, Report.StateFile), $"{{\"weekStep\":{step}}}");
            var snapshot = GameSnapshot.Of(ReportedGame.Load(folder, new RecordedClock([])));
            Assert.Equal(step, snapshot.WeekStep);
            var (file, note) = snapshot.Save();
            Assert.Equal((step == 1, step != 1), (file is not null, note.Contains("die Woche schon verändert")));
        }
    }

    /// <summary>
    /// A program that has halted (call 18 left out, <see cref="ProgramHost.Halt"/>) and the end screens can be reported too: with the phase's name, the
    /// notice, all files, and no SAVEGAME.DAT.
    /// </summary>
    [GameDataTheory]
    [InlineData(false, "woche-0-roboter")]
    [InlineData(true, "woche-1-endbild")]
    public void A_halted_program_and_the_end_screens_can_be_reported(bool skipRobots, string name)
    {
        var program = ProgramHostTests.PlayToHalt(skipRobotPhase: skipRobots);
        byte[] before = [.. program.Core.Bytes];
        var recorder = new BugReportRecorder(() => new ShownPicture(program.ShownVram, program.ShownDisplayStart, program.ShownDac), new RecentLines(1));
        using var loop = new HostLoop(program, new AudioThreadProbe.ManualTime(), () => null, TextWriter.Null) { Recorder = recorder };
        var report = Report.Take(loop, program, recorder, new("0.9.0", "abc", "", "Linux", "Fenster", "Ton", Privacy.Here()), new DateTime(2026, 12, 24));
        Assert.EndsWith(name, report.FolderName);
        var files = report.Files("");
        string text = System.Text.Encoding.UTF8.GetString(files[0].Content);
        Assert.Equal(!skipRobots, text.Contains("Das Programm ist angehalten: `week 0: call 18 "));
        Assert.Contains("nicht möglich", text);
        Assert.Equal([Report.TextFile, Report.PictureFile, Report.StateFile, Report.SegmentFile, Report.FormatFile, Report.KeyFile, Report.SoundFile, Report.MessageFile], files.Select(f => f.Name));
        Assert.Equal(before, program.Core.Bytes);
    }

    /// <summary>
    /// The data segment of a report loaded into a fresh host (<see cref="ReportedGame"/>) goes on as the game it was taken from: with the same keys,
    /// counted from the start of each call, the whole data segment is the same after every call – from the week report of week 0 to
    /// that of week 1, and from the start of calls whose first frame changes nothing yet (the loaded call starts again). Left out is only which of the two pages is drawn on (<see cref="WeekScreens.PageState"/>),
    /// which the report's segment has from the core's last look at it. The other host has started another game before (its clock), so everything
    /// comes from the file. Counter-check in the test: one bit of the random state changed in the file → other game.
    /// </summary>
    [GameDataTheory]
    [InlineData(WeekSteps.ReportCall, 30)]
    [InlineData(WeekSteps.HarvestCall, 2)]
    [InlineData(WeekSteps.RobotCall, 2)]
    [InlineData(23, 2)]
    public void A_reported_game_goes_on_from_its_data_segment(int call, int calls)
    {
        using var host = new Host(_folder, computingTime: false, sound: false);
        var game = host.Program;
        while (game.Machine.WeekMachine is null) host.Update(Played(host.Played));
        var keys = new CallKeys(game);
        while (game.Machine.WeekMachine.NextStep < call) keys.Frame();
        string folder = OpenAndSave(host);
        Assert.Contains($"woche-0-{GameSnapshot.OfWeek(call).Slug}", folder);
        var loaded = ReportedGame.Load(folder, new RecordedClock([]));
        string segment = Path.Combine(folder, Report.SegmentFile);
        var bytes = File.ReadAllBytes(segment);
        bytes[DgroupLayout.RandomSeed] ^= 1;
        File.WriteAllBytes(segment, bytes);
        var changed = ReportedGame.Load(folder, new RecordedClock([]));

        keys = new CallKeys(game);
        CallKeys loadedKeys = new(loaded), changedKeys = new(changed);
        bool other = false;
        for (int i = 0, step = call; i < calls && (i == 0 || step != call); i++)
        {
            int week = game.Core.S16(DgroupLayout.Week);
            while (game.Machine.WeekMachine.NextStep == step) keys.Frame();
            // up to the week report the loaded week starts from its first call
            while (loaded.Machine.WeekMachine!.NextStep == step || loaded.Machine.WeekMachine.NextStep < step && loaded.Core.S16(DgroupLayout.Week) == week) loadedKeys.Frame();
            step = game.Machine.WeekMachine.NextStep;
            Assert.Equal(step, loaded.Machine.WeekMachine.NextStep);
            var different = Different(game, loaded);
            Assert.True(different.Count == 0, $"before call {step}: {different.Count} bytes differ: {string.Join(" ", different.Take(20).Select(o => $"{o:X4}"))}");
            for (int n = 0; n < 200_000 && changed.Machine.WeekMachine!.NextStep < step; n++) changedKeys.Frame();
            other |= Different(game, changed).Any(o => o is < DgroupLayout.RandomSeed or > DgroupLayout.RandomSeed + 3);
            output.WriteLine($"before call {step} of week {game.Core.S16(DgroupLayout.Week)}: equal");
        }
        if (call == WeekSteps.ReportCall) Assert.True(other); // two calls alone may not draw enough
    }

    /// <summary>
    /// What the recorder costs the running game: the run of <see cref="A_run_with_reports_is_the_run_without"/> without a report as fast as it goes, with and
    /// without it, in turn; then its own time and memory for an update and a picture. Needs the original files.
    /// </summary>
    [ReportProbeFact("FEHLERBERICHT_MESSUNG")]
    public void Cost_of_the_recorder()
    {
        var times = new Dictionary<bool, List<double>> { [false] = [], [true] = [] };
        for (int run = 0; run < 16; run++)
        {
            bool recorder = run % 2 == 1;
            using var host = new Host(_folder, computingTime: true, sound: false, recorder);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (host.Played < 45 * 64) host.Update(Played(host.Played));
            if (run >= 4) times[recorder].Add(watch.Elapsed.TotalMilliseconds);
        }
        foreach (var (recorder, list) in times) output.WriteLine($"{(recorder ? "mit" : "ohne")}: Median {list.Order().ElementAt(list.Count / 2):F0} ms für 45 s Spiel ({string.Join(" ", list.Select(t => t.ToString("F0")))})");

        using var one = new Host(_folder, computingTime: true, sound: false);
        one.Update();
        const int n = 100_000;
        foreach (bool pictures in new[] { false, true })
        {
            long clocks = one.Loop.Clock.Clocks + BugReportRecorder.PictureClocks * n, bytes = GC.GetAllocatedBytesForCurrentThread();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < n; i++) one.Recorder.Update((1, 1, pictures ? clocks + i * BugReportRecorder.PictureClocks : 0), TimeSpan.Zero, []);
            output.WriteLine($"Update {(pictures ? "mit" : "ohne")} Bild: {watch.Elapsed.TotalMicroseconds / n:F2} µs, {(GC.GetAllocatedBytesForCurrentThread() - bytes) / n} Bytes");
        }
    }

    private static List<int> Different(ProgramHost a, ProgramHost b) =>
    [
        .. Enumerable.Range(0, a.Core.Bytes.Length).Where(i => a.Core.Bytes[i] != b.Core.Bytes[i]
            && !WeekScreens.PageState.Any(p => i >= p.Offset && i < p.Offset + p.Length))
    ];

    /// <summary>Runs a program with ENTER every 90 frames, counted from the start of each call of the week.</summary>
    private sealed class CallKeys(ProgramHost program)
    {
        private int _frame, _step;

        public void Frame()
        {
            int step = program.Machine.WeekMachine!.NextStep;
            _frame = step == _step ? _frame + 1 : 0;
            _step = step;
            program.Frame(program.LastFrame + 1, _frame % 90 is >= 60 and < 66 ? [0x1C] : []);
        }
    }
}
