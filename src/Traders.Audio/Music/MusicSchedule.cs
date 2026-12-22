using Traders.Assets;

namespace Traders.Audio.Music;

/// <summary>
/// The music driver as the game's thread needs it (#475): takes the same int 64h calls and timer calls as
/// <see cref="FxMusicDriver"/> and answers the playback state (function 12h), whether the timer handler is hooked, and per tick the
/// instructions and the end of the piece – from tables recorded beforehand (<see cref="MusicTimetable"/>). It makes no notes.
/// What a piece takes over from the one before is kept here: the sub-tick (function 01h does not reset it, FXDRIVER.md §4) and
/// the notes of the voices.
/// </summary>
public sealed class MusicSchedule
{
    /// <summary>A piece as 218B:0094 starts it: module, repeat (18h) and fade step (1Bh).</summary>
    public readonly record struct Piece(string File, bool Repeat, int FadeStep);

    /// <summary>The calls of 218B:0094 in the game: intro (0, 0), menu (1, 2), end (2, 3).</summary>
    // callers and arguments: docs/routines/218B_21A7_ton.md, docs/analyse/FXDRIVER.md §6
    public static IReadOnlyList<Piece> GamePieces { get; } =
        [new("TRADINTR", false, 0x7F), new("TRADMENU", true, 0x7F), new("TRAD_END", true, 3)];

    /// <summary>Sub-ticks a piece may leave to the next one (at most four ticks per row, DS:0048 = 3).</summary>
    public const int SubTicks = 4;

    private readonly IReadOnlyDictionary<(Piece Piece, int SubTick), MusicTimetable> _tables;
    private readonly byte[] _notes = new byte[MusicTimetable.Voices];
    private readonly List<(long Tick, int Difference)> _corrections = [];
    private MusicTimetable? _playing;
    private string? _loaded;
    private bool _repeat;
    private int _fadeStep = 1, _subTick;
    private bool _fadeIn;
    private long _tick;

    /// <summary>A schedule on recorded tables (<see cref="Tables"/>); they never change, so schedules may share them.</summary>
    public MusicSchedule(IReadOnlyDictionary<(Piece Piece, int SubTick), MusicTimetable> tables) => _tables = tables;

    /// <summary>
    /// Records the tables of <paramref name="pieces"/> for every start sub-tick. Runs the driver, so not in the game's
    /// loop; <paramref name="openFile"/> is called from several threads.
    /// </summary>
    public static MusicSchedule Record(FxDriverImage image, Func<string, byte[]?> openFile, IEnumerable<Piece> pieces)
    {
        // every table is recorded by a driver of its own, so the processors share the work; the result does not depend on it
        var tables = (from p in pieces from s in Enumerable.Range(0, SubTicks) select (Piece: p, SubTick: s)).AsParallel()
            .Select(k => (Key: k, Table: FxMusicDriver.Record(image, openFile, k.Piece.File, k.Piece.Repeat, k.Piece.FadeStep, k.SubTick)
                ?? throw new FileNotFoundException("Music module missing", k.Piece.File)))
            .ToDictionary(t => t.Key, t => t.Table);
        return new MusicSchedule(tables);
    }

    public IReadOnlyDictionary<(Piece Piece, int SubTick), MusicTimetable> Tables => _tables;

    /// <summary>As <see cref="FxMusicDriver.TimerActive"/>.</summary>
    public bool TimerActive => _playing is not null;

    /// <summary>BL of function 12h (DS:0050): 1 while a piece plays.</summary>
    public byte PlaybackState => (byte)(_playing is null ? 0 : 1);

    /// <summary>As <see cref="FxMusicDriver.TickInstructions"/>.</summary>
    public long TickInstructions { get; private set; }

    /// <summary>As <see cref="FxMusicDriver.TickRestoredVector"/>.</summary>
    public bool TickRestoredVector { get; private set; }

    /// <summary>
    /// The int 64h functions the game calls (<see cref="FxMusicDriver.Call"/>). The settings come before the start, as 218B:0094
    /// gives them; a load, fade or repeat while a piece plays is not in the tables and is refused.
    /// </summary>
    public void Call(ushort ax, ushort bx = 0, string? fileName = null)
    {
        if (_playing is not null && ax is not (0x03 or 0x10 or 0x12))
            throw new InvalidOperationException($"music function {ax:X2}h while a piece plays");
        switch (ax)
        {
            case 0x00:
                _loaded = Name(fileName ?? "");
                if (_tables.First(t => t.Key.Piece.File == _loaded).Value.Percussion) PercussionNotes();
                break;
            case 0x01: Start(); break;
            case 0x03:
                TakeOver();
                break;
            case 0x05 or 0x06:
                Array.Clear(_notes);
                if (ax == 0x06) PercussionNotes();
                _fadeIn = false;
                break;
            case 0x18: _repeat = bx != 0; break;
            case 0x1A: _fadeIn = true; break;
            case 0x1B: _fadeStep = bx; break;
            case 0x10 or 0x12: break;
            default: throw new InvalidOperationException($"music function {ax:X2}h is not one the game calls");
        }
    }

    private static string Name(string file)
    {
        int dot = file.IndexOf('.');
        return (dot < 0 ? file : file[..dot]).ToUpperInvariant();
    }

    /// <summary>What the driver's percussion mode sets for the drums (FXDRIVER.md §5, SetMode).</summary>
    private void PercussionNotes() => (_notes[8], _notes[7]) = (0x18, 0x1F);

    private void Start()
    {
        if (_loaded is null || !_fadeIn || !_tables.TryGetValue((new Piece(_loaded, _repeat, _fadeStep), _subTick), out var table))
            throw new InvalidOperationException($"no table for {_loaded}, repeat {_repeat}, fade {_fadeIn} step {_fadeStep}, sub-tick {_subTick}");
        _playing = table;
        _tick = 0;
        _corrections.Clear();
        foreach (var r in table.Remainders)
            if (r.Differences[_notes[r.Voice]] is var d and not 0) _corrections.Add((r.Tick, d));
    }

    /// <summary>One call of the timer handler (<see cref="FxMusicDriver.Tick"/>); only while <see cref="TimerActive"/>.</summary>
    public void Tick()
    {
        var table = _playing ?? throw new InvalidOperationException("no piece plays");
        long n = table.Instructions(_tick);
        foreach (var (tick, difference) in _corrections)
            if (tick == _tick) n += difference;
        TickInstructions = n;
        TickRestoredVector = table.Ends(_tick);
        _tick++;
        if (TickRestoredVector) TakeOver();
    }

    /// <summary>The piece stops: sub-tick and notes stay for the next one.</summary>
    private void TakeOver()
    {
        if (_playing is { } table && _tick > 0)
        {
            _subTick = table.SubTickAfter(_tick - 1);
            for (int v = 0; v < _notes.Length; v++)
                if (table.NoteAfter(_tick - 1, v) is var note and not MusicTimetable.Unknown) _notes[v] = note;
        }
        _playing = null;
        _fadeIn = false;
    }
}
