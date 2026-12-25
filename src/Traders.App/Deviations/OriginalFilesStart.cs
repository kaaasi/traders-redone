using Traders.App.BugReport;
using Traders.App.Rendering;
using Traders.App.Startup;
using Traders.Vga;

namespace Traders.App.Deviations;

/// <summary>
/// Start with the original files wherever they are (#503): makes the program from the folder found, and as long as there is none says so in the window –
/// what is missing, where it was looked for, what to do – and takes a folder dropped on it. The folder a program runs from is remembered.
/// </summary>
/// <param name="search">Result of the search (<see cref="OriginalFiles.Find"/>).</param>
/// <param name="create">Makes the program from a folder; an exception means that the files cannot be used.</param>
/// <param name="remembered">Keeps the folder for the next start.</param>
/// <param name="programFolder">Folder of the program, named as the place to copy the files to.</param>
// [APPROX] bewusste Erweiterung, Nutzer 25.12.2026 (#503): the original is started in its own folder and has nothing like this.
public sealed class OriginalFilesStart(FolderSearch search, Func<string, ProgramHost> create, RememberedFolder remembered, string programFolder)
{
    private static readonly uint Back = Canvas.Rgb(24, 28, 40), Ink = Canvas.Rgb(235, 235, 235), Quiet = Canvas.Rgb(165, 175, 200), Title = Canvas.Rgb(255, 214, 110),
        Warning = Canvas.Rgb(255, 130, 110);

    /// <summary>The folder looked at last that is not good enough: one dropped, else the best of the search.</summary>
    private OriginalFolder? _incomplete = search.Places.Select(p => p.Found).OfType<OriginalFolder>().OrderBy(f => f.Missing.Count).FirstOrDefault();

    /// <summary>A path dropped with no original files in or below it.</summary>
    private string? _nothingIn;

    /// <summary>A complete folder whose files cannot be used, and why.</summary>
    private (string Folder, string Reason)? _unusable;

    /// <summary>The program from the folder the search found, null if there is none or its files cannot be used.</summary>
    public ProgramHost? Begin() => search.Folder is { } folder ? Start(folder) : null;

    /// <summary>The program from what was dropped on the window: the folder, one above it or a file in it. Null: <see cref="Draw"/> says why.</summary>
    public ProgramHost? Drop(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0) return null;
        var found = paths.Select(OriginalFiles.Near).OfType<OriginalFolder>().OrderBy(f => f.Missing.Count).FirstOrDefault();
        (_incomplete, _nothingIn, _unusable) = (found, found is null ? paths[0] : null, null);
        return found is { Complete: true } ? Start(found) : null;
    }

    private ProgramHost? Start(OriginalFolder folder)
    {
        try
        {
            var program = create(folder.Path);
            _started = folder.Path;
            return program;
        }
        catch (Exception e) // a damaged file may fail anywhere in the readers; the user is to see it, not a program that vanishes
        {
            _started = folder.Path;
            Fail(e);
            return null;
        }
    }

    private string? _started;

    /// <summary>The program runs: its folder is remembered.</summary>
    public void Runs() => remembered.Save(_started!);

    /// <summary>The program made last cannot run with its files (the music's are read in the background).</summary>
    public void Fail(Exception e) => _unusable = (_started!, $"{e.GetType().Name}: {e.Message}");

    /// <summary>How much is said: everything, no places, only what has to be done.</summary>
    private enum Detail { All, Less, Least }

    private const string Heading = "Originaldateien fehlen", Drag = "Den Ordner mit T.EXE auf dieses Fenster ziehen.";

    private List<(uint Colour, string Text)> Text(Detail detail, bool paths)
    {
        var text = new List<(uint, string)> { (Title, _unusable is null ? Heading : "Originaldateien nicht lesbar") };
        string In(string path) => paths ? $"In {path}" : "Im Ordner";
        if (detail == Detail.Least)
        {
            text.Add((Ink, Drag));
            return text;
        }
        text.Add((Ink, "Traders Redone braucht die Dateien der DOS-Fassung von Traders. Sie sind nicht enthalten."));
        if (_unusable is { } bad) text.Add((Warning, paths ? $"Die Dateien in {bad.Folder} lassen sich nicht lesen. {bad.Reason}" : "Die Dateien sind vollständig, lassen sich aber nicht lesen."));
        else if (_incomplete is { } folder) text.Add((Warning, $"{In(folder.Path)} {(folder.Missing.Count == 1 ? "fehlt" : "fehlen")}: {string.Join(", ", folder.Missing)}"));
        else
        {
            if (_nothingIn is not null) text.Add((Warning, $"{In(_nothingIn)} liegt keine der Dateien, auch nicht in den Ordnern darunter."));
            text.Add((_nothingIn is null ? Warning : Ink, $"Es fehlen: {string.Join(", ", OriginalFiles.Needed)}; für die Musik {string.Join(", ", OriginalFiles.Music)}"));
        }
        if (detail == Detail.All && paths)
        {
            text.Add((Quiet, "Gesucht wurde:\n" + string.Join("\n", search.Places.Select(p => $"- {p.What}: {p.Path}{(p.Found is null ? "" : p.Found.Complete ? " (nicht lesbar)" : " (unvollständig)")}"))));
        }
        text.Add((Title, $"{Drag} Das Spiel startet sofort und merkt sich den Ordner."));
        if (detail == Detail.All) text.Add((Ink, paths ? $"Oder die Dateien nach {Path.Combine(programFolder, "gamedata", "dos")} kopieren und das Programm neu starten."
            : "Oder die Dateien nach gamedata/dos beim Programm kopieren und das Programm neu starten."));
        return text;
    }

    /// <summary>
    /// The message for a host window of this size: as large as it fits, with as much of it as fits, never smaller than the font's own pixels. The window shows it
    /// <paramref name="scale"/> times larger.
    /// </summary>
    public Canvas Draw(int width, int height, out int scale)
    {
        foreach (var detail in Enum.GetValues<Detail>())
        {
            var text = Text(detail, paths: true);
            for (scale = ReportWindow.Scale(width, height); scale >= 1; scale--)
                if (TryDraw(text, width, height, scale, cut: false) is { } canvas) return canvas;
        }
        scale = 1;
        return TryDraw(Text(Detail.Least, paths: true), width, height, 1, cut: true)!;
    }

    private static Canvas? TryDraw(List<(uint Colour, string Text)> text, int width, int height, int scale, bool cut)
    {
        int w = Math.Max(1, (width + scale - 1) / scale), h = Math.Max(1, (height + scale - 1) / scale);
        int margin = Math.Clamp(Math.Min(w, h) / 20, 1, 12), columns = Math.Max(1, (w - 2 * margin) / PixelFont.CellWidth), gap = Math.Min(margin, 5);
        var blocks = text.Select(t => (t.Colour, Lines: t.Text.Split('\n').SelectMany(line => ReportWindow.Wrap(line, columns)).ToList())).ToList();
        int high = blocks.Sum(b => b.Lines.Count) * PixelFont.CellHeight + (blocks.Count - 1) * gap;
        if (!cut && high > h - 2 * margin) return null;
        var canvas = new Canvas(w, h);
        canvas.Fill(0, 0, w, h, Back);
        int y = Math.Max(margin, (h - high) / 2);
        foreach (var (colour, lines) in blocks)
        {
            foreach (string line in lines)
            {
                canvas.Text(margin, y, line, colour);
                y += PixelFont.CellHeight;
            }
            y += gap;
        }
        return canvas;
    }

    /// <summary>
    /// The message as a picture of the game's size for the bug report, without any path: the report must not tell where the files are.
    /// </summary>
    public ShownPicture Picture()
    {
        var text = Text(Detail.All, paths: false);
        var canvas = TryDraw(text, FramePresenter.Width, FramePresenter.Height, 1, cut: true)!;
        var vram = new ModeXMemory();
        var dac = new byte[768];
        var colours = new List<uint>();
        for (int i = 0; i < canvas.Pixels.Length; i++)
        {
            int index = colours.IndexOf(canvas.Pixels[i]);
            if (index < 0)
            {
                index = colours.Count;
                colours.Add(canvas.Pixels[i]);
                for (int c = 0; c < 3; c++) dac[3 * index + c] = (byte)(canvas.Pixels[i] >> 8 * c + 2 & 0x3F);
            }
            int x = i % FramePresenter.Width, y = i / FramePresenter.Width;
            vram.Planes[x & 3][y * ModeXMemory.BytesPerRow + (x >> 2)] = (byte)index;
        }
        return new ShownPicture(vram, 0, dac);
    }
}
