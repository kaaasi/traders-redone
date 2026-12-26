using System.Globalization;
using System.Text;
using Traders.App.Timing;

namespace Traders.App.BugReport;

/// <summary>What the report says about the program and the computer (#486).</summary>
/// <param name="Version">Version of the program.</param>
/// <param name="Commit">Commit it was built from.</param>
/// <param name="Options">Start options.</param>
/// <param name="System">Operating system.</param>
/// <param name="Window">Size of the window's picture and the setting it is shown with.</param>
/// <param name="Sound">Sound device.</param>
/// <param name="Privacy">Takes names out of the options and messages.</param>
public sealed record ReportSurroundings(string Version, string Commit, string Options, string System, string Window, string Sound, Privacy Privacy);

/// <summary>A file of the report: its name with "/" for folders, a short description (null: not listed on its own), the content.</summary>
public sealed record ReportFile(string Name, string? Description, byte[] Content);

/// <summary>
/// A bug report of the held game (#486): everything that is known when F12 is pressed, taken by <see cref="Take"/>; <see cref="Files"/> makes the
/// files once the user's text is there. The sections of bericht.md are those of the issue form .github/ISSUE_TEMPLATE/testbefund-v09.md.
/// </summary>
public sealed class Report
{
    public const string TextFile = "bericht.md", PictureFile = "screenshot.png", SegmentFile = "datensegment.bin", FormatFile = "datensegment.txt",
        StateFile = "zustand.json", SaveFile = "SAVEGAME.DAT", KeyFile = "tasten.txt", SoundFile = "ton.txt", MessageFile = "meldungen.txt", PastFolder = "verlauf";

    private readonly ReportSurroundings _surroundings;
    private readonly DateTime _time;
    private readonly (long Frame, long Retrace, long Clocks) _place;
    private readonly IReadOnlyList<ReportPicture> _past;
    private readonly IReadOnlyList<KeyChange> _keys;
    private readonly IReadOnlyList<string> _sound, _messages;
    private readonly double _rate;

    private Report(HostLoop loop, ProgramHost? program, BugReportRecorder recorder, ReportSurroundings surroundings, DateTime time)
    {
        _surroundings = surroundings with { Options = surroundings.Privacy.Clean(surroundings.Options), Sound = surroundings.Privacy.Clean(surroundings.Sound) };
        _time = time;
        _place = loop.Place;
        Picture = recorder.Shown(_place);
        // copies of what the recorder uses again
        _past = [.. recorder.Pictures];
        _keys = recorder.Keys(_place.Clocks);
        _sound = [.. recorder.SoundLines.Select(surroundings.Privacy.Clean)];
        _messages = [.. recorder.Messages.Lines.Select(surroundings.Privacy.Clean)];
        _rate = recorder.UpdatesPerSecond;
        Game = program is null ? null : GameSnapshot.Of(program);
    }

    /// <summary>
    /// The report of the game as it is held now. Its pictures of the past are the recorder's own, so the files are to be made before the game
    /// goes on.
    /// </summary>
    public static Report Take(HostLoop loop, ProgramHost? program, BugReportRecorder recorder, ReportSurroundings surroundings, DateTime time) =>
        new(loop, program, recorder, surroundings, time);

    /// <summary>The picture on the screen.</summary>
    public ReportPicture Picture { get; }

    /// <summary>The game, null without the original files.</summary>
    public GameSnapshot? Game { get; }

    /// <summary>"Woche 5, Handel" or the phase alone outside a week.</summary>
    public string Place => Game is null ? "ohne Originaldateien" : Game.WeekStep is null ? Game.Phase.Name : $"Woche {Game.Week}, {Game.Phase.Name}";

    /// <summary>Name of the report's ZIP file and of the folder in it: only characters every file system takes.</summary>
    public string FolderName => string.Create(CultureInfo.InvariantCulture, $"{_time:yyyy-MM-dd_HH-mm-ss}_")
        + (Game is null ? "ohne-originaldateien" : Game.WeekStep is null ? Game.Phase.Slug : string.Create(CultureInfo.InvariantCulture, $"woche-{Game.Week}-{Game.Phase.Slug}"));

    /// <summary>The files, bericht.md first. <paramref name="text"/>: what the user wrote, may be empty.</summary>
    public IReadOnlyList<ReportFile> Files(string text)
    {
        var files = new List<ReportFile> { new(PictureFile, "Bild im Moment des Tastendrucks, 320 × 200, unverändert", Picture.ToPng()) };
        if (Game is { } game)
        {
            files.Add(new(StateFile, "Stelle im Programm: Bildnummern, Schritt der Woche, Zufall, Prüfsumme des Datensegments", game.ToJson(_place, _surroundings.Version, _surroundings.Commit)));
            files.Add(new(SegmentFile, "vollständiges Datensegment des Spiels, samt Zufall `DS:10D2/10D4`", game.DataSegment));
            files.Add(new(FormatFile, "Beschreibung des Formats von `datensegment.bin`", Utf8(Format(game))));
            if (game.Save().File is { } save) files.Add(new(SaveFile, "Spielstand im Originalformat", save));
        }
        files.Add(new(KeyFile, "Tasten der letzten Minuten mit Bildnummern", Utf8(Keys())));
        files.Add(new(SoundFile, "Ton-Log der letzten Minuten", Utf8(Lines(_sound, "Keine Einträge."))));
        files.Add(new(MessageFile, "letzte Meldungen und Ausnahmen des Programms", Utf8(Lines(_messages, "Keine Meldungen."))));
        for (int i = 0; i < _past.Count; i++)
        {
            var at = _past[i].At;
            long before = (_place.Clocks - at.Clocks) * 1000 / HostClock.PitHz;
            files.Add(new(string.Create(CultureInfo.InvariantCulture, $"{PastFolder}/{i + 1:00}_vor-{before:00000}ms_bild-{at.Frame}.png"), null, _past[i].ToPng()));
        }
        files.Insert(0, new(TextFile, null, Utf8(Markdown(text, files))));
        return files;
    }

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    private static string Lines(IReadOnlyList<string> lines, string none) => lines.Count == 0 ? none + "\n" : string.Join("\n", lines) + "\n";

    private string Markdown(string text, IReadOnlyList<ReportFile> files)
    {
        var c = CultureInfo.InvariantCulture;
        var b = new StringBuilder();
        void Line(string line = "") => b.Append(line).Append('\n');
        Line($"# Testbefund v0.9: {Place}");
        Line();
        Line("> Enthält Bilder und Daten des Originalspiels: nicht öffentlich hochladen.");
        Line();
        Line($"- **Version:** Traders Redone {_surroundings.Version}, Commit {Code(_surroundings.Commit)}");
        Line($"- **Betriebssystem:** {_surroundings.System}");
        Line($"- **Optionen beim Start:** {(_surroundings.Options.Length == 0 ? "keine" : Code(_surroundings.Options))}");
        Line(string.Create(c, $"- **Anzeige:** {_surroundings.Window}, {_rate:F1} Bilder je Sekunde"));
        Line($"- **Tongerät:** {_surroundings.Sound}");
        Line(string.Create(c, $"- **Gemeldet am:** {_time:dd.MM.yyyy HH:mm:ss}"));
        Line();
        Line("## Woche und Phase");
        Line();
        Line(string.Create(c, $"- {Place}{(Game?.WeekStep is null ? "" : " (Wochenzähler `DS:4B9A`, die erste Woche ist 0)")}"));
        if (Game is { } game)
        {
            if (game.Halt is { } halt) Line($"- Das Programm ist angehalten: {Code(halt)}");
            Line(string.Create(c, $"- Bild {_place.Frame}, Strahlrücklauf {_place.Retrace}, Zufall `{game.Random:X8}`"));
            if (game.GameOn)
                foreach (string player in game.Players) Line($"- {player}");
        }
        Line();
        Line("## Schritte bis zum Fehler");
        Line();
        Line($"Tasten der letzten Minuten in `{KeyFile}`, Bilder der letzten {_past.Count * (double)BugReportRecorder.PictureClocks / HostClock.PitHz:F0} Sekunden in `{PastFolder}/`."
            + " Sonst im Text unter „Tatsächlich“.");
        Line();
        Line("## Erwartet (nach dem Original)");
        Line();
        Line("Im Text unter „Tatsächlich“, soweit genannt.");
        Line();
        Line("## Tatsächlich");
        Line();
        if (text.Trim().Length == 0) Line("(kein Text eingegeben)");
        else
        {
            string fence = Fence(text, 3);
            Line(fence + "text");
            Line(text);
            Line(fence);
        }
        Line();
        Line($"![Bild im Moment des Tastendrucks]({PictureFile})");
        Line();
        Line("## Spielstand");
        Line();
        Line(Game?.Save().Note ?? "Kein Spielzustand: Das Programm läuft ohne Originaldateien.");
        Line();
        Line("## Dateien");
        Line();
        foreach (var file in files)
            if (file.Description is not null) Line($"- `{file.Name}`: {file.Description}");
        if (_past.Count > 0) Line($"- `{PastFolder}/`: {_past.Count} Bilder vor dem Tastendruck, vier je Sekunde; Dateiname mit Abstand in Millisekunden und Bildnummer");
        return b.ToString();
    }

    /// <summary>As many backticks as no run in <paramref name="text"/> has, at least <paramref name="least"/>.</summary>
    internal static string Fence(string text, int least)
    {
        int longest = 0, run = 0;
        foreach (char ch in text) longest = Math.Max(longest, run = ch == '`' ? run + 1 : 0);
        return new string('`', Math.Max(least, longest + 1));
    }

    private static string Code(string text)
    {
        string fence = Fence(text, 1), gap = fence.Length > 1 ? " " : "";
        return fence + gap + text.ReplaceLineEndings(" ") + gap + fence;
    }

    private string Keys()
    {
        var b = new StringBuilder("# Tasten, die das Spiel bekommen hat: Sekunden vor dem Bericht, Bild, Strahlrücklauf, Scancode (hex), gedrückt/losgelassen\n");
        // the codes are those of the places, so a game played again from this file gets the same keys (LeftHandKeys translates them there too)
        if (Game is { LeftHand: true })
            b.Append("# Scancodes nach Tastenplatz. Linke Tasten im Spiel: 11 (W) hoch, 1F (S) runter, 1E (A) links, 20 (D) rechts, 39 (Leertaste) Feuer; der Kern liest dafür 10, 1E, 2C, 2D (#501).\n");
        foreach (var k in _keys)
            b.Append(CultureInfo.InvariantCulture, $"{(k.Clocks - _place.Clocks) / (double)HostClock.PitHz,9:F3} s  Bild {k.Frame,8}  Rücklauf {k.Retrace,8}  {k.Scancode:X2}  {(k.Down ? "gedrückt" : "losgelassen")}\n");
        if (_keys.Count == 0) b.Append("Keine Tasten.\n");
        return b.ToString();
    }

    private static string Format(GameSnapshot game) => string.Create(CultureInfo.InvariantCulture, $"""
        datensegment.bin: Datensegment (DGROUP) von T.EXE, wie es der Kern der Portierung führt
        =====================================================================================

        - {game.DataSegment.Length} Bytes ohne Kopf; das Byte an Stelle n der Datei ist DS:n. Mehrbytewerte liegen mit dem niederwertigen Byte vorn.
        - Belegung: docs/analyse/DATENLAYOUT.md und src/Traders.Core/State/DgroupLayout.cs im Code-Repo.
        - Beispiele: DS:4B9A Woche (Wort), DS:10D2/10D4 Zufall (Doppelwort), DS:3CD2 Bargeld (vier Doppelworte), DS:3D47 Tasten (128 Bytes).
        - Fernzeiger ins Datensegment tragen das Segment {ProgramHost.DataSegmentValue:X4} (T.EXE ab Segment 0 geladen); Zeiger in den Heap sind feste Werte der Portierung.
        - Nicht enthalten: Bildspeicher, Textpuffer und der innere Stand einer laufenden Phase. zustand.json nennt den laufenden Schritt der Wochenschleife.
        - Auswerten: docs/prozess/fehlerbericht-auswerten.md im Code-Repo.

        """).ReplaceLineEndings("\n");
}
