using Traders.Assets;
using Traders.Audio.Effects;
using Traders.Audio.Music;
using Traders.Audio.Opl;
using Traders.Core.Phases;
using Traders.Core.Sound;

namespace Traders.Tests.App;

/// <summary>
/// The host's sound control as it was before it was split into <see cref="GameSound"/> and <see cref="SoundPlayer"/> (#475 part 2;
/// <c>HostSound.cs</c> of <c>de78ddc</c>, only renamed): one music driver and one effect machine for the answers, the computing time
/// and the output. Reference of <see cref="HostSoundSplitTests"/>; its own expected values come from the RefEmu
/// (<see cref="HostSoundOplDifferentialTests"/> and the driver's cost tests ran on it).
/// </summary>
internal sealed class HostSoundBeforeSplit : ISoundHost
{
    public const uint BufferBlock = 0xB000_0000;

    public const uint ResidentVector = 0x0000_195D;

    private readonly Func<ushort, ushort, string?> _fileName;
    private long _tick;

    /// <param name="exe">T.EXE (the effect machine's image).</param>
    /// <param name="fxDriver">FXDRIVER.EXE, or null without the music driver.</param>
    /// <param name="openFile">Reads a music file of the original directory by name (null if missing).</param>
    /// <param name="fileName">Name behind a far pointer of the game (segment, offset) for function 00h.</param>
    public HostSoundBeforeSplit(ReadOnlySpan<byte> exe, byte[]? fxDriver, Func<string, byte[]?> openFile, Func<ushort, ushort, string?> fileName)
    {
        _fileName = fileName;
        Effects = new EffectMachine(EffectImage.FromExe(exe));
        Effects.WrittenAt += w => Written?.Invoke(w);
        if (fxDriver is not null)
        {
            Music = new FxMusicDriver(FxDriverImage.Unpack(fxDriver), openFile);
            Music.WrittenAt += w => Written?.Invoke(w);
            Music.Install();
        }
    }

    /// <summary>The host for the original files in <paramref name="dosDirectory"/>; <paramref name="fileName"/> as above.</summary>
    public static HostSoundBeforeSplit ForDirectory(string dosDirectory, Func<ushort, ushort, string?> fileName)
    {
        byte[]? Read(string name)
        {
            string path = Path.Combine(dosDirectory, name);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        return new HostSoundBeforeSplit(File.ReadAllBytes(Path.Combine(dosDirectory, "T.EXE")), Read("FXDRIVER.EXE"), Read, fileName);
    }

    /// <summary>The effect machine (0000:06FE–15B1).</summary>
    public EffectMachine Effects { get; }

    /// <summary>The music driver, or null without FXDRIVER.EXE.</summary>
    public FxMusicDriver? Music { get; }

    /// <summary>OPL writes of the effect machine and the music driver, stamped with the timer tick.</summary>
    public event Action<OplWrite>? Written;

    /// <summary>True while the timer callback is the effect machine's tick 0000:0732 (27C6:041B).</summary>
    public bool EffectsTicking { get; private set; }

    /// <summary>Commands executed so far, oldest first.</summary>
    public List<SoundCommand> Executed { get; } = [];

    public uint DriverVector => Music is null ? 0 : ResidentVector;

    public uint Allocate(int size) => BufferBlock;

    public byte PlaybackState { get; private set; }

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
        foreach (var c in commands)
        {
            Executed.Add(c);
            switch (c.Kind)
            {
                case SoundCommandKind.Driver when Music is not null:
                {
                    Music.CurrentTick = _tick;
                    string? name = c.Function == SoundCommand.Load ? _fileName(c.Bx, c.Cx) : null;
                    var r = Music.Call(c.Function, c.Bx, c.Cx, c.Dx, name);
                    if (c.Function == SoundCommand.State) PlaybackState = (byte)r.Bx;
                    break;
                }
                case SoundCommandKind.EffectsReset:
                    Effects.CurrentTick = _tick;
                    Effects.Reset();
                    break;
                case SoundCommandKind.EffectsStop:
                    Effects.CurrentTick = _tick;
                    Effects.Stop();
                    break;
                case SoundCommandKind.Effect: Effects.Enqueue(c.Bx); break;
                case SoundCommandKind.TickCallback:
                    EffectsTicking = c.Bx == SoundControl.EffectsSegment && c.Cx == SoundControl.EffectsTick;
                    break;
            }
        }
    }

    /// <summary>
    /// One timer tick <paramref name="tick"/> (27C6:03E4): the effect callback first, then – when the handler passes the tick on
    /// (<paramref name="chained"/>, DS:1180 ≡ 0 mod 4 after its increment) – the music driver's timer.
    /// </summary>
    public void Tick(long tick, bool chained)
    {
        _tick = tick;
        if (EffectsTicking) Effects.Tick(tick);
        bool music = chained && Music is { TimerActive: true };
        if (music) Music!.Tick(tick);
        long n = Handler + (EffectsTicking ? Effects.TickInstructions : EmptyCallback);
        // the previous handler: the music driver's CS:1262, which calls the BIOS handler first, or the BIOS handler alone
        if (chained) n += Chain + PreviousHandler;
        if (music) n += Music!.TickInstructions + (Music.TickRestoredVector ? DosSetTimerVector : 0);
        LastInterrupt = n;
    }

    /// <summary>
    /// Instructions of the reference for the last timer tick (27C6:03E4 with the effect callback and, on the ticks passed on, the
    /// previous handler), for the computing time (#429, <see cref="Traders.App.Timing.ComputingTime.TimerTick"/>).
    /// </summary>
    public long LastInterrupt { get; private set; }

    // instructions of 27C6:03E4 and 27C6:058B as they stood in HostSound; literals, so a change in GameSound shows
    private const long Handler = 15, EmptyCallback = 1, Chain = 3 - 5, PreviousHandler = 5, DosSetTimerVector = 5 + 10;
}
