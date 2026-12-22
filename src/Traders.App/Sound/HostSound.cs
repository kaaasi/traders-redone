using System.Collections.Concurrent;
using Traders.Audio.Effects;
using Traders.Audio.Music;
using Traders.Audio.Opl;
using Traders.Core.Phases;
using Traders.Core.Sound;

namespace Traders.App.Sound;

/// <summary>
/// The host's end of the sound control (<see cref="ISoundHost"/>): the game's side (<see cref="Game"/>: answers, computing time) and
/// the player (<see cref="Player"/>: music driver, effect machine), connected only by the queue of instructions (#475 part 2,
/// docs/analyse/AUDIOTHREAD.md §4). Until the player has a thread of its own (part 3) the queue is emptied here, in the game's thread,
/// right after every call, and both sides tick together. The OPL writes, stamped with the tick, go to <see cref="Written"/>
/// (the host's sound output). Without FXDRIVER.EXE or one of the music's modules there is no music driver (int 64h vector 0), as
/// in the original started without TRADERS.BAT.
/// </summary>
public sealed class HostSound : ISoundHost
{
    private readonly ConcurrentQueue<SoundInstruction> _instructions = new();

    /// <param name="exe">T.EXE (the effect machine's image).</param>
    /// <param name="fxDriver">FXDRIVER.EXE, or null without the music driver.</param>
    /// <param name="openFile">Reads a music file of the original directory by name (null if missing); only called here.</param>
    /// <param name="fileName">Name behind a far pointer of the game (segment, offset) for function 00h.</param>
    public HostSound(ReadOnlySpan<byte> exe, byte[]? fxDriver, Func<string, byte[]?> openFile, Func<ushort, ushort, string?> fileName)
    {
        byte[] effects = EffectImage.FromExe(exe).ToArray();
        var files = MusicFiles.Read(fxDriver, openFile);
        Game = new GameSound(effects, files, fileName, _instructions);
        Player = new SoundPlayer(effects, files);
    }

    /// <summary>The host for the original files in <paramref name="dosDirectory"/>; <paramref name="fileName"/> as above.</summary>
    public static HostSound ForDirectory(string dosDirectory, Func<ushort, ushort, string?> fileName)
    {
        byte[]? Read(string name)
        {
            string path = Path.Combine(dosDirectory, name);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        return new HostSound(File.ReadAllBytes(Path.Combine(dosDirectory, "T.EXE")), Read("FXDRIVER.EXE"), Read, fileName);
    }

    /// <summary>The game's side: everything the game reads from the sound.</summary>
    public GameSound Game { get; }

    /// <summary>The side that is heard.</summary>
    public SoundPlayer Player { get; }

    /// <summary>The effect machine that is heard.</summary>
    public EffectMachine Effects => Player.Effects;

    /// <summary>The music driver, or null without music.</summary>
    public FxMusicDriver? Music => Player.Music;

    /// <summary>OPL writes of the effect machine and the music driver, stamped with the timer tick.</summary>
    public event Action<OplWrite>? Written
    {
        add => Player.Written += value;
        remove => Player.Written -= value;
    }

    /// <summary>True while the timer callback is the effect machine's tick 0000:0732 (27C6:041B).</summary>
    public bool EffectsTicking => Game.EffectsTicking;

    /// <summary>Commands executed so far, oldest first (diagnostics).</summary>
    public List<SoundCommand> Executed { get; } = [];

    public uint DriverVector => Game.DriverVector;

    public uint Allocate(int size) => Game.Allocate(size);

    public byte PlaybackState => Game.PlaybackState;

    public void Execute(IReadOnlyList<SoundCommand> commands)
    {
        Game.Execute(commands);
        Play();
    }

    /// <summary>Executes the held commands whose point is at most <paramref name="until"/> (<see cref="GameSound.RunDeferred"/>).</summary>
    public void RunDeferred(long until)
    {
        Game.RunDeferred(until);
        Play();
    }

    /// <summary>One timer tick of both sides (<see cref="GameSound.Tick"/>, <see cref="SoundPlayer.Tick"/>).</summary>
    public void Tick(long tick, bool chained)
    {
        Game.Tick(tick, chained);
        Player.Tick(tick, chained);
    }

    /// <summary>Points in the work of the effects not yet executed (<see cref="GameSound.EffectPoints"/>).</summary>
    public Queue<long> EffectPoints => Game.EffectPoints;

    /// <summary>Empties the queue: the player executes everything the game's side has executed.</summary>
    private void Play()
    {
        while (_instructions.TryDequeue(out var instruction))
        {
            Executed.Add(instruction.Command);
            Player.Execute(instruction);
        }
    }
}
