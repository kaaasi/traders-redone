using Traders.App.Deviations;
using Traders.Core.Ai;
using Traders.Core.Ending;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Purchase;
using Traders.Core.State;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// #505: several games in one session. The original has no game after the end of a game (its program ends), so the reference of a
/// later game is the same game – menu keys, random state, keys – as the first of a fresh session: that one is what the lockstep tests
/// compare with the RefEmu. Every frame of both is equal in picture, random state, week and sound commands, up to the key wait of
/// the end screens and the return to the menu. What a game leaves in the data segment and what is set back:
/// docs/routines/20B3_008E_ende.md, section "Weitere Partien" (<see cref="FreshStartData"/>).
/// Counter-checks (local): no restore or the ranking left out → the end screens hang; the seller cursor or the animations of the robot
/// shop, the fire delay or DS:2C4A left out → red in the frame comparison, every other range at least in the count; the restore after exit A too → red.
/// </summary>
public class HostSessionTests(ITestOutputHelper output)
{
    /// <summary>What player 1 presses in the weeks (cursor keys, Ins), one key every 35 frames, now and then Esc.</summary>
    private static readonly byte[] HumanCycle = [0x4D, 0x52, 0x4D, 0x52, 0x50, 0x52, 0x4B, 0x52, 0x50, 0x52, 0x48, 0x52];

    private static readonly byte[] Level4 = [MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter];

    /// <summary>Settings: more cash, higher target, larger lotto, real land.</summary>
    private static readonly byte[] Settings = [MenuKeys.F7, MenuKeys.F1, MenuKeys.F2, MenuKeys.F3, MenuKeys.F5, MenuKeys.Enter];

    private const byte Fire = 0x52;

    /// <param name="human">false: no keys at all</param>
    /// <param name="start">frame the game starts in</param>
    /// <param name="fireHeld">frames from the start in which fire is held before the cycle begins</param>
    private static Func<long, byte?>? Human(bool human, long start, int fireHeld = 0) => !human ? null : f =>
    {
        long i = f - start - fireHeld;
        if (i < 0) return Fire;
        return i % 35 >= 6 ? null : i / 35 % 40 == 39 ? (byte)0x01 : HumanCycle[i / 35 % HumanCycle.Length];
    };

    /// <summary>
    /// Two games one after the other, the end screens of the second take as many frames as those of the first. Before the fix the
    /// bows of the ranking counted DS:1085 and DS:1089 from 0 through 65536 frames.
    /// </summary>
    [GameDataFact]
    public void End_screens_of_the_second_game_end_like_those_of_the_first()
    {
        var s = new HostSession();
        s.ToMenu(1);
        s.Start(0x12345678, dialogLast: false, MenuKeys.Enter);
        int first = s.PlayToEnd(endWeek: 0);
        s.ToMenu(2);
        s.Start(0x12345678, dialogLast: true, MenuKeys.Enter, MenuKeys.N);
        int second = s.PlayToEnd(endWeek: 0);
        output.WriteLine($"end screens: {first} and {second} frames");
        Assert.Equal(first, second);
    }

    /// <summary>
    /// Three games with different settings: four computers; player 1 human; four computers on level 4 with the robot battle and other settings. The
    /// second and the third run frame by frame like the first of a fresh session with the same menu keys.
    /// </summary>
    [GameDataFact]
    public void Second_and_third_new_game_run_like_the_first_of_a_fresh_session()
    {
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Start(0x5EED0001, dialogLast: false, MenuKeys.Enter);
        s.PlayToEnd(endWeek: 2);

        s.ToMenu(2);
        s.Keys(MenuKeys.F1);
        s.Start(0x12345678, dialogLast: true, MenuKeys.Enter, MenuKeys.Enter, MenuKeys.N);
        var fresh = new HostSession(robots: true);
        fresh.ToMenu(1);
        fresh.Keys(MenuKeys.F1);
        fresh.Start(0x12345678, dialogLast: false, MenuKeys.Enter, MenuKeys.Enter);
        Assert.Equal((0, 0), (s.Core.U8(DgroupLayout.IsComputer), s.Core.U8(DgroupLayout.RobotBattle)));
        AssertSameGame(fresh, s, endWeek: 1, human: true);

        byte[] third = [MenuKeys.F1, .. Level4, .. Settings];
        s.ToMenu(3);
        s.Keys(third);
        s.Start(0x5EED0002, dialogLast: true, MenuKeys.Enter, MenuKeys.N);
        fresh = new HostSession(robots: true);
        fresh.ToMenu(1);
        fresh.Keys([MenuKeys.F1, .. third]);
        fresh.Start(0x5EED0002, dialogLast: false, MenuKeys.Enter);
        Assert.Equal((1, 1), (s.Core.U8(DgroupLayout.IsComputer), s.Core.U8(DgroupLayout.RobotBattle)));
        AssertSameGame(fresh, s, endWeek: 3, human: false);
    }

    /// <summary>
    /// Player 1 holds fire over the end of the first game and again from the first frame of the second: the fire delay of the first
    /// (DS:302E, about 100000 frames until fire is released) must not swallow the press in the second (finding Z-1 of the review of PR #506).
    /// </summary>
    [GameDataFact]
    public void Fire_held_over_the_end_does_not_swallow_the_first_press_of_the_next_game()
    {
        var s = new HostSession();
        s.ToMenu(1);
        s.Keys(MenuKeys.F1);
        s.Start(0x5EED000A, dialogLast: false, MenuKeys.Enter, MenuKeys.Enter);
        s.PlayToEnd(endWeek: 0, Human(true, s.Next), Fire);
        s.ToMenu(2);
        s.Start(0x5EED000B, dialogLast: true, MenuKeys.Enter, MenuKeys.Enter, MenuKeys.N);
        var fresh = new HostSession();
        fresh.ToMenu(1);
        fresh.Keys(MenuKeys.F1);
        fresh.Start(0x5EED000B, dialogLast: false, MenuKeys.Enter, MenuKeys.Enter);
        AssertSameGame(fresh, s, endWeek: 0, human: true, fireHeld: 400);
    }

    /// <summary>
    /// The disk menu and "continue" after the end of a game: the game saved in the menu after the first end and loaded there again after
    /// a second game runs like the same file loaded into a fresh session, and so does the first game continued without loading.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Game_loaded_or_continued_after_the_end_runs_like_the_file_loaded_into_a_fresh_session(bool load)
    {
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(Level4);
        s.Start(0x5EED0004, dialogLast: false, MenuKeys.Enter);
        s.PlayToEnd(endWeek: 2);
        s.ToMenu(2);
        s.Keys(MenuKeys.F8, MenuKeys.S, MenuKeys.Enter);
        Assert.NotNull(s.SaveFile);
        if (load)
        {
            s.Start(0x5EED0005, dialogLast: true, MenuKeys.Enter, MenuKeys.N);
            s.PlayToEnd(endWeek: 1);
            s.ToMenu(3);
            s.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter);
        }
        s.Start(0x5EED0006, dialogLast: true, MenuKeys.Enter, MenuKeys.A);

        var fresh = new HostSession(robots: true) { SaveFile = s.SaveFile };
        fresh.ToMenu(1);
        fresh.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter);
        fresh.Start(0x5EED0006, dialogLast: true, MenuKeys.Enter, MenuKeys.A);
        Assert.Equal(3, s.Core.S16(DgroupLayout.Week)); // the end counted its week once more (20B3:0071)
        AssertSameGame(fresh, s, endWeek: 4, human: false);
    }

    /// <summary>
    /// A saved game with the control types of the original's other devices (#536), loaded after the end of a first game: player 1 (parallel port) gets the
    /// right keys, player 2, a computer with joystick 1, the left keys once it is made human. The game runs to its end like the one of a fresh session whose file
    /// has the key controls from the start. Counter-check, red: the types not changed after loading.
    /// </summary>
    [GameDataFact]
    public void Game_saved_with_other_controls_runs_like_the_one_with_the_keys()
    {
        static byte[] WithTypes(byte[] file, params sbyte[] types)
        {
            var d = ProgramSteps.InitialState(File.ReadAllBytes(TestGameData.Dos("T.EXE")));
            Assert.True(SaveGame.Read(file, d));
            for (int p = 0; p < types.Length; p++) d.Set(DgroupLayout.ControlDevice + p, types[p]);
            return SaveGame.Write(d);
        }
        byte[] load = [MenuKeys.F8, MenuKeys.L, MenuKeys.Enter, MenuKeys.F2, MenuKeys.F2]; // player 2 human and back
        var s = new HostSession(robots: true);
        s.ToMenu(1);
        s.Keys(MenuKeys.F1);
        s.Start(0x5EED0010, dialogLast: false, MenuKeys.Enter, MenuKeys.Enter);
        s.PlayToEnd(endWeek: 1, Human(true, s.Next));
        s.ToMenu(2);
        s.Keys(MenuKeys.F8, MenuKeys.S, MenuKeys.Enter);
        byte[] file = s.SaveFile!;
        s.SaveFile = WithTypes(file, 5, 0, 2, 1);
        s.Keys(load);
        Assert.Equal(new sbyte[] { 4, 3, 2, 1 }, Enumerable.Range(0, 4).Select(p => s.Core.S8(DgroupLayout.ControlDevice + p)));
        s.Start(0x5EED0011, dialogLast: true, MenuKeys.Enter, MenuKeys.Enter, MenuKeys.A);

        var fresh = new HostSession(robots: true) { SaveFile = WithTypes(file, 4, 3, 2, 1) };
        fresh.ToMenu(1);
        fresh.Keys(load);
        fresh.Start(0x5EED0011, dialogLast: true, MenuKeys.Enter, MenuKeys.Enter, MenuKeys.A);
        AssertSameGame(fresh, s, endWeek: 3, human: true);
    }

    /// <summary>
    /// A human becomes a computer before "continue": the human left the main kind −1, and the week planning reads the words in front of and
    /// behind its tables, DS:2C4A and DS:2E6A (11A3:0599, 0B3B; finding Z-2 of the review of PR #506). The game runs like the same file
    /// loaded into a fresh session. The remnants are set by hand: 84h is what a game with robot battle leaves; DS:2C4A matters only from
    /// 33 planned rocket fields on (the largest share of good land is at least 33 percent), which no probe has reached.
    /// </summary>
    [GameDataFact]
    public void Human_made_a_computer_before_continue_plans_like_in_a_fresh_session()
    {
        var s = new HostSession();
        s.ToMenu(1);
        s.Keys(MenuKeys.F1);
        s.Start(0x12345678, dialogLast: false, MenuKeys.Enter, MenuKeys.Enter);
        var keys = Human(true, s.Next)!;
        s.PlayToEnd(endWeek: 0, f =>
        {
            s.Core.Set(WeekPlanningLayout.PlanFields + 6, (short)40);
            s.Core.Set(RobotPurchaseLayout.PlanPrice + 14, (short)0x84);
            return keys(f);
        });
        s.ToMenu(2);
        s.Keys(MenuKeys.F8, MenuKeys.S, MenuKeys.Enter, MenuKeys.F1);
        s.Start(0x5EED000C, dialogLast: true, MenuKeys.Enter, MenuKeys.A);

        var fresh = new HostSession { SaveFile = s.SaveFile };
        fresh.ToMenu(1);
        fresh.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter, MenuKeys.F1);
        Assert.Equal((-1, 1), (fresh.Core.S16(WeekPlanningLayout.MainKind), fresh.Core.U8(DgroupLayout.IsComputer)));
        fresh.Start(0x5EED000C, dialogLast: true, MenuKeys.Enter, MenuKeys.A);
        AssertSameGame(fresh, s, endWeek: 1, human: false);
    }

    /// <summary>With the computing time (the program's default) the end screens of the second game take as many display frames.</summary>
    [GameDataFact]
    public void End_screens_of_the_second_game_take_as_long_with_the_computing_time()
    {
        var s = new HostSession(computingTime: true);
        s.ToMenu(1);
        s.Start(0x5EED0007, dialogLast: false, MenuKeys.Enter);
        int first = s.PlayToEnd(endWeek: 0);
        s.ToMenu(2);
        s.Start(0x5EED0007, dialogLast: true, MenuKeys.Enter, MenuKeys.N);
        int second = s.PlayToEnd(endWeek: 0);
        output.WriteLine($"end screens: {first} and {second} display frames");
        Assert.InRange(second, first - 2, first + 2); // where a frame begins within the work of the original differs
    }

    /// <summary>
    /// The bytes set back have their T.EXE values when the program first shows its menu (so the return makes them as after the start),
    /// also after an end; the settings, the game for "continue" and the random state stay as the end left them.
    /// </summary>
    [GameDataFact]
    public void Return_after_the_end_sets_back_the_listed_bytes_and_nothing_else()
    {
        var exe = ProgramSteps.InitialState(File.ReadAllBytes(TestGameData.Dos("T.EXE"))).Bytes;
        var listed = FreshStartData.Ranges.SelectMany(r => Enumerable.Range(r.Offset, r.Length)).ToList();
        Assert.Equal(330, listed.Count); // the table of the finding; most of them take effect in few games only
        Assert.Equal(listed.Count, listed.Distinct().Count());
        Assert.Empty(listed.Intersect(SaveGame.Slots.SelectMany(x => Enumerable.Range(x.Offset, x.Width))));
        List<string> Different(Dgroup d) => [.. listed.Where(i => d.Bytes[i] != exe[i]).Select(i => $"{i:X4}")];

        var s = new HostSession(robots: true);
        s.ToMenu(1);
        Assert.Empty(Different(s.Core));
        s.Keys(Level4);
        s.Start(0x5EED0008, dialogLast: false, MenuKeys.Enter);
        byte[] before = [];
        var left = new List<string>();
        for (long until = s.Next + 200_000; s.Host.MenuReturn!.Returns == 0; s.Frame(s.GameKeys(endWeek: 1)))
        {
            Assert.True(s.Next < until, "no return to the menu");
            before = (byte[])s.Core.Bytes.Clone();
            if (s.Ending is { Polls: > 0 }) left = Different(s.Core);
        }
        Assert.Contains($"{EndScreens.Bow1:X4}", left);
        Assert.Contains($"{PurchaseLayout.ShownTime:X4}", left);
        Assert.Empty(Different(s.Core));
        // the frame of the return: the key that ended the wait, and the sound of the teardown and the picture table
        var changed = Enumerable.Range(0, DgroupLayout.Size).Except(listed).Where(i => s.Core.Bytes[i] != before[i]).ToList();
        output.WriteLine($"left by the end {left.Count} of {listed.Count} bytes; other changes in the last frame {string.Join(" ", changed.Select(i => $"{i:X4}"))}");
        Assert.All(changed, i => Assert.True(i is >= DgroupLayout.KeyState and < DgroupLayout.KeyState + 0x80 or EndScreens.MakeCount or >= 0x10A5 and < 0x10AB,
            $"DS:{i:X4} changed with the return"));
    }

    /// <summary>
    /// Exit A (Backspace over the week report) is a way of the original: the host sets nothing back there; and with the menu switch off
    /// (<c>--original-ende</c>) the data segment stays as the end leaves it.
    /// </summary>
    [GameDataFact]
    public void Exit_with_Backspace_and_the_original_end_set_nothing_back()
    {
        var s = new HostSession();
        s.ToMenu(1);
        s.Start(0x5EED0009, dialogLast: false, MenuKeys.Enter);
        s.LeaveWithBackspace(week: 1);
        s.ToMenu(2);
        Assert.Equal(0, s.Host.MenuReturn!.Returns);
        Assert.NotEqual(-1, s.Core.S16(PurchaseLayout.ShownTime)); // the purchase of week 0 has shown its time

        var original = new HostSession(returnToMenu: false);
        original.ToMenu(1);
        original.Start(0x5EED0009, dialogLast: false, MenuKeys.Enter);
        original.PlayToEnd(endWeek: 0);
        Assert.Equal(ProgramStatus.Ended, original.Host.Machine.Status);
        Assert.Equal(0, original.Core.S16(EndScreens.Bow1));
        Assert.Equal(0, original.Core.S16(EndScreens.Bow2));
    }

    /// <summary>
    /// Plays the games just started in both sessions side by side to their ends and back to the menu: the same frames, and in every
    /// frame the same picture, week, step, random state and sound commands. The first frames show the fade-out of different menus.
    /// </summary>
    private void AssertSameGame(HostSession first, HostSession later, int endWeek, bool human, int fireHeld = 0)
    {
        const int menuFade = 60;
        var firstKeys = Human(human, first.Next, fireHeld);
        var laterKeys = Human(human, later.Next, fireHeld);
        int n = 0, sounds = 0, ending = 0;
        string Where() => $"frame {n}, week {first.Host.Machine.WeekMachine?.Week}, call {first.Host.Machine.WeekMachine?.NextStep}";
        for (; first.InWeek; n++)
        {
            Assert.True(n < 100_000, $"{Where()}: the game did not end");
            Assert.True(later.InWeek, $"{Where()}: the later game has ended");
            if (first.Ending is not null) ending++;
            first.Frame(first.GameKeys(endWeek, firstKeys));
            later.Frame(later.GameKeys(endWeek, laterKeys));
            var (a, b) = (first.Host.Machine.WeekMachine, later.Host.Machine.WeekMachine);
            Assert.True(a?.Week == b?.Week && a?.NextStep == b?.NextStep, $"{Where()}: the later game is in week {b?.Week}, call {b?.NextStep}");
            Assert.True(first.Core.U32(DgroupLayout.RandomSeed) == later.Core.U32(DgroupLayout.RandomSeed), $"{Where()}: random state");
            Assert.True(first.GameSoundCount == later.GameSoundCount, $"{Where()}: {later.GameSoundCount} sound commands instead of {first.GameSoundCount}");
            for (; sounds < first.GameSoundCount; sounds++)
                Assert.True(first.GameSound(sounds).Equals(later.GameSound(sounds)), $"{Where()}: sound command {sounds}");
            if (n >= menuFade) Assert.True(first.Picture().AsSpan().SequenceEqual(later.Picture()), $"{Where()}: picture");
        }
        Assert.False(later.InWeek);
        Assert.True(ending > 1000, $"only {ending} frames of end screens");
        output.WriteLine($"{n} frames, end screens {ending}, {sounds} sound commands");
    }
}
