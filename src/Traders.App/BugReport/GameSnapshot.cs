using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.App.BugReport;

/// <summary>
/// State of the game for a bug report (#486): a copy of the data segment and where the program stands. Taking it changes nothing.
/// </summary>
public sealed class GameSnapshot
{
    private readonly ProgramHost _program;

    private GameSnapshot(ProgramHost program)
    {
        _program = program;
        DataSegment = [.. program.Core.Bytes];
        RobotLoot = [.. Enumerable.Range(0, L.PlayerCount).Select(program.Core.RobotLoot)];
    }

    public static GameSnapshot Of(ProgramHost program) => new(program);

    /// <summary>The core's data segment.</summary>
    public byte[] DataSegment { get; }

    /// <summary>
    /// Money taken by each robot since the start of the last battle (32 bit, #541); the data segment holds only its low word, DS:4BDA.
    /// </summary>
    public int[] RobotLoot { get; }

    private Dgroup State => new([.. DataSegment]);

    public int Week => State.S16(L.Week);

    /// <summary>State of random(), DS:10D2/10D4.</summary>
    public uint Random => State.U32(L.RandomSeed);

    /// <summary>Step of the week loop (1–30, <see cref="WeekLoop"/>) that runs or starts next, null outside the week.</summary>
    public int? WeekStep => _program.Machine.WeekMachine?.NextStep;

    /// <summary>Step of main (1–10, <see cref="ProgramLoop"/>).</summary>
    public int ProgramStep => _program.Machine.NextStep;

    /// <summary>
    /// True in the main menu, and from the loop start of main on: after the end of a game main stands there for one frame before
    /// the menu (review of PR #530, B1).
    /// </summary>
    private bool InMenu => WeekStep is null && ProgramStep is >= ProgramLoop.LoopStart and <= ProgramLoop.MainMenu;

    /// <summary>
    /// True while the end screens of call 19 run, and for good once the program ended with the game (<c>--original-ende</c>). The core keeps
    /// <see cref="ProgramHost.GameOver"/> until the next end check, so it alone would carry over into the menu and the next game (#529).
    /// </summary>
    public bool GameOver => _program.GameOver
        && (WeekStep == WeekSteps.EndCall || _program.MenuReturn is null && _program.Machine.Status == ProgramStatus.Ended);

    /// <summary>Phase as the user knows it, and its short form for the folder's name.</summary>
    public (string Name, string Slug) Phase => _program.Machine.Status == ProgramStatus.Ended ? ("Programmende", "programmende")
        : WeekStep is { } step ? GameOver ? ("Endbild", "endbild") : OfWeek(step)
        : InMenu ? ("Hauptmenü", "hauptmenue")
        : ProgramStep < ProgramLoop.LoopStart ? ("Programmstart", "programmstart") : ("Neue Partie", "neue-partie");

    /// <summary>The phase a call of the week loop belongs to.</summary>
    public static (string Name, string Slug) OfWeek(int step) => step switch
    {
        <= 3 => ("Wochenbilanz", "wochenbilanz"),
        4 => ("Katastrophen", "katastrophen"),
        <= 8 => ("Anbau", "anbau"),
        <= 10 => ("Wochenereignisse", "ereignisse"),
        11 => ("Stationen", "stationen"),
        <= 16 => ("Ernte", "ernte"),
        <= 18 => ("Roboterphase", "roboter"),
        19 => ("Endprüfung", "endpruefung"),
        <= 23 => ("Handel", "handel"),
        24 => ("Zusatzphase", "zusatzphase"),
        <= 26 => ("Fat Mike", "fat-mike"),
        <= 29 => ("Einkauf", "einkauf"),
        _ => ("Wettbewerb", "wettbewerb"),
    };

    /// <summary>True while a game is on: in the week loop, or in the menu once one was started or loaded.</summary>
    public bool GameOn => WeekStep is not null || State.U8(ProgramLoop.GameRunning) == 1;

    /// <summary>Notice of a halted program, or null.</summary>
    public string? Halt => _program.Halt;

    /// <summary>True when W, A, S and D are the left keys (<see cref="Deviations.LeftHandKeys"/>).</summary>
    public bool LeftHand => _program.LeftHand is not null;

    /// <summary>One line per player.</summary>
    public IReadOnlyList<string> Players
    {
        get
        {
            var d = State;
            return [.. Enumerable.Range(0, L.PlayerCount).Select(p => string.Create(CultureInfo.InvariantCulture,
                $"Spieler {p + 1}: {(d.U8(L.IsComputer + p) == 1 ? "Computer" : "Mensch")}, Steuerung {Device(d.S8(L.ControlDevice + p), !LeftHand)}, Bargeld {d.S32(L.Cash + 4 * p)}"))];
        }
    }

    private static string Device(sbyte device, bool original) => device switch
    {
        KeyControls.LeftKeys => original ? "Tasten Q, A, Y, X, Leertaste" : "Tasten W, A, S, D, Leertaste",
        KeyControls.RightKeys => "Pfeiltasten",
        _ => $"keine (Art {device})", // computer players keep what the original gave them
    };

    /// <summary>
    /// SAVEGAME.DAT of the place, or null with the reason: the original saves in the menu only, and loading goes on at the start of the week. So
    /// it fits in the menu of a running game and up to the week report, before the first call that changes the week (call 4).
    /// </summary>
    public (byte[]? File, string Note) Save()
    {
        // on a copy: writing the file leaves the loop variables in the data segment, as in the original
        if (WeekStep is <= WeekSteps.ReportCall || InMenu && GameOn)
            return (SaveGame.Write(State), "`SAVEGAME.DAT` liegt bei und setzt am Anfang der Woche fort. Den Zufall enthält das Originalformat nicht (`zustand.json`, `random`).");
        return (null, GameOn
            ? "`SAVEGAME.DAT` an dieser Stelle nicht möglich: Das Originalformat setzt immer am Anfang einer Woche fort, hier ist die Woche schon verändert. Der ganze Zustand steht in `datensegment.bin`."
            : "`SAVEGAME.DAT` an dieser Stelle nicht möglich: Es läuft keine Partie. Der ganze Zustand steht in `datensegment.bin`.");
    }

    /// <summary>Where the program stands, for programs (docs/prozess/fehlerbericht-auswerten.md).</summary>
    public byte[] ToJson((long Frame, long Retrace, long Clocks) place, string version, string commit)
    {
        var stream = new MemoryStream();
        using (var j = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            j.WriteStartObject();
            j.WriteNumber("format", 1);
            j.WriteString("version", version);
            j.WriteString("commit", commit);
            j.WriteNumber("displayFrame", place.Frame);
            j.WriteNumber("retrace", place.Retrace);
            j.WriteNumber("hostClocks", place.Clocks);
            j.WriteBoolean("computingTime", _program.Time is not null);
            if (_program.Time is { } time)
            {
                j.WriteNumber("nextRetraceFrame", time.NextRetrace);
                j.WriteNumber("waitedFrames", time.WaitedFrames);
            }
            j.WriteString("programStatus", _program.Machine.Status.ToString());
            j.WriteNumber("programStep", ProgramStep);
            if (_program.Machine.WeekMachine is { } week)
            {
                j.WriteString("weekStatus", week.Status.ToString());
                j.WriteNumber("weekStep", week.NextStep);
                j.WriteString("weekCall", WeekLoop.Step(week.NextStep).ToString());
            }
            j.WriteNumber("week", Week);
            j.WriteString("random", $"{Random:X8}");
            j.WriteBoolean("gameOver", GameOver);
            j.WriteStartArray("robotLoot");
            foreach (int loot in RobotLoot) j.WriteNumberValue(loot);
            j.WriteEndArray();
            if (Halt is { } halt) j.WriteString("halt", halt);
            if (_program.Deviation is { } deviation) j.WriteString("deviation", deviation);
            j.WriteString("dataSegmentValue", $"{ProgramHost.DataSegmentValue:X4}");
            j.WriteNumber("dataSegmentLength", DataSegment.Length);
            j.WriteString("dataSegmentSha256", Convert.ToHexString(SHA256.HashData(DataSegment)));
            j.WriteEndObject();
        }
        return stream.ToArray();
    }
}
