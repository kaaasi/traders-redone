using Traders.App.Sound;
using Traders.Audio.Music;
using Traders.Audio.Opl;
using Traders.Core.Sound;

namespace Traders.App.Deviations;

/// <summary>What the menu music has to know of the program (<see cref="MenuMusic"/>).</summary>
public enum MenuMusicState
{
    /// <summary>No menu: a game runs, or the program ends.</summary>
    Off,

    /// <summary>The menu with the sound turned off (DS:10A7 = 0).</summary>
    Silent,

    /// <summary>The menu with the sound on.</summary>
    On,
}

/// <summary>
/// The music goes on under the clicks of the menus until a game starts (#502). In the original the first click ends it for good (21A7:0054 → 218B:0153), as
/// music and effects need the same operators and drum register of the one OPL2. This is a second music driver, heard over an OPL2 of its own
/// (<see cref="MenuMusicVoice"/>): it plays every piece of the menu along with the original's driver from the piece's start, unheard, and is heard from the moment the
/// original's falls silent. The original's driver, the effect machine and their OPL2 get everything as before, so the game's side – data segment, random numbers,
/// computing time – and every OPL write of the original stay the same; nothing here reads or changes the core. The switch <c>--original-musik</c> turns this off.
/// </summary>
/// <remarks>
/// Where a piece ends of itself – the intro does, after some three and a half minutes – the menu's piece follows and repeats, as main itself starts it for a silent driver at 1777:013B–015C.
/// With the sound turned off the music stands, and goes on at the same place once it is turned on again; if none was started because the sound was off, the menu's
/// piece begins then. Part of the player (<see cref="SoundPlayer"/>): instructions and ticks come from one thread.
/// </remarks>
// [APPROX] bewusste Abweichung, Nutzer 25.12.2026 (#502): in the original the menus are silent but for the clicks after the first of them.
public sealed class MenuMusic(MusicFiles files)
{
    /// <summary>The menu's piece (218B:0094(1, 2) at 1777:015C).</summary>
    private const string MenuPiece = "TRADMENU.CMF";

    /// <summary>The end music (218B:0094(2, 3) of 20B3:0060) belongs to the game, every other piece to the menu.</summary>
    private const string EndPiece = "TRAD_END";

    /// <summary>The driver's sub-tick (its DS:004A): ticks of a row already played, which a new piece takes over from the one before.</summary>
    private const int SubTick = 0x4A;

    private MenuMusicState _state = MenuMusicState.On;
    private FxMusicDriver? _driver;
    private string? _loaded;
    private bool _repeat;

    /// <summary>OPL writes for the second OPL2, stamped with the timer tick.</summary>
    public event Action<OplWrite>? Written;

    /// <summary>A piece starts on a chip as after switching on; its first writes follow.</summary>
    public event Action? Restarted;

    /// <summary>True while a piece runs here, heard or not.</summary>
    public bool Playing => _driver is not null && _state == MenuMusicState.On;

    /// <summary>True while it is to be heard: a piece runs and the original's driver is silent.</summary>
    public bool Heard { get; private set; }

    /// <summary>A call of the original's driver, after <paramref name="original"/> has executed it.</summary>
    public void Called(SoundInstruction instruction, FxMusicDriver original)
    {
        var c = instruction.Command;
        switch (c.Function)
        {
            case SoundCommand.Load: _loaded = instruction.File; break;
            case SoundCommand.Repeat: _repeat = c.Bx != 0; break;
            case SoundCommand.Play when _loaded is { } piece && !piece.StartsWith(EndPiece, StringComparison.OrdinalIgnoreCase):
                Begin(piece, _repeat, original.DataByte(SubTick), instruction.Tick);
                break;
        }
        Listen(original);
    }

    /// <summary>The program goes from the menu into a game or back, or the sound is turned off or on.</summary>
    public void Set(MenuMusicState state, FxMusicDriver original, long tick)
    {
        _state = state;
        if (state == MenuMusicState.Off) _driver = null;
        else if (state == MenuMusicState.On && _driver is null) Begin(MenuPiece, repeat: true, 0, tick);
        Listen(original);
    }

    /// <summary>One call of the music's timer (every fourth tick), after the original's driver had it.</summary>
    public void Tick(long tick, FxMusicDriver original)
    {
        if (Playing)
        {
            _driver!.Tick(tick);
            if (!_driver.TimerActive) Start(_driver, MenuPiece, repeat: true);
        }
        Listen(original);
    }

    private void Listen(FxMusicDriver original) => Heard = Playing && !original.TimerActive;

    /// <summary>A new driver with the original's sub-tick, so that both play the same rows at the same ticks.</summary>
    private void Begin(string piece, bool repeat, int subTick, long tick)
    {
        var driver = new FxMusicDriver(files.Driver, files.Open) { CurrentTick = tick };
        driver.Install();
        if (subTick > 0)
        {
            // unheard: only ticks move the sub-tick, and a new start leaves it
            Start(driver, piece, repeat);
            for (int i = 0; i < subTick; i++) driver.Tick(tick);
        }
        Restarted?.Invoke();
        driver.WrittenAt += w => Written?.Invoke(w);
        driver.Call(SoundCommand.Detect);
        driver.Call(SoundCommand.Reset);
        Start(driver, piece, repeat);
        _driver = driver;
    }

    /// <summary>The calls of 218B:0094 for a piece of the menu (fade step 7Fh: at once).</summary>
    // [ORIGINAL] 218B:0094
    private static void Start(FxMusicDriver driver, string piece, bool repeat)
    {
        driver.Call(SoundCommand.Load, fileName: piece);
        driver.Call(SoundCommand.Repeat, (ushort)(repeat ? 1 : 0));
        driver.Call(SoundCommand.FadeStep, 0x7F);
        driver.Call(SoundCommand.FadeIn);
        driver.Call(SoundCommand.Play);
    }
}
