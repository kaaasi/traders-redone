using Traders.App.Deviations;
using Traders.Audio.Effects;
using Traders.Audio.Music;
using Traders.Audio.Opl;
using Traders.Core.Sound;

namespace Traders.App.Sound;

/// <summary>What the audio thread plays: executes the game's instructions and runs the timer ticks, both into OPL writes.</summary>
public interface ISoundPlayer
{
    /// <summary>OPL writes, stamped with the timer tick.</summary>
    event Action<OplWrite>? Written;

    /// <summary>The music of the menus on an OPL2 of its own (#502), or null.</summary>
    MenuMusic? Menu => null;

    /// <summary>Executes <paramref name="instruction"/>; its writes carry its tick.</summary>
    void Execute(SoundInstruction instruction);

    /// <summary>One timer tick; <paramref name="chained"/>: it is passed on to the previous handler (every fourth).</summary>
    void Tick(long tick, bool chained);
}

/// <summary>
/// The sound as it is heard (#475, docs/analyse/AUDIOTHREAD.md §4): the music driver (FXDRIVER.EXE) and the effect machine
/// (image from T.EXE) with ticks of their own. It executes the instructions of the game (<see cref="SoundInstruction"/>) and knows
/// nothing else of it; the OPL writes go to <see cref="Written"/>. Not thread-safe: instructions and ticks come from one thread.
/// </summary>
public sealed class SoundPlayer : ISoundPlayer
{
    /// <param name="effectImage">The effect machine's image (<see cref="EffectImage"/>).</param>
    /// <param name="files">The music's files, or null without music.</param>
    /// <param name="menuMusic">The music goes on under the clicks of the menus (<see cref="MenuMusic"/>).</param>
    public SoundPlayer(ReadOnlySpan<byte> effectImage, MusicFiles? files, bool menuMusic = false)
    {
        Effects = new EffectMachine(effectImage);
        Effects.WrittenAt += w => Written?.Invoke(w);
        if (files is null) return;
        Music = new FxMusicDriver(files.Driver, files.Open);
        Music.WrittenAt += w => Written?.Invoke(w);
        Music.Install();
        if (menuMusic) Menu = new MenuMusic(files);
    }

    /// <summary>The effect machine (0000:06FE–15B1).</summary>
    public EffectMachine Effects { get; }

    /// <summary>The music driver, or null without music.</summary>
    public FxMusicDriver? Music { get; }

    /// <inheritdoc/>
    public MenuMusic? Menu { get; }

    /// <summary>OPL writes of the effect machine and the music driver, stamped with the timer tick.</summary>
    public event Action<OplWrite>? Written;

    /// <summary>True while the timer callback is the effect machine's tick 0000:0732 (27C6:041B).</summary>
    public bool EffectsTicking { get; private set; }

    /// <summary>Executes <paramref name="instruction"/>; its writes carry its tick.</summary>
    public void Execute(SoundInstruction instruction)
    {
        if (instruction.Menu is { } state)
        {
            Menu?.Set(state, Music!, instruction.Tick);
            return;
        }
        var c = instruction.Command;
        switch (c.Kind)
        {
            case SoundCommandKind.Driver when Music is not null:
                Music.CurrentTick = instruction.Tick;
                Music.Call(c.Function, c.Bx, c.Cx, c.Dx, instruction.File);
                Menu?.Called(instruction, Music);
                break;
            case SoundCommandKind.EffectsReset:
                Effects.CurrentTick = instruction.Tick;
                Effects.Reset();
                break;
            case SoundCommandKind.EffectsStop:
                Effects.CurrentTick = instruction.Tick;
                Effects.Stop();
                break;
            case SoundCommandKind.Effect: Effects.Enqueue(c.Bx); break;
            case SoundCommandKind.TickCallback:
                EffectsTicking = c.Bx == SoundControl.EffectsSegment && c.Cx == SoundControl.EffectsTick;
                break;
        }
        Effects.ClearWrites();
    }

    /// <summary>One timer tick: the effect callback first, then on the ticks passed on (every fourth) the music driver's timer.</summary>
    public void Tick(long tick, bool chained)
    {
        if (EffectsTicking) Effects.Tick(tick);
        Effects.ClearWrites();
        if (chained && Music is { TimerActive: true }) Music.Tick(tick);
        if (chained) Menu?.Tick(tick, Music!);
    }
}
