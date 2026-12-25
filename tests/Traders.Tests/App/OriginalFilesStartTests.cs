using System.Text;
using Traders.App;
using Traders.App.BugReport;
using Traders.App.Deviations;
using Traders.App.Rendering;
using Traders.App.Startup;
using Traders.Core;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// Start without the original files (#503): where they are looked for, what the window says, a folder dropped on it, the folder remembered. The files are
/// empty ones of the right names but where a program is made. The window itself – MonoGame's FileDrop with a real drag and drop (XDND) –
/// was tried under Xvfb (docs/ARCHITEKTUR.md, "Start ohne Originaldateien").
/// </summary>
public sealed class OriginalFilesStartTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("traders-start-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Folder(string name, IEnumerable<string>? files = null)
    {
        string folder = Path.Combine([_root, .. name.Split('/')]);
        Directory.CreateDirectory(folder);
        foreach (string file in files ?? []) File.WriteAllBytes(Path.Combine(folder, file), []);
        return folder;
    }

    private static IEnumerable<string> All => OriginalFiles.Needed;
    private static IEnumerable<string> Without(params string[] names) => All.Except(names);

    private RememberedFolder Memory => new(Path.Combine(_root, "einstellungen", "TradersRedone", RememberedFolder.FileName));

    /// <summary>The window with nothing found, making no program: what was asked for is in <paramref name="made"/>.</summary>
    private OriginalFilesStart Start(FolderSearch search, List<string>? made = null, Exception? error = null, RememberedFolder? memory = null) =>
        new(search, folder =>
        {
            made?.Add(folder);
            throw error ?? new InvalidDataException("nur Test");
        }, memory ?? new RememberedFolder(null), Path.Combine(_root, "programm"));

    private FolderSearch Nothing => OriginalFiles.Find(null, Folder("programm"), Folder("arbeit"), null);

    /// <summary>
    /// Order: given, at the program and above, at the working folder and above, remembered. An incomplete folder does not stop the search, and a given one
    /// is the only one looked at. Counter-checks, red: another order, the first folder with T.EXE taken, the search going on behind a given folder.
    /// </summary>
    [Fact]
    public void The_places_are_searched_in_their_order()
    {
        string program = Folder("p/programm"), work = Folder("w/arbeit"), last = Folder("zuletzt", All), given = Folder("angabe", All);
        FolderSearch Find(string? g = null, string? r = null) => OriginalFiles.Find(g, program, work, r);
        Assert.Equal(last, Find(r: last).Folder!.Path);
        Assert.Equal(3, Find(r: last).Places.Count);
        string atWork = Folder("w/gamedata/dos", All);
        Assert.Equal(atWork, Find(r: last).Folder!.Path);
        string atProgram = Folder("p/programm/gamedata/dos", Without("V-MENU.PP"));
        var search = Find(r: last);
        Assert.Equal(atWork, search.Folder!.Path);
        Assert.Equal(["V-MENU.PP"], search.Places[0].Found!.Missing);
        File.WriteAllBytes(Path.Combine(atProgram, "V-MENU.PP"), []);
        Assert.Equal(atProgram, Find(r: last).Folder!.Path);
        Assert.Equal(given, Find(given, last).Folder!.Path);
        Assert.Equal(given, Find(Folder("angabe") + Path.DirectorySeparatorChar, last).Folder!.Path);

        foreach (string wrong in new[] { Path.Combine(_root, "gibtesnicht"), "", "--vertippt", "a\0b", Folder("leer") })
        {
            var none = Find(wrong, last);
            Assert.Null(none.Folder);
            Assert.Single(none.Places);
        }
        Assert.Null(OriginalFiles.Find(null, Folder("leer"), Folder("leer"), Path.Combine(_root, "weg")).Folder);
    }

    /// <summary>
    /// What may be dropped: the folder, one above it, a file in it; the complete one of several; not a folder too far down. Counter-checks, red: only the folder itself
    /// taken, the first instead of the best.
    /// </summary>
    [Fact]
    public void The_folder_one_above_it_or_a_file_in_it_may_be_dropped()
    {
        string dos = Folder("Spiele/Traders ä/gamedata/dos", All);
        foreach (string path in new[] { dos, Folder("Spiele/Traders ä/gamedata"), Folder("Spiele/Traders ä"), Folder("Spiele"), Path.Combine(dos, "V-MENU.PP") })
            Assert.Equal(dos, OriginalFiles.Near(path)!.Path);
        Assert.Null(OriginalFiles.Near(_root)); // four levels
        Folder("Spiele/Alt", ["T.EXE"]);
        Assert.Equal(dos, OriginalFiles.Near(Folder("Spiele"))!.Path);
        File.Delete(Path.Combine(dos, "FONTS.PP"));
        Assert.Equal((dos, "FONTS.PP"), (OriginalFiles.Near(Folder("Spiele"))!.Path, OriginalFiles.Near(Folder("Spiele"))!.Missing.Single()));
        // without T.EXE it still is the folder, and T.EXE is what is missing
        Assert.Equal(["T.EXE"], OriginalFiles.Near(Folder("ohne", Without("T.EXE")))!.Missing);
        Assert.Null(OriginalFiles.Near(Folder("leer")));
        Assert.Null(OriginalFiles.Near(Path.Combine(_root, "gibtesnicht")));
        Assert.Null(OriginalFiles.Near("a\0b"));
    }

    private static string Shown(OriginalFilesStart start, int width = 1920, int height = 1080)
    {
        var canvas = start.Draw(width, height, out int scale);
        Assert.True(canvas.Width * scale >= width && canvas.Height * scale >= height);
        return CanvasText.Read(canvas);
    }

    /// <summary>
    /// The message names what is missing, where it was looked for and what to do; after a drop what is wrong with the folder dropped. Counter-checks, red: the
    /// missing files left out, the places left out.
    /// </summary>
    [Fact]
    public void The_message_says_what_is_missing_where_and_what_to_do()
    {
        var search = Nothing;
        var start = Start(search);
        Assert.Null(start.Begin());
        string text = Shown(start);
        output.WriteLine(text);
        string flat = text.Replace("\n", "").Replace(" ", "");
        foreach (string file in OriginalFiles.Needed.Concat(OriginalFiles.Music)) Assert.Contains(file, flat);
        foreach (var place in search.Places) Assert.Contains(place.Path.Replace(" ", ""), flat);
        Assert.Contains("aufdiesesFensterziehen", flat);
        Assert.Contains(Path.Combine(_root, "programm", "gamedata", "dos"), flat);

        string dos = Folder("halb", Without("V-MENU.PP", "MASKS.PP"));
        Assert.Null(start.Drop([dos]));
        flat = Shown(start).Replace("\n", "").Replace(" ", "");
        Assert.Contains($"In{dos}fehlen:MASKS.PP,V-MENU.PP", flat);
        Assert.DoesNotContain("V-ENDE.PP", flat);

        Assert.Null(start.Drop([Folder("leer")]));
        Assert.Contains($"In{Folder("leer")}liegtkeinederDateien", Shown(start).Replace("\n", "").Replace(" ", ""));

        // incomplete at the start already
        Assert.Contains("fehlt:T.EXE", Shown(Start(OriginalFiles.Find(Folder("ohne", Without("T.EXE")), _root, _root, null))).Replace("\n", "").Replace(" ", ""));
    }

    /// <summary>
    /// Readable in a window of any size: every character has a glyph, no line is cut off, the window never shows less than what to do down to a sixth of the game's own
    /// size, and the text grows with the window. Counter-checks, red: one fixed scale, one fixed length of the message.
    /// </summary>
    [Fact]
    public void The_message_fits_every_window()
    {
        var starts = new[] { Start(Nothing), Start(OriginalFiles.Find(Folder("x/" + string.Join("/", Enumerable.Repeat("langer-ordnername-ohne-ende", 7)), Without("T.EXE", "FONTS.PP")), _root, _root, null)) };
        foreach (var start in starts)
        {
            int before = 0;
            foreach (var (width, height) in new[] { (160, 90), (320, 200), (400, 250), (640, 400), (960, 600), (960, 720), (1280, 800), (1920, 1080), (2560, 1600), (3840, 2160), (300, 1200), (1600, 220) })
            {
                var canvas = start.Draw(width, height, out int scale);
                string text = CanvasText.Read(canvas);
                Assert.DoesNotContain('\uFFFD', text);
                Assert.Contains("aufdiesesFensterziehen", text.Replace("\n", "").Replace(" ", "").Replace("-", ""));
                // the edge stays free: nothing runs out of the window
                for (int x = 0; x < canvas.Width; x++) Assert.True(canvas.Pixels[x] == canvas.Pixels[0] && canvas.Pixels[^(x + 1)] == canvas.Pixels[0], $"{width} × {height}");
                for (int y = 0; y < canvas.Height; y++) Assert.Equal(canvas.Pixels[0], canvas.Pixels[y * canvas.Width]);
                if (width / 16 == height / 10)
                {
                    Assert.True(scale >= before);
                    before = scale;
                }
                output.WriteLine($"{width} × {height}: scale {scale}, {text.Count(c => c == '\n')} lines");
            }
            Assert.True(before >= 4);
        }
        foreach (var (width, height) in new[] { (1, 1), (7, 3), (60, 20), (5000, 1) }) starts[0].Draw(width, height, out _);
    }

    /// <summary>
    /// Files that are there but cannot be used are said to be so, at the start, after a drop, and when only the music's tables find out; nothing is
    /// remembered then. Counter-check, red: remembered before the program runs.
    /// </summary>
    [Fact]
    public void Files_that_cannot_be_used_do_not_end_the_program()
    {
        string dos = Folder("kaputt", All);
        var made = new List<string>();
        var memory = Memory;
        var start = Start(OriginalFiles.Find(dos, _root, _root, null), made, new InvalidDataException("Kopf fehlt"), memory);
        Assert.Null(start.Begin());
        Assert.Null(start.Drop([dos]));
        Assert.Equal([dos, dos], made);
        string flat = Shown(start).Replace("\n", "").Replace(" ", "");
        Assert.Contains("Originaldateiennichtlesbar", flat);
        Assert.Contains("Kopffehlt", flat);
        Assert.DoesNotContain("unvollständig", flat);
        Assert.Null(memory.Load());
        start.Drop([Folder("leer")]);
        Assert.DoesNotContain("Kopffehlt", Shown(start).Replace("\n", "").Replace(" ", ""));
    }

    /// <summary>
    /// The folder remembered: kept over a start, changed by the next one, umlauts and spaces included. A settings file that is damaged, too long, a folder,
    /// in a folder that cannot be made, or missing is no folder and no error. Counter-check, red: any of the catches left out.
    /// </summary>
    [Fact]
    public void The_folder_is_remembered_and_a_bad_settings_file_does_no_harm()
    {
        string folder = Path.Combine(_root, "einstellungen", "TradersRedone"), file = Path.Combine(folder, RememberedFolder.FileName), dos = Folder("Über Spiele/DOS", All);
        Assert.Null(Memory.Load());
        Memory.Save(dos);
        Assert.Equal(dos, Memory.Load());
        Assert.Equal([RememberedFolder.FileName], Directory.GetFiles(folder).Select(Path.GetFileName));
        Memory.Save(_root);
        Assert.Equal(_root, Memory.Load());

        foreach (byte[] damaged in new[] { [], "\n\n"u8.ToArray(), [0xFF, 0xFE, 0x00, 0x41], new byte[100], "nicht/voll"u8.ToArray(), Encoding.UTF8.GetBytes(Path.GetPathRoot(_root) + new string('x', 100_000)), Encoding.UTF8.GetBytes("/a\n/b\n") })
        {
            File.WriteAllBytes(file, damaged);
            Assert.Null(Memory.Load());
        }
        Memory.Save(dos); // a damaged one is written anew
        Assert.Equal(dos, Memory.Load());

        File.Delete(file);
        Directory.CreateDirectory(file);
        File.WriteAllText(Path.Combine(file, "x"), "");
        Memory.Save(dos);
        Assert.Null(Memory.Load());
        var blocked = new RememberedFolder(Path.Combine(dos, "T.EXE", "TradersRedone", RememberedFolder.FileName)); // below a file
        blocked.Save(dos);
        Assert.Null(blocked.Load());
        new RememberedFolder(null).Save(dos);
        Assert.Null(new RememberedFolder(null).Load());
        // gone since: the message, not a start
        Assert.Null(OriginalFiles.Find(null, Folder("leer"), Folder("leer"), Path.Combine(_root, "weg", "DOS")).Folder);
    }

    /// <summary>
    /// The real files dropped by the folder above them: the program is there and plays, and only once it runs its folder is remembered.
    /// </summary>
    [GameDataFact]
    public void A_dropped_folder_starts_the_program()
    {
        var memory = Memory;
        var start = new OriginalFilesStart(Nothing, folder => HostArguments.Parse([]).CreateProgram(folder, new RecordedClock([1])), memory, _root);
        Assert.Null(start.Begin());
        var program = start.Drop([Path.GetDirectoryName(TestGameData.DosDir)!]);
        Assert.NotNull(program);
        program.Frame(20, []);
        Assert.Null(memory.Load());
        start.Runs();
        Assert.NotNull(memory.Load());
        Assert.True(OriginalFiles.Find(null, Folder("leer"), Folder("leer"), memory.Load()).Folder!.Complete);
    }

    /// <summary>The picture of a bug report on the message has the text without any path. Counter-check, red: the window's own text in the report.</summary>
    [Fact]
    public void The_report_picture_has_no_path()
    {
        string secret = Folder("geheim", Without("T.EXE"));
        var start = Start(OriginalFiles.Find(null, Folder("programm"), Folder("arbeit"), secret));
        Assert.Contains("geheim", Shown(start).Replace("\n", ""));
        var shown = start.Picture();
        var pixels = new uint[FramePresenter.Width * FramePresenter.Height];
        FramePresenter.Present(shown.Vram, shown.DisplayStart, shown.Dac, pixels);
        var canvas = new Canvas(FramePresenter.Width, FramePresenter.Height);
        pixels.CopyTo(canvas.Pixels, 0);
        string text = CanvasText.Read(canvas);
        output.WriteLine(text);
        Assert.Contains("fehlt: T.EXE", text.Replace("\n", " "));
        foreach (string part in _root.Split('/', '\\').Append("geheim").Where(p => p.Length > 3)) Assert.DoesNotContain(part, text.Replace("\n", ""));
    }
}

/// <summary>Reads text back from a <see cref="Canvas"/> with the message's plain background: lines of <see cref="PixelFont"/> cells from one left edge.</summary>
internal static class CanvasText
{
    public static string Read(Canvas canvas)
    {
        uint back = canvas.Pixels[0];
        bool Ink(int x, int y) => x < canvas.Width && y < canvas.Height && canvas.Pixels[y * canvas.Width + x] != back;
        var glyphs = Enumerable.Range(0x21, 0x2030).Select(c => (char)c).Where(PixelFont.Has).DistinctBy(c => Convert.ToHexString(PixelFont.Rows(c)))
            .ToDictionary(c => Convert.ToHexString(PixelFont.Rows(c)));
        int margin = Math.Clamp(Math.Min(canvas.Width, canvas.Height) / 20, 1, 12);
        var text = new StringBuilder();
        string Cell(int x, int y)
        {
            var rows = new byte[PixelFont.GlyphHeight];
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < PixelFont.GlyphWidth; c++)
                    if (Ink(x + c, y + r)) rows[r] |= (byte)(0x10 >> c);
            return Convert.ToHexString(rows);
        }
        string empty = Convert.ToHexString(new byte[PixelFont.GlyphHeight]);
        for (int y = margin; y + PixelFont.GlyphHeight <= canvas.Height;)
        {
            // a line starts where all of its cells are glyphs
            var cells = Enumerable.Range(0, (canvas.Width - margin) / PixelFont.CellWidth).Select(i => Cell(margin + i * PixelFont.CellWidth, y)).ToList();
            if (cells.Any(c => c != empty) && cells.All(c => c == empty || glyphs.ContainsKey(c)))
            {
                text.Append(string.Concat(cells.Select(c => c == empty ? ' ' : glyphs[c])).TrimEnd()).Append('\n');
                y += PixelFont.CellHeight;
            }
            else y++;
        }
        return text.ToString();
    }
}
