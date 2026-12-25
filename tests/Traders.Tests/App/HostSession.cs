using Traders.App;
using Traders.App.Rendering;
using Traders.Core;
using Traders.Core.Ending;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.Tests.Phases;
using Traders.Tests.Startup;

namespace Traders.Tests.App;

/// <summary>
/// A session of the host for the probes of #505: several games one after the other without a window, each chosen with keys in the
/// menus and ended with F10 at an end check. The random state at the start of a game is given, so that the same game can be played
/// as the first of one session and as a later one of another and compared frame by frame (<see cref="HostSessionTests"/>).
/// </summary>
internal sealed class HostSession
{
    private const int Hold = 6;

    private const byte Backspace = 0x0E;

    /// <summary>Frames between two menu keys: a menu change with its fades is over.</summary>
    private const int Gap = 90;

    /// <summary>Frames without the key wait after which the end screens count as hanging (the first game needs about 7000).</summary>
    public const int EndLimit = 20_000;

    private readonly SaveSlots _save = new();
    private readonly StubSoundHost _sound = new();
    private int _soundStart;

    public HostSession(bool robots = false, bool returnToMenu = true, bool computingTime = false)
    {
        var (clock, _, _) = ProgramStartDifferentialTests.OriginalInputs(ProgramStartDifferentialTests.ReferenceStart, ProgramStartDifferentialTests.NoExtraKeys);
        Host = new ProgramHost(TestGameData.DosDir, new RecordedClock(Enumerable.Repeat(clock, 1000)), _save, skipRobotPhase: !robots, returnToMenu, _sound, originalRobots: robots);
        if (computingTime) Host.UseComputingTime();
    }

    public ProgramHost Host { get; }

    public Dgroup Core => Host.Core;

    /// <summary>The save file of the disk menu (null: none yet).</summary>
    public byte[]? SaveFile
    {
        get => _save.File;
        set => _save.File = value;
    }

    /// <summary>Next display frame.</summary>
    public long Next { get; private set; }

    public bool InWeek => Host.Machine.Status == ProgramStatus.InWeek;

    /// <summary>Sound commands of the current game so far (<see cref="Start"/>).</summary>
    public IEnumerable<object> GameSounds => _sound.Executed.Skip(_soundStart).Cast<object>();

    public int GameSoundCount => _sound.Executed.Count - _soundStart;

    public object GameSound(int index) => _sound.Executed[_soundStart + index];

    public void Frame(params byte[] held) => Host.Frame(Next++, held);

    /// <summary>The picture on the screen as colours.</summary>
    public uint[] Picture()
    {
        var shown = new uint[FramePresenter.Width * FramePresenter.Height];
        FramePresenter.Present(Host.ShownVram, Host.ShownDisplayStart, Host.ShownDac, shown);
        return shown;
    }

    private void Until(Func<bool> done, int limit, string what)
    {
        for (long until = Next + limit; !done(); )
        {
            Assert.True(Next < until, $"{what} not reached within {limit} frames");
            Frame();
        }
    }

    /// <summary>The main menu waits for its keys (<paramref name="call"/>: the how-manieth menu of the session).</summary>
    public void ToMenu(int call) =>
        Until(() => Host.Menu.Calls == call && Host.Machine.NextStep == ProgramLoop.MainMenu && ProgramHostTests.Passes(Host) >= 2, 3000, $"main menu {call}");

    /// <summary>Presses menu keys one after the other.</summary>
    public void Keys(params byte[] keys)
    {
        foreach (byte key in keys)
        {
            for (int i = 0; i < Hold; i++) Frame(key);
            for (int i = 0; i < Gap && !InWeek; i++) Frame();
        }
    }

    /// <summary>
    /// Leaves the menus with <paramref name="keys"/> into the week loop. In the frame the menu returns, the random state is such
    /// that main goes on with <paramref name="seed"/>: the main menu and the controls menu draw once more in that frame
    /// (192D:0345, 1AAD), the dialog "new game or continue" (<paramref name="dialog"/> last) does not.
    /// </summary>
    public void Start(uint seed, bool dialogLast, params byte[] keys)
    {
        uint before = dialogLast ? seed : Before(seed);
        _soundStart = _sound.Executed.Count;
        for (int k = 0; k < keys.Length; k++)
        {
            _soundStart = _sound.Executed.Count;
            bool last = k == keys.Length - 1;
            for (int i = 0; i < Hold + Gap && !InWeek; i++)
            {
                if (last) Core.Set(DgroupLayout.RandomSeed, before);
                if (i < Hold) Frame(keys[k]);
                else Frame();
            }
        }
        Assert.True(InWeek, "the week loop did not start");
    }

    /// <summary>The state from which one draw leads to <paramref name="seed"/> (inverse of the generator's step).</summary>
    private static uint Before(uint seed)
    {
        uint inverse = 1;
        for (int i = 0; i < 5; i++) inverse = unchecked(inverse * (2 - OriginalRandom.Multiplier * inverse));
        return unchecked((seed - 1) * inverse);
    }

    /// <summary>
    /// The keys of the next frame of a game that F10 ends at the end check of <paramref name="endWeek"/> (held from the harvest
    /// on), and RETURN once the end screens wait for a key; <paramref name="human"/>: what player 1 presses.
    /// </summary>
    public byte[] GameKeys(int endWeek, Func<long, byte?>? human = null)
    {
        if (Host.Machine.WeekMachine is null) return [];
        if (Ending is { } ending) return ending.Polls > 0 ? [MenuKeys.Enter] : [];
        if (AtEndCheck(endWeek)) return [MenuKeys.F10];
        return human?.Invoke(Next) is { } key ? [key] : [];
    }

    /// <summary>From the harvest to the end check of <paramref name="endWeek"/>.</summary>
    private bool AtEndCheck(int endWeek) =>
        Host.Machine.WeekMachine is { NextStep: >= WeekSteps.HarvestCall and <= WeekSteps.EndCall } week && week.Week == endWeek;

    /// <summary>The end screens while they run, else null (<see cref="ProgramHost.GameOver"/> stays true until the next end check).</summary>
    public EndingStep? Ending =>
        Host.GameOver && Host.Machine.WeekMachine is { NextStep: WeekSteps.EndCall } ? Host.Screens.Ending?.Current as EndingStep : null;

    /// <summary>Holds Backspace over the week report of <paramref name="week"/> until the week loop returns to the main menu (exit A).</summary>
    public void LeaveWithBackspace(int week)
    {
        for (long until = Next + 200_000; InWeek; )
        {
            Assert.True(Next < until, "the week loop did not return");
            if (Host.Machine.WeekMachine is { NextStep: WeekSteps.ReportCall } w && w.Week == week) Frame(Backspace);
            else Frame();
        }
        Assert.Null(Ending);
    }

    /// <summary>
    /// Plays the running game to its end and past its key wait; returns the frames of the end screens up to the key wait.
    /// <paramref name="held"/>: keys held from the harvest of <paramref name="endWeek"/> to the end screens.
    /// </summary>
    public int PlayToEnd(int endWeek, Func<long, byte?>? human = null, params byte[] held)
    {
        for (long until = Next + 200_000; Ending is null; Frame(AtEndCheck(endWeek) ? [.. GameKeys(endWeek, human), .. held] : GameKeys(endWeek, human)))
        {
            Assert.True(Next < until, $"the game did not end (week {Host.Machine.WeekMachine?.Week}, call {Host.Machine.WeekMachine?.NextStep})");
            Assert.Null(Host.Halt);
        }
        var ending = Ending!;
        long start = Next;
        for (; ending.Polls == 0; Frame())
            Assert.True(Next - start < EndLimit, $"the end screens are not over after {EndLimit} frames (state of the ranking {Core.S16(EndScreens.RankState)}, " +
                $"bows {Core.S16(EndScreens.Bow1)} and {Core.S16(EndScreens.Bow2)})");
        int frames = (int)(Next - start);
        for (int i = 0; i < Gap && InWeek; i++) Frame(i < Hold ? [MenuKeys.Enter] : []);
        Assert.False(InWeek);
        return frames;
    }

    private sealed class SaveSlots : IMenuHost
    {
        public byte[]? File;

        public bool LoadGame(Dgroup state) => File is not null && Traders.Core.State.SaveGame.Read(File, state);

        public bool SaveGame(Dgroup state)
        {
            File = Traders.Core.State.SaveGame.Write(state);
            return true;
        }

        public bool CalibrationFailed(int stick, int step) => true;
    }
}
