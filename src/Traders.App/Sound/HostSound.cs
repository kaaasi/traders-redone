using System.Collections.Concurrent;
using Traders.App.Deviations;
using Traders.Audio.Effects;
using Traders.Audio.Music;
using Traders.Audio.Opl;
using Traders.Core.Phases;
using Traders.Core.Sound;

namespace Traders.App.Sound;

/// <summary>
/// The host's end of the sound control (<see cref="ISoundHost"/>): the game's side (<see cref="Game"/>: answers, computing time) and
/// the player (<see cref="Player"/>: music driver, effect machine), connected only by the queue of instructions (#475 part 2,
/// docs/analyse/AUDIOTHREAD.md §4). The window host gives the player away to the audio thread (<see cref="HandOver"/>) or, without a
/// sound device, drops it (<see cref="Discard"/>); the game's side runs the same either way. Until then the queue is emptied here, in
/// the caller's thread, right after every call, and both sides tick together (tests and probes); the OPL writes, stamped with the
/// tick, go to <see cref="Written"/>. Without FXDRIVER.EXE or one of the music's modules there is no music driver (int 64h vector 0), as
/// in the original started without TRADERS.BAT.
/// </summary>
public sealed class HostSound : ISoundHost
{
    private readonly ConcurrentQueue<SoundInstruction> _instructions = new();
    private SoundPlayer? _player;
    private bool _discard;
    private readonly byte[] _effects;
    private readonly MusicFiles? _files;
    private MenuMusicState? _menu;

    /// <param name="exe">T.EXE (the effect machine's image).</param>
    /// <param name="fxDriver">FXDRIVER.EXE, or null without the music driver.</param>
    /// <param name="openFile">Reads a music file of the original directory by name (null if missing); only called here.</param>
    /// <param name="fileName">Name behind a far pointer of the game (segment, offset) for function 00h.</param>
    public HostSound(ReadOnlySpan<byte> exe, byte[]? fxDriver, Func<string, byte[]?> openFile, Func<ushort, ushort, string?> fileName)
    {
        byte[] effects = EffectImage.FromExe(exe).ToArray();
        var files = MusicFiles.Read(fxDriver, openFile);
        Game = new GameSound(effects, files, fileName, _instructions);
        _player = new SoundPlayer(effects, files);
        (_effects, _files) = (effects, files);
    }

    /// <summary>The music goes on under the clicks of the menus (<see cref="MenuMusic"/>, #502); before the first command and tick only.</summary>
    public void UseMenuMusic()
    {
        if (_ticked || Executed.Count > 0 || _player is null) throw new InvalidOperationException("the menu music must be chosen before the first command");
        _player = new SoundPlayer(_effects, _files, menuMusic: true);
        _menu = MenuMusicState.On;
    }

    /// <summary>
    /// Tells the player where the program is, once per change; nothing without <see cref="UseMenuMusic"/>. After the commands of the same frame, so that a piece the
    /// menu starts itself comes first.
    /// </summary>
    public void Menu(MenuMusicState state)
    {
        if (_menu is not { } known || state == known) return;
        _menu = state;
        _instructions.Enqueue(new SoundInstruction(Game.LastTick, default, null, Menu: state));
        Play();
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

    /// <summary>The side that is heard, as long as it plays in the caller's thread.</summary>
    public SoundPlayer Player => _player ?? throw new InvalidOperationException("the player belongs to the audio thread or is gone");

    /// <summary>
    /// Gives the player and the queue away (to the audio thread): from now on the calls here only fill the queue. Before the first
    /// tick only.
    /// </summary>
    public (ISoundPlayer Player, ConcurrentQueue<SoundInstruction> Instructions) HandOver()
    {
        if (_ticked) throw new InvalidOperationException("the player must be handed over before the first tick");
        var player = Player;
        _player = null;
        return (player, _instructions);
    }

    /// <summary>Without a sound device: nothing is played any more, the instructions are thrown away.</summary>
    public void Discard()
    {
        _player = null;
        _discard = true;
        _instructions.Clear();
    }

    private bool _ticked;

    /// <summary>Tells the audio thread where the game's clock stands (once per host update, before its ticks and frames).</summary>
    public void Mark(HostTime time)
    {
        if (_player is null && !_discard) _instructions.Enqueue(SoundInstruction.Mark(time));
    }

    /// <summary>Tells the audio thread that the game stops or goes on (bug report, #486).</summary>
    public void Hold(SoundHold hold)
    {
        if (_player is null && !_discard) _instructions.Enqueue(new SoundInstruction(0, default, null, null, hold));
    }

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

    /// <summary>Commands played in the caller's thread so far, oldest first (diagnostics).</summary>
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

    /// <summary>One timer tick of both sides, or of the game's side alone once the player is given away (<see cref="GameSound.Tick"/>, <see cref="SoundPlayer.Tick"/>).</summary>
    public void Tick(long tick, bool chained)
    {
        _ticked = true;
        Game.Tick(tick, chained);
        _player?.Tick(tick, chained);
    }

    /// <summary>Points in the work of the effects not yet executed (<see cref="GameSound.EffectPoints"/>).</summary>
    public Queue<long> EffectPoints => Game.EffectPoints;

    /// <summary>Empties the queue: the player executes everything the game's side has executed, unless it is given away.</summary>
    private void Play()
    {
        if (_discard) _instructions.Clear();
        if (_player is null) return;
        while (_instructions.TryDequeue(out var instruction))
        {
            if (instruction.Menu is null) Executed.Add(instruction.Command);
            _player.Execute(instruction);
        }
    }
}
