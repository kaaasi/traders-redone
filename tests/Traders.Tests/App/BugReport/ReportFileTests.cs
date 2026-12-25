using System.Text;
using Microsoft.Xna.Framework.Input;
using Traders.App;
using Traders.App.BugReport;
using Traders.App.Rendering;
using Traders.App.Timing;
using Traders.Tests.Audio;
using Traders.Vga;
using Xunit.Abstractions;

namespace Traders.Tests.App.BugReport;

/// <summary>
/// The bug report without the original files (#486): F12 and the keys, the recorder, the PNG writer, bericht.md, the folders and errors of
/// writing. The pictures are the host's colour bars and random pixels.
/// </summary>
public sealed class ReportFileTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("traders-bericht-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static readonly ReportSurroundings Around = new("0.9.0", "abc123", "", "Windows 11", "Fenster 960 × 600", "kein Tongerät",
        new Privacy(@"D:\Spiele\Traders\", @"C:\Users\Erika Muster", "Erika Muster", "WERKBANK"));

    /// <summary>The host without its window and without a program.</summary>
    private sealed class Host : IDisposable
    {
        public Host(ReportStore store, ReportSurroundings? around = null)
        {
            Dac = DemoPicture.ColourBars(Vram);
            Recorder = new BugReportRecorder(() => new ShownPicture(Vram, 0, Dac), Messages);
            Loop = new HostLoop(null, Time, () => null, TextWriter.Null) { Recorder = Recorder };
            Loop.Load();
            Control = new BugReportControl(Loop, null, Recorder, () => around ?? Around, store, () => "", () => new DateTime(2026, 12, 24, 18, 5, 9));
        }

        public ModeXMemory Vram { get; } = new();
        public byte[] Dac { get; }
        public RecentLines Messages { get; } = new(10);
        public AudioThreadProbe.ManualTime Time { get; } = new();
        public BugReportRecorder Recorder { get; }
        public HostLoop Loop { get; }
        public BugReportControl Control { get; }

        /// <summary>Keys the game got, one entry per update of the game.</summary>
        public List<Keys[]> Game { get; } = [];

        public void Update(params Keys[] pressed) => Update(true, pressed);

        public void Update(bool active, params Keys[] pressed)
        {
            Time.Seconds += 1 / 64.0;
            Control.Update(active, UsKeyboard.Hold(pressed), TimeSpan.FromSeconds(1 / 64.0), keys =>
            {
                Game.Add([.. keys.Select(UsKeyboard.Label)]);
                Loop.Update(TimeSpan.FromSeconds(1 / 64.0), []);
            });
        }

        public void Dispose() => Loop.Dispose();
    }

    private Host NewHost(Action<string, byte[]>? write = null, params string[] folders) =>
        new(new ReportStore(folders.Length == 0 ? [Path.Combine(_folder, "fehlerberichte")] : folders, write));

    /// <summary>
    /// F12 opens the window on its press only, with the keyboard in the window; the game never gets it, nor any key while the window is open,
    /// and Esc, Enter and Ctrl afterwards only once they were released. Counter-checks (local), red: F12 mapped again, no block after closing,
    /// F12 taken while it is held, the keys of before not released.
    /// </summary>
    [Fact]
    public void The_game_gets_neither_F12_nor_the_keys_of_the_window()
    {
        using var h = NewHost();
        h.Update(Keys.F12); // held when the window gets the keyboard
        Assert.Null(h.Control.Window);
        h.Update(Keys.A);
        h.Update(Keys.A, Keys.F12);
        Assert.NotNull(h.Control.Window);
        Assert.True(h.Loop.Held);
        Assert.Equal([[], [Keys.A], [Keys.A], []], h.Game); // the last one releases the keys
        long clocks = h.Loop.Clock.Clocks;
        h.Game.Clear();
        h.Update(Keys.A, Keys.F12);
        h.Update(Keys.Space);
        h.Update(false, Keys.Enter);
        h.Update(Keys.F12);
        for (int i = 0; i < 40; i++) h.Update(); // longer than ReportWindow.ReturnTime
        Assert.NotNull(h.Control.Window);
        h.Update(Keys.Escape, Keys.LeftControl);
        Assert.Null(h.Control.Window);
        Assert.False(h.Loop.Held);
        Assert.Empty(h.Game);
        Assert.Equal(clocks, h.Loop.Clock.Clocks);
        h.Update(Keys.Escape, Keys.LeftControl, Keys.B);
        h.Update(Keys.LeftControl, Keys.B);
        h.Update(Keys.Escape, Keys.LeftControl);
        h.Update(Keys.LeftControl);
        h.Update();
        h.Update(Keys.LeftControl);
        Assert.Equal([[Keys.B], [Keys.B], [Keys.Escape], [], [], [Keys.LeftControl]], h.Game);
        // held on while another window has the keyboard: no new press; without the keyboard no window
        h.Update(false, Keys.F12);
        h.Update(Keys.F12);
        Assert.Null(h.Control.Window);
        // F12 still held when the window closes does not open it again
        h.Update();
        h.Update(Keys.F12);
        h.Update(Keys.F12, Keys.Escape);
        h.Update(Keys.F12);
        h.Update(Keys.F12);
        Assert.Null(h.Control.Window);
        Assert.All(h.Game, keys => Assert.DoesNotContain(Keys.F12, keys));
        Assert.Empty(Traders.App.Input.HostKeyMap.Bytes(Traders.App.Input.KeyPosition.F12, true));
        Assert.DoesNotContain(Traders.App.Input.KeyPosition.F12, Traders.App.Input.HostKeyMap.MappedKeys);
    }

    /// <summary>
    /// A key held when the window gets the keyboard back is no press (review F2): Esc keeps the text, Ctrl+Enter does not save, Backspace takes nothing
    /// away, and the folder stays in sight. Windows reports such a key only a moment later (<paramref name="later"/> updates), with its next repeat.
    /// Pressed again they work. Counter-checks (local), red: the keys of the first update not kept; no time in which Esc and the like do not close.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(20)]
    public void A_key_held_when_the_keyboard_comes_back_is_no_press(int later)
    {
        using var h = NewHost();
        void Back(params Keys[] held)
        {
            for (int i = 0; i < 10; i++) h.Update(false, held);
            for (int i = 0; i < later; i++) h.Update();
            for (int i = 0; i < 100; i++) h.Update(held);
        }
        h.Update();
        h.Update(Keys.F12);
        h.Update();
        var window = h.Control.Window!;
        foreach (char c in "hallo") h.Control.Type(c);
        Back(Keys.Escape);
        Assert.Same(window, h.Control.Window);
        Assert.Equal("hallo", window.Field.Text);
        if (later == 0)
        {
            Back(Keys.LeftControl, Keys.Enter);
            Back(Keys.Back);
            Assert.Null(window.SavedTo);
            Assert.Equal("hallo", window.Field.Text);
        }
        h.Update();
        h.Update(Keys.Back);
        Assert.Equal("hall", window.Field.Text);
        h.Update(Keys.LeftControl, Keys.Enter);
        Assert.NotNull(window.SavedTo);
        Back(Keys.A);
        Assert.Same(window, h.Control.Window);
        Assert.True(h.Loop.Held);
        h.Update();
        h.Update(Keys.Escape);
        Assert.Null(h.Control.Window);
    }

    /// <summary>
    /// A key already held when F12 opens the window is no press in it (review of #492, N1): Esc does not close, Ctrl+Enter does not save, Backspace and Enter
    /// leave the text alone. Pressed again they work. Counter-check (local), red: the window opened without the keys held.
    /// </summary>
    [Theory]
    [InlineData(Keys.Escape)]
    [InlineData(Keys.LeftControl, Keys.Enter)]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Back)]
    public void A_key_held_when_the_window_opens_is_no_press(params Keys[] held)
    {
        using var h = NewHost();
        h.Update();
        h.Update(held);
        h.Update([.. held, Keys.F12]);
        var window = h.Control.Window!;
        window.Field.Insert("hallo");
        for (int i = 0; i < 100; i++) h.Update(held); // longer than ReportWindow.RepeatDelay
        Assert.Same(window, h.Control.Window);
        Assert.Null(window.SavedTo);
        Assert.Equal("hallo", window.Field.Text);
        h.Update();
        h.Update(held);
        Assert.Equal(held is [Keys.Escape], h.Control.Window is null);
        Assert.Equal(held.Length == 2, window.SavedTo is not null);
        Assert.Equal(held switch { [Keys.Enter] => "hallo\n", [Keys.Back] => "hall", _ => "hallo" }, window.Field.Text);
    }

    /// <summary>
    /// The time held does not exist for the game's clock, the time between the last update and the hold and that from the release on does;
    /// held twice without an update in between too. Counter-checks (local), red: the time before the hold dropped, the update's own time taken.
    /// </summary>
    [Fact]
    public void The_clock_goes_on_where_it_stopped()
    {
        var time = new AudioThreadProbe.ManualTime();
        using var loop = new HostLoop(null, time, () => null, TextWriter.Null);
        loop.Load();
        void At(double seconds) => time.Seconds = seconds;
        loop.Update(TimeSpan.Zero, []);
        At(0.020);
        loop.Update(TimeSpan.FromSeconds(0.020), []);
        At(0.023);
        loop.Hold();
        loop.Hold();
        At(5);
        loop.Update(TimeSpan.FromSeconds(1), []); // nothing
        Assert.Equal((long)(0.020 * HostClock.PitHz), loop.Clock.Clocks);
        loop.Release();
        loop.Release();
        At(5.004);
        loop.Hold();
        At(9);
        loop.Release();
        At(9.013);
        loop.Update(TimeSpan.FromSeconds(4), []);
        Assert.Equal((long)(0.040 * HostClock.PitHz), loop.Clock.Clocks);
        At(9.023);
        loop.Update(TimeSpan.FromSeconds(0.010), []);
        Assert.Equal((long)(0.050 * HostClock.PitHz), loop.Clock.Clocks);
    }

    [Fact]
    public void A_png_read_back_is_the_same_picture()
    {
        var random = new Random(486);
        var indices = new byte[320 * 200];
        var palette = new byte[768];
        random.NextBytes(indices);
        random.NextBytes(palette);
        var (width, height, read, colours) = PngReader.Read(Png.Encode(320, 200, indices, palette));
        Assert.Equal((320, 200), (width, height));
        Assert.Equal(indices, read);
        Assert.Equal(palette, colours);
    }

    /// <summary>The copy of a page is what the window shows, also where the page runs over the end of video memory, and stays when that changes.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0x3E80)]
    [InlineData(0xF123)]
    public void A_picture_taken_is_the_one_shown(int start)
    {
        var random = new Random(start);
        var vram = new ModeXMemory();
        foreach (var plane in vram.Planes) random.NextBytes(plane);
        var dac = new byte[768];
        random.NextBytes(dac);
        var shown = new uint[320 * 200];
        FramePresenter.Present(vram, start, dac, shown);
        var picture = new ReportPicture();
        picture.Take(new ShownPicture(vram, start, dac), (1, 2, 3));
        foreach (var plane in vram.Planes) Array.Clear(plane);
        Array.Clear(dac);
        Assert.Equal(shown, picture.Rgba());
        Assert.Equal(shown, PngReader.Colours(picture.ToPng()));
    }

    /// <summary>The ring holds the last ten seconds, four pictures a second in the game's time, and the last minutes of the keys.</summary>
    [Fact]
    public void The_recorder_keeps_the_last_pictures_and_keys()
    {
        var vram = new ModeXMemory();
        var recorder = new BugReportRecorder(() => new ShownPicture(vram, 0, new byte[768]), new RecentLines(1));
        Assert.Empty(recorder.Pictures);
        long clocks = 0;
        for (int i = 0; i < 64 * 400; i++)
        {
            clocks = i * HostClock.PitHz / 64;
            vram.Planes[0][0] = (byte)(i / 16);
            // a key every ten seconds
            recorder.Update((i, i + 1000, clocks), TimeSpan.FromSeconds(1 / 64.0), i % 640 < 5 ? [0x1C] : []);
        }
        Assert.Equal(BugReportRecorder.PictureCount, recorder.Pictures.Count);
        Assert.Equal([.. Enumerable.Range(0, 40).Select(i => (long)(64 * 400 - 16 * (40 - i)))], recorder.Pictures.Select(p => p.At.Frame));
        Assert.All(recorder.Pictures, p => Assert.Equal((byte)(p.At.Frame / 16), p.Indices()[0]));
        var keys = recorder.Keys(clocks);
        Assert.Equal(60, keys.Count);
        Assert.Equal((64 * 390L, 64 * 390L + 1000, (byte)0x1C, true), (keys[^2].Frame, keys[^2].Retrace, keys[^2].Scancode, keys[^2].Down));
        Assert.Equal((64 * 390L + 5, false), (keys[^1].Frame, keys[^1].Down));
        Assert.Equal(64, recorder.UpdatesPerSecond, 0.01);
        // a stall: one picture, then four a second again
        recorder.Update((99999, 0, clocks + 3 * HostClock.PitHz), TimeSpan.FromSeconds(3), []);
        recorder.Update((100000, 0, clocks + 3 * HostClock.PitHz + 1), TimeSpan.Zero, []);
        Assert.Equal(99999, recorder.Pictures[^1].At.Frame);
    }

    [Fact]
    public void The_last_messages_are_kept_and_passed_on()
    {
        var also = new StringWriter { NewLine = "\n" };
        using var lines = new RecentLines(3, also, () => "t ");
        lines.WriteLine("eins");
        lines.Write("zw");
        lines.Write("ei\r\ndrei\n");
        lines.WriteLine("vier");
        lines.Keep("fünf");
        Assert.Equal(["t drei", "t vier", "t fünf"], lines.Lines);
        Assert.Equal("eins\nzwei\r\ndrei\nvier\n", also.ToString());
    }

    private static string Read(string folder, string file) => File.ReadAllText(Path.Combine(folder, file), new UTF8Encoding(false, true));

    private string[] Reports(string place = "fehlerberichte") =>
        Directory.Exists(Path.Combine(_folder, place)) ? [.. Directory.GetDirectories(Path.Combine(_folder, place)).Order()] : [];

    private static void Save(Host h, string text)
    {
        h.Update();
        h.Update(Keys.F12);
        h.Control.Window!.Field.Insert(text);
        h.Update();
        h.Update(Keys.LeftControl, Keys.Enter);
    }

    /// <summary>
    /// A report from the key to the files: the user's text word for word whatever is in it, the sections of the issue form, the picture as shown,
    /// the list of the files complete; a second one in the same second gets a number.
    /// </summary>
    [Fact]
    public void A_report_holds_the_text_word_for_word_and_all_files()
    {
        const string text = "Öl & <b>Gas</b> | 100 %\n```\n# keine Überschrift\n````\n\n  - \\* „Zitat“ 漢 😀\n![x](y) `z`\n<!-- weg?";
        using var h = NewHost();
        h.Messages.WriteLine(@"Fehler in C:\Users\Erika Muster\Spiele\x.dat auf \\WERKBANK\c");
        for (int i = 0; i < 64; i++) h.Update();
        Save(h, text);
        string folder = Assert.Single(Reports());
        Assert.Equal(folder, h.Control.Window!.SavedTo);
        Assert.Equal("2026-12-24_18-05-09_ohne-originaldateien", Path.GetFileName(folder));
        string report = Read(folder, "bericht.md");
        Assert.Contains("\n`````text\n" + text + "\n`````\n", report);
        Assert.Contains("![Bild im Moment des Tastendrucks](screenshot.png)", report);
        Assert.Contains("- **Version:** Traders Redone 0.9.0, Commit `abc123`\n", report);
        Assert.Contains("- **Optionen beim Start:** keine\n", report);
        // the sections of the issue form
        string form = File.ReadAllText(RepositoryPaths.File(".github", "ISSUE_TEMPLATE", "testbefund-v09.md"));
        var sections = form.Split('\n').Where(l => l.StartsWith("## ", StringComparison.Ordinal)).Select(l => l.TrimEnd()).ToList();
        Assert.Equal(5, sections.Count);
        int at = 0;
        foreach (string section in sections) Assert.True((at = report.IndexOf("\n" + section + "\n", at, StringComparison.Ordinal)) > 0, section);
        foreach (string field in new[] { "**Version:**", "**Betriebssystem:**", "**Optionen beim Start:**" })
        {
            Assert.Contains(field, form);
            Assert.Contains(field, report);
        }
        // every file is named, every file named is there
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/')).ToList();
        Assert.All(files.Where(f => f != "bericht.md" && !f.StartsWith("verlauf/", StringComparison.Ordinal)), f => Assert.Contains($"- `{f}`: ", report));
        Assert.Contains("- `verlauf/`: 5 Bilder", report);
        Assert.Equal(5, files.Count(f => f.StartsWith("verlauf/", StringComparison.Ordinal)));
        Assert.All(files, f => Assert.Matches(@"^[A-Za-z0-9_./-]+$", f));
        var shown = new uint[320 * 200];
        FramePresenter.Present(h.Vram, 0, h.Dac, shown);
        Assert.Equal(shown, PngReader.Colours(File.ReadAllBytes(Path.Combine(folder, "screenshot.png"))));
        // no names in what the program wrote itself
        string messages = Read(folder, "meldungen.txt");
        Assert.Equal("Fehler in <Pfad>\\x.dat auf <Pfad>\\c\n", messages);

        h.Update();
        h.Update(Keys.A);
        Assert.Null(h.Control.Window);
        Save(h, "");
        Assert.Equal(2, Reports().Length);
        Assert.EndsWith("_2", Reports()[1]);
        Assert.Contains("(kein Text eingegeben)", Read(Reports()[1], "bericht.md"));
    }

    /// <summary>
    /// What the program writes names neither the user nor the computer (review F3): paths are cut to their last part, inside the program's folder they are
    /// given from there; the names go as a part of a folder's name and with a domain too. What is no path stays.
    /// </summary>
    [Theory]
    // folders of users, network, any other
    [InlineData(@"C:\Users\Erika Muster\Spiele --aspect", @"<Pfad>\Spiele --aspect")]
    [InlineData(@"C:\Users\Erika Muster", "<Benutzerordner>")]
    [InlineData(@"D:\Users\Hans Test\x", @"<Pfad>\x")]
    [InlineData("\"D:\\Users\\Hans Test\" --aspect", "\"<Pfad>\\<Name>\" --aspect")]
    [InlineData(@"C:\Users\hans --scale 4", @"<Pfad>\<Name> --scale 4")]
    [InlineData("/home/hans/x", "<Pfad>/x")]
    [InlineData(@"\\werkbank\Freigabe\Erika Muster\x", @"<Pfad>\x")]
    [InlineData(@"\\WERKBANK.fritz.box\Spiele\x", @"<Pfad>\x")]
    [InlineData(@"\\werkbank.local\x", @"<Pfad>\x")]
    [InlineData(@"\\werkbank.local", @"\\<Name>")]
    [InlineData(@"E:\Spiele\Traders\DOS --scale 4", @"<Pfad>\DOS --scale 4")]
    [InlineData(@"D:\Privat\Steuer 2026\Traders\x", @"<Pfad>\x")]
    [InlineData("\"D:/Privat/Steuer 2026/Alte Spiele\" --aspect", "\"<Pfad>/Alte Spiele\" --aspect")]
    [InlineData(@"\\?\C:\Privat\x", @"\\?\<Pfad>\x")]
    [InlineData("file:///C:/Users/Erika%20Muster/x.dll", "file:///<Pfad>/x.dll")]
    [InlineData("file:///home/hans/x.dll", "file://<Pfad>/x.dll")]
    // names in other places
    [InlineData(@"D:\Daten Erika Muster\x", @"<Pfad>\x")]
    [InlineData(@"D:\Daten Erika Muster", @"<Pfad>\Daten <Name>")]
    [InlineData(@"D:\Sicherung\werkbank_2026.zip", @"<Pfad>\<Name>_2026.zip")]
    [InlineData(@"..\Daten-Erika Muster\DOS", @"..\Daten-<Name>\DOS")]
    [InlineData("werkbank.fritz.box antwortet erika muster nicht", "<Name> antwortet <Name> nicht")]
    // the program's folder
    [InlineData(@"D:\Spiele\Traders\gamedata\dos --aspect", @".\gamedata\dos --aspect")]
    [InlineData(@"d:/spiele/traders/gamedata/dos", "./gamedata/dos")]
    [InlineData(@"D:\Spiele\Traders\Erika Muster\x", @".\<Name>\x")]
    [InlineData(@"D:\Spiele\Traders 2\DOS", @"<Pfad>\DOS")]
    // sentences
    [InlineData(@"Could not find file 'C:\Users\Erika Muster\Erika's Spiele\x.dat'. at A.B(C d) in D:\a\src\X.cs:line 12",
        @"Could not find file '<Pfad>\x.dat'. at A.B(C d) in <Pfad>\X.cs:line 12")]
    [InlineData(@"Kein Zugriff auf C:\a\b.dat / Kein Platz auf D:\c\d.dat", @"Kein Zugriff auf <Pfad>\b.dat / Kein Platz auf <Pfad>\d.dat")]
    [InlineData("Access to the path '/mnt/c d/e.dat' is denied. at A.B() in /_/src/X.cs:line 3", "Access to the path '<Pfad>/e.dat' is denied. at A.B() in <Pfad>/X.cs:line 3")]
    [InlineData("Ton-Log 10 s: 4/3, E/A, 5 / 6, 44100 Hz; Traders.App.HostGame, https://github.com/kaaasi/x", "Ton-Log 10 s: 4/3, E/A, 5 / 6, 44100 Hz; Traders.App.HostGame, https://github.com/kaaasi/x")]
    [InlineData("Erika Musterfrau", "Erika Musterfrau")]
    public void Names_and_paths_are_taken_out(string text, string clean) => Assert.Equal(clean, Around.Privacy.Clean(text));

    /// <summary>
    /// Two paths in one line: what stands between them stays (#497), above all the file name and the first calls of an exception in a build of one's own
    /// in the user's folder. A folder on the way still goes where the user's or the program's folder stands inside another path.
    /// </summary>
    [Theory]
    // the two examples of the review
    [InlineData(@"Could not find file 'D:\a\x.dat'. at A.B() in C:\Users\Erika Muster\src\X.cs:line 12", @"Could not find file '<Pfad>\x.dat'. at A.B() in <Pfad>\X.cs:line 12")]
    [InlineData("'/a/b/x.dat' fehlt, siehe '/c/d/y.dat'", "'<Pfad>/x.dat' fehlt, siehe '<Pfad>/y.dat'")]
    // the second path in quotes, of any kind
    [InlineData(@"'D:\a\x.dat' fehlt, siehe 'C:\Users\Erika Muster\b\y.dat'", @"'<Pfad>\x.dat' fehlt, siehe '<Pfad>\y.dat'")]
    [InlineData(@"'D:\a\x.dat' fehlt (siehe '\\werkbank\c\y.dat')", @"'<Pfad>\x.dat' fehlt (siehe '<Pfad>\y.dat')")]
    [InlineData(@"'D:\a\x.dat', '..\b\y.dat'", @"'<Pfad>\x.dat', '..\b\y.dat'")]
    [InlineData("'/a/b' '/c/d'", "'<Pfad>/b' '<Pfad>/d'")]
    // the second path in the program's folder
    [InlineData(@"Could not find file 'E:\a\x.dat'. at A.B() in D:\Spiele\Traders\src\X.cs:line 12", @"Could not find file '<Pfad>\x.dat'. at A.B() in .\src\X.cs:line 12")]
    [InlineData(@"E:\a\x.dat (D:\Spiele\Traders\gamedata\dos)", @"<Pfad>\x.dat (.\gamedata\dos)")]
    // folders whose names look like the end of a path
    [InlineData(@"'D:\Hans' Bilder\Erika's Spiele\x.dat' fehlt", @"'<Pfad>\x.dat' fehlt")]
    [InlineData(@"'D:\Geheim 'neu'\x.dat' fehlt", @"'<Pfad>\x.dat' fehlt")]
    public void The_text_between_two_paths_stays(string text, string clean) => Assert.Equal(clean, Around.Privacy.Clean(text));

    /// <summary>The user's or the program's folder inside another path is a part of that path: the folders before it go too.</summary>
    [Theory]
    [InlineData("/mnt/Geheim (alt)/home/erika/Geheim/x", "<Pfad>/x")]
    [InlineData("/mnt/Geheim (alt)/opt/traders/Geheim/x", "<Pfad>/x")]
    [InlineData("'/mnt/Geheim's & (alt)/home/erika/x' fehlt", "'<Pfad>/x' fehlt")]
    [InlineData("Could not find file '/mnt/a/x.dat'. at A.B() in /home/erika/src/X.cs:line 12", "Could not find file '<Pfad>/x.dat'. at A.B() in <Pfad>/X.cs:line 12")]
    [InlineData("Could not find file '/mnt/a/x.dat'. at A.B() in /opt/traders/src/X.cs:line 12", "Could not find file '<Pfad>/x.dat'. at A.B() in ./src/X.cs:line 12")]
    [InlineData("/mnt/a/x.dat (/home/erika/y.dat)", "<Pfad>/x.dat (<Pfad>/y.dat)")]
    public void A_folder_known_inside_another_path_is_a_part_of_it(string text, string clean) =>
        Assert.Equal(clean, new Privacy("/opt/traders/", "/home/erika", "erika", "werkbank").Clean(text));

    /// <summary>
    /// The exception of a build of one's own in the user's folder under Windows: every call and every file stays, no folder does; in one line as
    /// <see cref="HostGame"/> keeps it and in lines of its own.
    /// </summary>
    [Theory]
    [InlineData(@"C:\Users\Erika Muster\source\Traders\src\Traders.App\bin\Release\net10.0\")] // run where it was built
    [InlineData(@"D:\Spiele\Traders\")]
    public void A_stack_trace_of_a_build_in_the_users_folder_keeps_its_calls(string programFolder)
    {
        const string source = @"C:\Users\Erika Muster\source\Traders\src\";
        string[] Lines(string file, string folder) =>
        [
            $"Ausnahme System.IO.FileNotFoundException: Could not find file '{file}'.",
            "   at System.IO.Strategies.OSFileStreamStrategy..ctor(String path, FileMode mode)",
            $@"   at Traders.Assets.GameFiles.Read(String name) in {folder}GameFiles.cs:line 41",
            $@"   at Traders.App.ProgramHost..ctor(String directory, IClockInput clock) in {folder}ProgramHost.cs:line 88",
            "   at Traders.App.HostArguments.<>c.<CreateProgram>b__0(Object _)",
            $@"   at Program.<Main>$(String[] args) in {folder}Program.cs:line 12",
        ];
        var privacy = new Privacy(programFolder, @"C:\Users\Erika Muster", "Erika Muster", "WERKBANK");
        foreach (string separator in new[] { " ", "\n", "\r\n" })
        {
            foreach (string file in new[] { @"E:\Geheim\T.EXE", @"C:\Users\Erika Muster\Geheim\T.EXE", @"\\WERKBANK\Geheim\T.EXE" })
                Assert.Equal(string.Join(separator, Lines(@"<Pfad>\T.EXE", @"<Pfad>\")), privacy.Clean(string.Join(separator, Lines(file, source + @"Traders.App\"))));
        }
    }

    /// <summary>Names that are words of the program's own messages: a short one only as a folder of its own, the program's own not at all.</summary>
    [Fact]
    public void Names_that_are_words_leave_the_messages_readable()
    {
        var privacy = new Privacy("/", "/", "s", "Traders");
        Assert.Equal("Ton-Log 10 s: Traders.App.HostGame", privacy.Clean("Ton-Log 10 s: Traders.App.HostGame"));
        Assert.Equal(@"..\<Name>\x", privacy.Clean(@"..\s\x"));
        Assert.Equal(@"<Pfad>\x \\<Name>", privacy.Clean(@"C:\Users\s\x \\Traders"));
        Assert.Equal("<Name>, <Name>", new Privacy("", "", "Erika", "ERIKA-PC").Clean("erika-pc.lan, Erika"));
        Assert.Equal("x", new Privacy("", "", "", "").Clean("x"));
    }

    /// <summary>
    /// Paths of all kinds put together at random, in options and in sentences: no folder on the way, no user and no computer is left, the last
    /// part and the words around stay. A line as long as a stack trace takes no time to speak of.
    /// </summary>
    [Fact]
    public void No_folder_on_the_way_is_left_of_any_path()
    {
        var random = new Random(486);
        string Pick(params string[] of) => of[random.Next(of.Length)];
        for (int i = 0; i < 5000; i++)
        {
            string slash = Pick(@"\", "/"), path = Pick("C:", "x:", @"\\werkbank", @"\\WERKBANK.fritz.box", @"\\?\D:", @"C:\Users", "/home", "/geheim");
            for (int n = random.Next(1, 5); n > 0; n--)
                path += slash + Pick("Geheim", "Geheim 2026", "Erika Muster", "Daten Erika Muster", "geheim's & (alt)", "Geheim, neu", "geheim.d", "ERIKA MUSTER-2", "-geheim", "geheim --x");
            path += slash + Pick("Ende", "Ende.dat");
            string text = Pick("Anfang ", "Anfang '", "Anfang \"", "Anfang=", "Anfang (") + path + Pick("", "'", "\"", ")", ":line 3", ": weg", " --scale 4");
            string clean = Around.Privacy.Clean(text);
            Assert.False(clean.Contains("geheim", StringComparison.OrdinalIgnoreCase) || clean.Contains("erika", StringComparison.OrdinalIgnoreCase)
                || clean.Contains("werkbank", StringComparison.OrdinalIgnoreCase), $"{text} -> {clean}");
            Assert.StartsWith("Anfang", clean);
            Assert.Contains("Ende", clean);
        }
        // two of them in quotes: the words between stay too
        for (int i = 0; i < 5000; i++)
        {
            string[] roots = ["C:", @"\\werkbank", @"C:\Users\Erika Muster", @"D:\Spiele\Traders", "/geheim"];
            string Any(string end)
            {
                string slash = Pick(@"\", "/"), path = Pick(roots);
                for (int n = random.Next(1, 4); n > 0; n--) path += slash + Pick("a", "a b", "a's & (b)", "Erika Muster", "a, b", "a.d");
                return path + slash + end;
            }
            string text = $"Anfang '{Any("Ende.dat")}'{Pick("", ".", ",")} at A.B(C d) {Pick("in ", "in '", "(")}{Any("Schluss.cs")}:line 3";
            string clean = Around.Privacy.Clean(text);
            Assert.False(clean.Contains("geheim", StringComparison.OrdinalIgnoreCase) || clean.Contains("erika", StringComparison.OrdinalIgnoreCase)
                || clean.Contains("werkbank", StringComparison.OrdinalIgnoreCase), $"{text} -> {clean}");
            Assert.True(System.Text.RegularExpressions.Regex.IsMatch(clean, @"^Anfang '.*Ende\.dat'[.,]? at A\.B\(C d\) (in |in '|\().*Schluss\.cs:line 3$"), $"{text} -> {clean}");
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (string part in new[] { "a ", "a/", @"C:\a ", @"C:\a\b in ", " / ", "a.", @"\", "at A.B(C d) in /x y/z.cs:line 5 ", @"C:\a' '", "a' '", @"C:\Users\Erika Muster\a in " })
            Around.Privacy.Clean(string.Concat(Enumerable.Repeat(part, 10_000 / part.Length)));
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
        output.WriteLine($"PROBE {watch.Elapsed.TotalMilliseconds:F0} ms");
    }

    [Fact]
    public void Folder_names_of_the_phases_are_plain()
    {
        for (int step = 1; step <= 30; step++) Assert.Matches("^[a-z-]+$", GameSnapshot.OfWeek(step).Slug);
        // a phase has one name, and a name belongs to one phase
        var phases = Enumerable.Range(1, 30).Select(GameSnapshot.OfWeek).ToList();
        Assert.Equal(phases.Select(p => p.Name).Distinct().Count(), phases.Select(p => p.Slug).Distinct().Count());
    }

    /// <summary>
    /// The first folder cannot be written (a file stands in its place), or the disk is full in the middle of a report: the second one takes
    /// it, and nothing half of the first stays.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Where_the_first_folder_fails_the_second_is_used(bool fullLater)
    {
        string first = Path.Combine(_folder, "a"), second = Path.Combine(_folder, "b");
        if (!fullLater) File.WriteAllText(first, "");
        int written = 0;
        using var h = NewHost((path, content) =>
        {
            if (path.StartsWith(first, StringComparison.Ordinal) && ++written > 4) throw new IOException("Kein Platz");
            File.WriteAllBytes(path, content);
        }, first, second);
        Save(h, "Text");
        Assert.Null(h.Control.Window!.Error);
        Assert.StartsWith(second, h.Control.Window.SavedTo);
        Assert.False(File.Exists(Path.Combine(h.Control.Window.SavedTo!, ReportStore.UnfinishedFile)));
        if (fullLater) Assert.Empty(Reports("a"));
    }

    /// <summary>
    /// No folder can be written: the window says so and keeps the text, saving again works once there is room. What cannot be cleared away
    /// is marked as unfinished. Counter-checks (local), red: no mark; the error thrown on; the window closed.
    /// </summary>
    [Fact]
    public void An_error_of_writing_keeps_the_text_and_marks_the_rest()
    {
        bool full = true;
        var marked = new List<bool>();
        using var h = NewHost((path, content) =>
        {
            if (!path.EndsWith(ReportStore.UnfinishedFile, StringComparison.Ordinal))
            {
                string top = Path.Combine(_folder, "fehlerberichte");
                marked.Add(File.Exists(Path.Combine(top, Path.GetRelativePath(top, path).Split(Path.DirectorySeparatorChar)[0], ReportStore.UnfinishedFile)));
            }
            if (full && path.EndsWith(".png", StringComparison.Ordinal)) throw new UnauthorizedAccessException("Zugriff verweigert");
            File.WriteAllBytes(path, content);
        });
        Save(h, "wichtiger Text");
        var window = h.Control.Window!;
        Assert.Null(window.SavedTo);
        Assert.Contains("Zugriff verweigert", window.Error);
        Assert.Equal("wichtiger Text", window.Field.Text);
        Assert.True(h.Loop.Held);
        Assert.Empty(Reports());
        Assert.Contains(h.Messages.Lines, l => l.Contains("Fehlerbericht nicht gespeichert"));
        full = false;
        h.Update();
        h.Update(Keys.RightControl, Keys.Enter);
        Assert.Null(window.Error);
        string folder = Assert.Single(Reports());
        Assert.Contains("wichtiger Text", Read(folder, "bericht.md"));
        Assert.All(marked, Assert.True);
        Assert.False(File.Exists(Path.Combine(folder, ReportStore.UnfinishedFile)));

        // an error nobody thought of does not take the game along either
        using var broken = NewHost((_, _) => throw new InvalidOperationException("kaputt"));
        Save(broken, "x");
        Assert.Equal("InvalidOperationException: kaputt", broken.Control.Window!.Error);
    }

    [Fact]
    public void The_program_knows_its_commit()
    {
        Assert.Matches("^([0-9a-f]{40}|unbekannt)$", HostArguments.CommitText);
    }
}
