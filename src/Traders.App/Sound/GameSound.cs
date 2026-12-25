using System.Collections.Concurrent;
using Traders.Audio.Effects;
using Traders.Audio.Music;
using Traders.Core.Phases;
using Traders.Core.Sound;

namespace Traders.App.Sound;

/// <summary>
/// The sound as the game's thread needs it (#475, docs/analyse/AUDIOTHREAD.md §4): takes the core's sound commands
/// (<see cref="ISoundHost"/>), answers the music driver's playback state and counts the instructions of the original's timer
/// interrupts (<see cref="LastInterrupt"/>), and hands every executed command with its tick to the queue of the player
/// (<see cref="SoundPlayer"/>). It makes no sound and reads nothing back: the music is a table (<see cref="MusicSchedule"/>), the
/// effects a silent effect machine that only counts. So the game runs the same whatever the sound output does.
/// </summary>
// [APPROX] Host parts: the heap block of 218B:0002 is a fixed host address (the driver keeps its own buffers); the int 64h
// vector is a fixed non-zero value when the music's files are there. The PC speaker (2850) is not played (user 11.11.2026).
public sealed class GameSound : ISoundHost
{
    /// <summary>Far address of the block for the driver's buffers (host heap, behind the mask atlas).</summary>
    public const uint BufferBlock = 0xB000_0000;

    /// <summary>The int 64h vector the host reports when the driver is there (image address of the driver's entry).</summary>
    public const uint ResidentVector = 0x0000_195D;

    private readonly byte[] _effectImage;
    private readonly MusicFiles? _files;
    private readonly Func<ushort, ushort, string?> _fileName;
    private readonly ConcurrentQueue<SoundInstruction> _player;
    private MusicSchedule? _music;
    private EffectMachine? _effects;
    private bool _started;
    private long _tick;

    /// <summary>The last timer tick (0 before the first).</summary>
    public long LastTick => _tick;

    /// <param name="effectImage">The effect machine's image (<see cref="EffectImage"/>).</param>
    /// <param name="files">The music's files, or null without music.</param>
    /// <param name="fileName">Name behind a far pointer of the game (segment, offset) for function 00h.</param>
    /// <param name="player">Receives every executed command.</param>
    public GameSound(byte[] effectImage, MusicFiles? files, Func<ushort, ushort, string?> fileName, ConcurrentQueue<SoundInstruction> player)
    {
        _effectImage = effectImage;
        _files = files;
        _fileName = fileName;
        _player = player;
    }

    /// <summary>The music's schedule, null without music. The first use waits for the tables (<see cref="MusicFiles.Tables"/>).</summary>
    private MusicSchedule? Music => _music ??= _files is null ? null : new MusicSchedule(_files.Tables);

    /// <summary>
    /// Waits until the music's tables are recorded. Without this the first command or tick waits; before the first frame it costs no
    /// host time of the game.
    /// </summary>
    public void WaitForTables() => _ = Music;

    /// <summary>True once nothing waits for the tables any more (<see cref="WaitForTables"/>, or no music).</summary>
    public bool TablesReady => _files is null || _music is not null;

    /// <summary>True while the timer callback is the effect machine's tick 0000:0732 (27C6:041B).</summary>
    public bool EffectsTicking { get; private set; }

    public uint DriverVector => _files is null ? 0 : ResidentVector;

    public uint Allocate(int size) => BufferBlock;

    /// <summary>BL of the last int 64h function 12h.</summary>
    public byte PlaybackState { get; private set; }

    /// <summary>
    /// Turns the count of the timer interrupts on (<see cref="LastInterrupt"/>, computing time #429), for which the silent effect
    /// machine runs; before the first command and tick only.
    /// </summary>
    public void CountInterrupts()
    {
        if (_started) throw new InvalidOperationException("the interrupts must be counted from the first command on");
        _effects ??= new EffectMachine(_effectImage);
    }

    public void Execute(IReadOnlyList<SoundCommand> commands)
    {
        if (!Defer)
        {
            ExecuteNow(commands);
            return;
        }
        if (commands.Any(c => c.Kind == SoundCommandKind.Driver))
        {
            // the music driver's answer may be read at once: everything waiting first, then these
            RunDeferred(long.MaxValue);
            ExecuteNow(commands);
            return;
        }
        foreach (var c in commands)
        {
            long at = c.Kind == SoundCommandKind.Effect && EffectPoints.TryDequeue(out long p) ? p : _lastPoint;
            _lastPoint = at;
            _deferred.Add((c, at));
        }
    }

    /// <summary>
    /// Holds effect, effect-stop and callback commands back until <see cref="RunDeferred"/> (computing time, #429): the
    /// effect machine then ticks with the reference's timer interrupts and sees an effect from its point in the work on.
    /// </summary>
    public bool Defer { get; set; }

    /// <summary>Points in the work (driver counts) of the effects issued and not yet executed, oldest first.</summary>
    public Queue<long> EffectPoints { get; } = new();

    private readonly List<(SoundCommand Command, long At)> _deferred = [];
    private long _lastPoint = long.MinValue;

    /// <summary>Executes the held commands whose point is at most <paramref name="until"/>, in order.</summary>
    public void RunDeferred(long until)
    {
        int n = 0;
        while (n < _deferred.Count && _deferred[n].At <= until) n++;
        if (n == 0) return;
        var run = _deferred.GetRange(0, n).Select(d => d.Command).ToList();
        _deferred.RemoveRange(0, n);
        ExecuteNow(run);
        if (_deferred.Count == 0) _lastPoint = long.MinValue;
    }

    private void ExecuteNow(IReadOnlyList<SoundCommand> commands)
    {
        _started = true;
        foreach (var c in commands)
        {
            string? file = null;
            switch (c.Kind)
            {
                case SoundCommandKind.Driver when Music is { } music:
                    if (c.Function == SoundCommand.Load) file = _fileName(c.Bx, c.Cx);
                    music.Call(c.Function, c.Bx, file);
                    if (c.Function == SoundCommand.State) PlaybackState = music.PlaybackState;
                    break;
                case SoundCommandKind.EffectsReset: _effects?.Reset(); break;
                case SoundCommandKind.EffectsStop: _effects?.Stop(); break;
                case SoundCommandKind.Effect: _effects?.Enqueue(c.Bx); break;
                case SoundCommandKind.TickCallback:
                    EffectsTicking = c.Bx == SoundControl.EffectsSegment && c.Cx == SoundControl.EffectsTick;
                    break;
            }
            _effects?.ClearWrites();
            _player.Enqueue(new SoundInstruction(_tick, c, file));
        }
    }

    /// <summary>
    /// One timer tick <paramref name="tick"/> (27C6:03E4): the effect callback first, then – when the handler passes the tick on
    /// (<paramref name="chained"/>, DS:1180 ≡ 0 mod 4 after its increment) – the music driver's timer.
    /// </summary>
    public void Tick(long tick, bool chained)
    {
        _started = true;
        _tick = tick;
        bool music = chained && Music is { TimerActive: true };
        if (music) Music!.Tick();
        if (_effects is null) return;
        if (EffectsTicking)
        {
            _effects.Tick(tick);
            _effects.ClearWrites();
        }
        long n = Handler + (EffectsTicking ? _effects.TickInstructions : EmptyCallback);
        // the previous handler: the music driver's CS:1262, which calls the BIOS handler first, or the BIOS handler alone
        if (chained) n += Chain + PreviousHandler;
        if (music) n += Music!.TickInstructions + (Music.TickRestoredVector ? DosSetTimerVector : 0);
        LastInterrupt = n;
    }

    /// <summary>Writes the silent effect machine holds (diagnostics: none, they are dropped at once).</summary>
    public int HeldWrites => _effects?.Writes.Count ?? 0;

    /// <summary>
    /// Instructions of the reference for the last timer tick (27C6:03E4 with the effect callback and, on the ticks passed on, the
    /// previous handler), for the computing time (#429, <see cref="Timing.ComputingTime.TimerTick"/>); 0 without
    /// <see cref="CountInterrupts"/>.
    /// </summary>
    public long LastInterrupt { get; private set; }

    /// <summary>
    /// [ORIGINAL] 27C6:03E4 without the callback's own instructions: push, push, call far, the counters, jz (10), then EOI, pops
    /// and iret (5).
    /// </summary>
    public const long Handler = 15;

    /// <summary>[ORIGINAL] 27C6:03E4 – its default callback 27C6:041A (retf).</summary>
    public const long EmptyCallback = 1;

    /// <summary>[ORIGINAL] 27C6:03E4 – 0407–0409 instead of the EOI path (3 − 5) on the ticks passed on.</summary>
    public const long Chain = 3 - 5;

    /// <summary>
    /// The previous int 8 handler of the game's chain, the BIOS's of the reference (RefEmu: trap, int 1Ch with its trap and iret, iret;
    /// measured in the RefEmu with FXDRIVER, scenario roboterkauf, #429). While music plays the chain's target is the music
    /// driver's CS:1262, which calls it first (<c>FxMusicDriver.TickInstructions</c> counts the driver's own instructions,
    /// #429 A073).
    /// </summary>
    public const long PreviousHandler = 5;

    /// <summary>
    /// [ORIGINAL] 27C6:058B – the game's DOS filter for function 25h with AL = 8, by which the music driver sets int 8 back at
    /// the end of a piece (CS:173C/17CE via the library call 0FB4): pushf, cmp, jnz, cmp, jz, then 05A7–2821:0007 (the chain's
    /// target 27C6:0412 set, popf, pop, popf, iret).
    /// </summary>
    public const long DosSetTimerVector = 5 + 10;
}
