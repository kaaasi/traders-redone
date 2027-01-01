using Traders.App;
using Traders.App.Input;
using Traders.Core;
using Traders.Core.Ending;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Phases;
using Traders.Tests.Robots.Phase;
using Traders.Tests.Startup;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// Whole-game probe of lane partie (R9 parts 3 and 4): the host (robot switch on, F3 = A of R7) plays a game from the program
/// start through the main menu (four computers, or player 1 human and three computers) week by week to its end and on, frame by frame against the
/// RefEmu with the same clock and keys (as <see cref="HostExtraPhaseFrameDifferentialTests"/>: every host frame is one retrace of
/// the original; the original jumps over its call 18 where the host's stand-in skips it). At every retrace the week, the random
/// state DS:10D2, the data segment (outside <see cref="ProgramHostTests.Ignored"/>), the picture shown and the sound commands
/// issued so far (<see cref="OriginalSoundRecorder"/>: int 64h, effect machine, timer callback; the key clicks of the typed
/// texts included) are equal. The game ends at the end check (call 19) by the target or by F10; the end screens run frame by frame
/// up to their key wait 27C6:00D2 (no key pressed before it; there the host polls its first time, data segment, picture and
/// sound compared once more), RETURN ends them, the week loop returns AL = 1. With <c>--original-ende</c> main goes to
/// its teardown 1777:018C like the original (data segment, picture and every sound command up to the program's exit equal);
/// with the default the host goes back to the main menu where the original tears down (host deviation R9 F3 = B; the sound
/// commands of the teardown are the original's, the main menu follows).
/// Expected values come only from the RefEmu, which runs the original with the one correction of #537 in the trade
/// (<see cref="CorrectedOriginal"/>).
/// </summary>
public class HostWholeGameFrameDifferentialTests
{
    private static string Dir => TestGameData.DosDir;

    private const ushort RetraceSegment = 0x0D73, RetraceEntry = 0x00D3, RetraceEnd = 0x00F7;

    /// <summary>The any-key wait 27C6:00D2 of the end screens: it polls the make counter DS:115D without a retrace wait.</summary>
    private const ushort WaitKeySegment = 0x27C6, WaitKeyEntry = 0x00D2;

    /// <summary>Key presses in the main menu by menu pass: player 1 human, play, confirm controls.</summary>
    private static readonly (int Passes, byte Key)[] HumanMenuPlan = [(3, MenuKeys.F1), (6, MenuKeys.Enter), (9, MenuKeys.Enter)];

    /// <summary>RETURN after the second pass: the default game with four computers (as in <see cref="ProgramHostTests"/>).</summary>
    private static readonly (int Passes, byte Key)[] ComputerMenuPlan = [(2, MenuKeys.Enter)];

    private const int MenuHold = 6;

    /// <summary>What the human presses in the week (control 4: arrows, Ins), one key every 35 frames, held 6 frames.</summary>
    private static readonly byte[] HumanCycle = [0x4D, 0x52, 0x4D, 0x52, 0x50, 0x52, 0x4B, 0x52, 0x50, 0x52, 0x48, 0x52];

    private const int KeyEvery = 35, KeyHold = 6;

    private const int MaxFrames = 200_000;

    private readonly ITestOutputHelper _out;

    public HostWholeGameFrameDifferentialTests(ITestOutputHelper output) => _out = output;

    private enum EndBy
    {
        /// <summary>The target DS:08F4 set to 0 on both sides after the end check of the week before the end week.</summary>
        Target,

        /// <summary>F10 held in the original from the harvest (call 16) of the end week on (key table DS:3D8B).</summary>
        F10,

        /// <summary>Nothing set: the lowest target is chosen in the settings menu (F7, F2 four times) and the end check ends the game on the wealth.</summary>
        Regular,
    }

    /// <summary>
    /// Keys of the settings menu after the second main menu pass (offset in retraces 0D73:00D3 after the pass, key): F7 opens the settings,
    /// F2 raises the target 20000 → 30000 → 40000 → 50000 → 10000 (192D:0C34, wrapping above 50000), RETURN leaves the settings;
    /// the RETURN that starts the game follows in the plan of the menu. Timed in retraces on both sides, not in wall-clock time:
    /// the original's redraw of the main menu after the settings (192D:0A20) costs computing time the port does not have, so
    /// keys at fixed 1/70 s steps would reach the original after fewer main menu passes (finding in
    /// docs/routines/192D_0007_menues.md, #296 closed as no port defect).
    /// </summary>
    private static readonly (int Delay, byte Key)[] LowestTargetKeys =
        [(0, MenuKeys.F7), (80, MenuKeys.F2), (100, MenuKeys.F2), (120, MenuKeys.F2), (140, MenuKeys.F2), (180, MenuKeys.Enter)];

    /// <summary>Retraces after the second pass until RETURN starts the game when the settings menu came first.</summary>
    private const int SettingsStartDelay = 260;

    private sealed record Outcome(ProgramHost Host, OriginalProgram Original, Dictionary<(int Week, int Call), int> Frames,
        int Clicks, int Commands, int Battles = 0, List<int>? Moves = null, int TakeOvers = 0);

    /// <summary>
    /// A game with ROBOT BATTLE chosen in the menus (lane kampf part 3): the keys of the main menu in retraces after its second
    /// pass (as <see cref="LowestTargetKeys"/>, the RETURN that starts the game included), the cycle they choose and how the
    /// human seat (player 1) fights. With <c>TakeOver</c> that computer seat is made human (control 4, cursor keys) on both sides
    /// at the end of the retrace in which the battle 0EDE:0009 begins, and made a computer again after call 18: it fights the
    /// robot its computer bought and placed (as the battles of CombatAiStates, made human at 0009). Neither side skips call 18.
    /// </summary>
    private sealed record RobotGame((int Delay, byte Key)[] MenuKeys, byte Cycle, RobotPhaseFrameHarness.Fighter? Fight = null,
        int? TakeOver = null);

    private const byte EscKey = 0x01;

    /// <summary>
    /// Probe 1777:000C, 1777:01F8, 20B3:0005, 21A7:0054, 218B:0094 – the whole game to the
    /// target with four computers: weeks 0 and 1 with all
    /// their ported calls, week 2 (with the contest) up to its end check, which ends the game (target 0 since the end check of
    /// week 1); end screens, the end music 218B:0094(2, 3), the key, the teardown 1777:018C and the program's exit with
    /// <c>--original-ende</c>: equal frame by frame, sound commands included.
    /// Counter-checks (local, review): the rest of call 19 left out, DS:4B9A not incremented at the end, a click with DS:10A7 = 0,
    /// the host holding at the end → red.
    /// </summary>
    [GameDataFact]
    public void Whole_game_to_the_target_in_week_2_runs_frame_by_frame_with_its_sounds_to_the_teardown()
    {
        var r = Play(EndBy.Target, endWeek: 2, returnToMenu: false, human: false);
        var host = r.Host;
        Assert.Equal(ProgramStatus.Ended, host.Machine.Status);
        Assert.Equal(0, host.Machine.ExitCode);
        Assert.True(r.Original.Machine.Exited, "original did not exit");
        Assert.Equal(3, r.Original.Week); // 20B3:0071 counts the week of the end once more
        Assert.Equal(3, host.Core.S16(DgroupLayout.Week));
        Assert.Equal(3, host.RobotSkip!.Skipped);
        AssertWeeks(r, lastWeek: 2);
        // the end music (piece 2: TRAD_END.CMF) after the effects of the weeks; the teardown's commands at the very end
        var commands = ((StubSoundHost)host.SoundHost).Executed;
        Assert.Contains(commands, c => c is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Load });
        Assert.Equal(new SoundCommand(SoundCommandKind.EffectsStop), commands[^1]);
    }

    /// <summary>
    /// Probe 20B3:0005, 21A7:0054 – four computers, the game ended with F10 at the end
    /// check of week 0 (no player at the target), with the
    /// host's default: frame by frame through the end screens to the return of the week loop, the sound commands up to the
    /// teardown's equal; then the host's main menu instead of the original's teardown (R9 F3 = B).
    /// </summary>
    [GameDataFact]
    public void Game_ended_with_F10_runs_frame_by_frame_to_its_end_and_the_host_goes_back_to_the_main_menu()
    {
        var r = Play(EndBy.F10, endWeek: 0, returnToMenu: true, human: false);
        var host = r.Host;
        Assert.Equal(1, host.MenuReturn!.Returns);
        Assert.All(Enumerable.Range(0, 4), pl => Assert.True(host.Core.U32(DgroupLayout.CurrentWealth + 4 * pl) < host.Core.U32(DgroupLayout.Target)));
        Assert.Equal(1, r.Original.Week);
        AssertWeeks(r, lastWeek: 0);
        // the new main menu (the menu of the first game stays in Menu.Menu until the step starts anew)
        var before = host.Menu.Menu;
        long f = host.LastFrame + 1;
        for (long until = f + 2000; f < until && !(host.Machine.Status == ProgramStatus.Waiting && host.Menu.Menu != before); f++)
            host.Frame(f, []);
        Assert.NotNull(host.Menu.Menu);
        Assert.NotSame(before, host.Menu.Menu);
        Assert.Equal(ProgramStatus.Waiting, host.Machine.Status);
        Assert.Equal(ProgramLoop.MainMenu, host.Machine.NextStep);
    }

    /// <summary>
    /// Probe with player 1 human: as the first probe; the key clicks of the
    /// stations phase's typed texts are among the sound commands compared at every retrace (#262).
    /// </summary>
    [GameDataFact]
    public void Whole_game_with_a_human_to_the_target_in_week_2_runs_frame_by_frame_with_its_sounds_to_the_teardown()
    {
        var r = Play(EndBy.Target, endWeek: 2, returnToMenu: false, human: true);
        Assert.Equal(ProgramStatus.Ended, r.Host.Machine.Status);
        AssertWeeks(r, lastWeek: 2);
        Assert.True(r.Clicks > 0, "no key click in the stations phase");
    }

    /// <summary>
    /// #275 (R9G-1, review R9 part 2): the game with the target as a player chooses it and nothing set behind the game's back. Probe
    /// 1777:000C, 1777:01F8, 20B3:0005, 21A7:0054, 218B:0094 – four computers, the settings menu (F7) with the lowest target
    /// (F2 four times: 20000 → 30000 → 40000 → 50000 → 10000), RETURN; the clock and the keys as in the other probes
    /// (<see cref="ProgramStartDifferentialTests.ReferenceStart"/>, seed and clock of the reference start; the menu keys by frame
    /// are <see cref="LowestTargetKeys"/>), no key in the weeks. The computers earn the target: the first wealth of 10000 or more is
    /// reached at the end check of week 18, the game ends there; every frame of the 19 weeks (call 18 jumped over: the robot
    /// phase is a declared stand-in, <see cref="Traders.App.Deviations.RobotPhaseSkip"/>, 19 skips), the end check, the end screens, the
    /// end music, the key, the teardown 1777:018C and the program's exit with <c>--original-ende</c> are equal to the RefEmu:
    /// week, random state DS:10D2, data segment (the target DS:08F4 unchanged at 10000), picture, sound commands.
    /// #297 (sound commands of the catastrophe message at week 10, call 4) is fixed (PR #303); the finding of #296 (key timing in
    /// wall-clock time, no port defect) is handled by the key plan in retraces.
    /// Time limit: <see cref="RegularMaxFrames"/> frames (about 250 000 are needed; up to an hour on a slow host).
    /// Counter-checks (local, review): the target set to 0 behind the game's back (the weeks 2 to 18 not played → the end week
    /// is 2 and the test fails on the week), F2 pressed only three times (target 50000, the game does not end by week 18 →
    /// red), the end check's wealth comparison replaced by `&gt;` → red at the end check.
    /// </summary>
    [GameDataFact]
    public void Whole_game_to_the_lowest_regular_target_runs_frame_by_frame_to_the_teardown()
    {
        var r = Play(EndBy.Regular, endWeek: RegularEndWeek, returnToMenu: false, human: false, maxFrames: RegularMaxFrames);
        var host = r.Host;
        Assert.Equal(ProgramStatus.Ended, host.Machine.Status);
        Assert.Equal(0, host.Machine.ExitCode);
        Assert.True(r.Original.Machine.Exited, "original did not exit");
        // the target was chosen in the menu and not touched since: the lowest, reached by the wealth of at least one player
        Assert.Equal(10_000u, host.Core.U32(DgroupLayout.Target));
        Assert.Contains(Enumerable.Range(0, 4), pl => host.Core.U32(DgroupLayout.CurrentWealth + 4 * pl) >= 10_000u);
        Assert.Equal(RegularEndWeek + 1, r.Original.Week); // 20B3:0071 counts the week of the end once more
        Assert.Equal(RegularEndWeek + 1, host.Core.S16(DgroupLayout.Week));
        Assert.Equal(RegularEndWeek + 1, host.RobotSkip!.Skipped); // the declared stand-in: one skip per week
        AssertWeeks(r, lastWeek: RegularEndWeek);
        var commands = ((StubSoundHost)host.SoundHost).Executed;
        Assert.Contains(commands, c => c is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Load });
        Assert.Equal(new SoundCommand(SoundCommandKind.EffectsStop), commands[^1]);
    }

    /// <summary>
    /// Lane kampf part 3 (M12): the whole game with the robot battle, as a player chooses it. Probe 1777:000C, 1C68:000B,
    /// 0EDE:0009, 0535:06CE, 20B3:0005 – four computers; in the main menu F6 opens the level menu, F1 raises the level to 4
    /// (192D:0592 copies ROBOT BATTLE on from the level table DS:0B9C), RETURN leaves it, RETURN starts the game (cycle 1:
    /// call 18 in every week). Clock and keys as in the other probes (<see cref="RobotMenuKeys"/> in retraces after the second
    /// main menu pass). Every frame of weeks 0 to 3 – the robot phase with purchase, field, lineup and battle of the host's
    /// core and scenes included, nothing skipped on either side – the end check of week 3 (target 0 since the end check of
    /// week 2), the end screens, the key, the teardown 1777:018C and the program's exit with <c>--original-ende</c> are equal
    /// to the RefEmu: week, random state DS:10D2, data segment, picture, sound commands (the robot shop's effects at the
    /// sound host included, #327).
    /// </summary>
    [GameDataFact]
    public void Whole_game_with_the_robot_battle_runs_frame_by_frame_to_the_teardown()
    {
        var r = Play(EndBy.Target, endWeek: 3, returnToMenu: false, human: false, robots: new RobotGame(RobotMenuKeys, Cycle: 1));
        var host = r.Host;
        Assert.Equal(ProgramStatus.Ended, host.Machine.Status);
        Assert.True(r.Original.Machine.Exited, "original did not exit");
        Assert.Null(host.RobotSkip);
        Assert.Equal(4, host.Robots!.Played);
        AssertWeeks(r, lastWeek: 3);
        Assert.All(Enumerable.Range(0, 4), w => Assert.True(r.Frames.GetValueOrDefault((w, WeekSteps.RobotCall)) > 100, $"week {w}: too few frames of the robot phase"));
        _out.WriteLine($"battles {r.Battles}");
        Assert.True(r.Battles >= 3, $"only {r.Battles} battles");
    }

    /// <summary>
    /// Lane kampf part 3 (M12), #350: the whole game with the robot battle in cycle 2 and a human fighting. Probe 1777:000C,
    /// 1C68:000B, 0EDE:0009, 150F:06E4, 0535:06CE, 20B3:0005 – four computers, level 4 as in
    /// <see cref="Whole_game_with_the_robot_battle_runs_frame_by_frame_to_the_teardown"/>, then F7 opens the settings and F6
    /// raises the robot cycle to 2 (192D:0CE7; call 18 in weeks 0, 2 and 4). From the battle of each call 18 to its end player 1
    /// is a human (cursor keys, <c>TakeOver</c>) in the robot his computer bought and placed: he enters with fire,
    /// drives with keys drawn from a fixed seed (<see cref="RobotPhaseFrameHarness.Fighter"/>) and holds Esc from
    /// battle frame 1500 until the loop has ended (one key event per frame). In the battle of week 4 the computers take him
    /// as a target, and the move choice 150F:07C2 runs under 06E4 in most of its frames (#350). Every frame of weeks 0 to 4
    /// up to the teardown and the program's exit is equal to the RefEmu as in the first probe (about 13 minutes).
    /// </summary>
    [GameDataFact]
    public void Whole_game_with_a_fighting_human_in_cycle_2_runs_frame_by_frame_to_the_teardown()
    {
        var r = Play(EndBy.Target, endWeek: 4, returnToMenu: false, human: false,
            robots: new RobotGame(RobotCycle2Keys, Cycle: 2, new RobotPhaseFrameHarness.Fighter(300, 1, EscAt: 1500), TakeOver: 0));
        var host = r.Host;
        Assert.Equal(ProgramStatus.Ended, host.Machine.Status);
        Assert.True(r.Original.Machine.Exited, "original did not exit");
        Assert.Equal(3, host.Robots!.Played);
        AssertWeeks(r, lastWeek: 4);
        _out.WriteLine($"battles {r.Battles}, calls of 150F:07C2 per battle {string.Join(", ", r.Moves!)}, take-overs {r.TakeOvers}");
        Assert.True(r.TakeOvers >= 2, $"the human took over {r.TakeOvers} times");
        Assert.Equal(r.TakeOvers, r.Battles);
        // measured against the RefEmu: week 2 0 calls (no computer takes him as a target), week 4 1476
        Assert.True(r.Moves!.Max() > 1000, "no battle with the move choice 150F:07C2 in most of its frames");
    }

    /// <summary>Main menu keys of cycle 2: as <see cref="RobotMenuKeys"/>, then settings (F7), robot cycle + 1 (F6), RETURN, RETURN.</summary>
    private static readonly (int Delay, byte Key)[] RobotCycle2Keys =
        [(0, MenuKeys.F6), (80, MenuKeys.F1), (120, MenuKeys.Enter), (200, MenuKeys.F7), (280, MenuKeys.F6), (320, MenuKeys.Enter),
            (400, MenuKeys.Enter)];

    /// <summary>Main menu keys of the robot games: level menu (F6), level + 1 → 4 (F1), RETURN, RETURN starts the game.</summary>
    private static readonly (int Delay, byte Key)[] RobotMenuKeys =
        [(0, MenuKeys.F6), (80, MenuKeys.F1), (120, MenuKeys.Enter), (200, MenuKeys.Enter)];

    /// <summary>The week of the end check that ends the game on the wealth with the lowest target (measured against the RefEmu: the original ends at the end check of week 18).</summary>
    private const int RegularEndWeek = 18;

    private const int RegularMaxFrames = 300_000;

    private void AssertWeeks(Outcome r, int lastWeek)
    {
        int Frames(int week, int call) => r.Frames.GetValueOrDefault((week, call));
        _out.WriteLine($"frames by week and call {string.Join(", ", r.Frames.OrderBy(k => k.Key))}; clicks {r.Clicks}; commands {r.Commands}");
        for (int w = 0; w <= lastWeek; w++)
        {
            Assert.True(Frames(w, WeekSteps.PlantingCall) > 100, $"week {w}: too few planting frames");
            Assert.True(Frames(w, WeekSteps.StationsCall) > 100, $"week {w}: too few frames of the stations phase");
            Assert.True(Frames(w, WeekSteps.HarvestCall) > 100, $"week {w}: too few frames of the harvest");
        }
        for (int w = 0; w < lastWeek; w++)
            Assert.True(Frames(w, WeekSteps.TradeCall) > 100, $"week {w}: too few frames of the trade");
        Assert.True(Frames(lastWeek, EndCheckStep.Call) > 1000, "too few frames of the end screens");
        Assert.Equal(0, Frames(lastWeek, WeekSteps.TradeCall)); // the week of the end has no trade
    }

    /// <summary>
    /// Cash set on both sides in a game (#537, #541): once per week in the first frame of the harvest (before the end check, the
    /// planning, the trade), of the robot phase and of the purchase, and in the purchase's last frames (before the weekly prices and
    /// the report of the next week). <c>high</c>: amounts around the limits of 16 bits up to 100 million, mixed with debts; else
    /// negative ones, with an ordinary target – a negative wealth does not end the game.
    /// </summary>
    private sealed class SetMoney(bool high)
    {
        private const int M = 1_000_000;

        private readonly int[][] _atHarvest = high
            ? [[32_767, 32_768, 65_535, 65_536], [100 * M, 100 * M, 100 * M, 100 * M], [100 * M, -40_000, 3 * M, 700_000], [-1, 163_840, 65_536, 5 * M]]
            : [[-1, -7430, -2500, 600], [-2480, -2532, -1, -2450], [-40_000, -65_536, 900, -7400], [-3, -20, -500, -7457]];

        private readonly int[][] _atPurchase = high
            ? [[4 * M, 32_768, 100 * M, 900_000], [65_536, 65_535, 32_767, 32_768], [100 * M, 60 * M, 12 * M, 327_680]]
            : [[-1, 60, -700, 2000], [-2 * M, -5, 0, -40_000], [300, -1, -90, -7000]];

        /// <summary>At the start of the robot phase (high only): a tenth of each is more than the word DS:4BDA held.</summary>
        private static readonly int[][] AtRobots =
            [[100 * M, 500_000, 65_536, 700_000], [100 * M, 100 * M, 100 * M, 100 * M], [900_000, 32_768, -100_000, 80 * M], [65_535, 32_767, 1 * M, 2 * M]];

        /// <summary>The target until the end week.</summary>
        public uint Target => high ? int.MaxValue : 50_000u;

        /// <summary>Corrections of #541 and #546 that took effect in the original.</summary>
        public HashSet<(ushort Segment, ushort Offset)> Corrections { get; } = [];

        /// <summary>Sum of the cash at the start of each robot phase and after it.</summary>
        public List<(long Before, long After)> Battles { get; } = [];

        private long? _before;

        /// <summary>Largest money loot of one robot.</summary>
        public int MostLoot { get; private set; }

        private readonly HashSet<(int Week, int Step)> _set = [];
        private byte? _free;

        /// <summary>Places of the original where a divisor 0 was put right (<see cref="CorrectedOriginal.CorrectZeroDivisors"/>).</summary>
        public HashSet<ushort> Hits { get; } = [];

        /// <summary>Frames in which a player's cash was negative, by player.</summary>
        public int[] NegativeFrames { get; } = new int[4];

        /// <summary>The values to set after the retrace of <paramref name="step"/>, as (offset, bytes) for both sides.</summary>
        public void Apply(Dgroup d, int week, int step, Action<int, byte> set)
        {
            void Dword(int at, int v)
            {
                for (int i = 0; i < 4; i++) set(at + i, (byte)(v >> 8 * i));
            }
            void Cash(int[] cash)
            {
                for (int pl = 0; pl < 4; pl++) Dword(DgroupLayout.Cash + 4 * pl, cash[pl]);
            }
            for (int pl = 0; pl < 4; pl++)
                if (d.S32(DgroupLayout.Cash + 4 * pl) < 0) NegativeFrames[pl]++;
            long Sum() => Enumerable.Range(0, 4).Sum(pl => (long)d.S32(DgroupLayout.Cash + 4 * pl));
            if (_before is { } before && step != WeekSteps.RobotCall)
            {
                Battles.Add((before, Sum()));
                _before = null;
            }
            if (high && step == WeekSteps.RobotCall)
            {
                if (_set.Add((week, step)))
                {
                    Cash(AtRobots[week]);
                    _before = AtRobots[week].Sum(x => (long)x);
                }
                MostLoot = Math.Max(MostLoot, Enumerable.Range(0, 4).Max(d.RobotLoot));
            }
            if (_free is { } free && step == WeekSteps.ReportCall)
            {
                set(DgroupLayout.FieldTotal, free);
                _free = null;
            }
            if (step == WeekSteps.HarvestCall && _set.Add((week, step))) Cash(_atHarvest[week]);
            if (step != WeekSteps.PurchaseCall) return;
            if (_set.Add((week, step))) Cash(_atPurchase[week]);
            if (d.S16(Traders.Core.Rules.Countdown.Remaining) > 1) return;
            if (high)
            {
                Cash(((int[][])[[100 * M, 100 * M, 100 * M, 100 * M], [2_300_000, M, 327_680, 65_536], [20 * M, 1_200_000, 1_100_000, 32_768]])[week]);
                return;
            }
            switch (week)
            {
                case 0:
                    Cash(ForWealth(d, -180)); // scale 0 of the report of week 1
                    break;
                case 1:
                    // 42 of the 48 fields owned while the prices of week 2 are made: shop oil −890 · 2 mod 85 = −80, divisor 0
                    _free ??= d.U8(DgroupLayout.FieldTotal);
                    set(DgroupLayout.FieldTotal, 6);
                    Cash([-1, -889, 0, 0]);
                    break;
                default:
                    Cash([-40_000, -1_000_000, 1500, int.MinValue + 5]);
                    break;
            }
        }

        /// <summary>Cash with which every player has about the given wealth after the weekly prices (input search, no expected value).</summary>
        private static int[] ForWealth(Dgroup d, int wealth)
        {
            int[] cash = [-1000, -1000, -1000, -1000];
            for (int round = 0; round < 20; round++)
            {
                var c = new Dgroup((byte[])d.Bytes.Clone());
                c.Set(DgroupLayout.Week, (short)(c.S16(DgroupLayout.Week) + 1));
                for (int pl = 0; pl < 4; pl++) c.Set(DgroupLayout.Cash + 4 * pl, cash[pl]);
                Traders.Core.Rules.WeeklyPrices.Apply(c);
                for (int pl = 0; pl < 4; pl++)
                {
                    c.Set(DgroupLayout.ActivePlayer, (sbyte)pl);
                    cash[pl] += wealth - Traders.Core.Rules.Wealth.Total(c);
                }
            }
            return cash;
        }
    }

    /// <summary>
    /// #537: a game in debt. Probe 1777:01F8 with player 1 human and three computers – weeks 0 to 2 in full and week 3 to its end check
    /// with negative cash for all four in turn (<see cref="SetMoney"/>: −1, small, large and extreme amounts, and those that
    /// give the divisor 0 in 1777:02DC, 0B9F:06A0, 141D:0029 and 0825:02D7, where the unchanged original ends in the divide error):
    /// every frame's data segment, random state, picture and sound commands equal the original's with the defined results put in
    /// (<see cref="CorrectedOriginal.CorrectZeroDivisors"/>), and the game runs through to the end screens and the teardown. Since
    /// #541 with an ordinary target, which a negative wealth does not reach, and debts printed with a minus sign on both sides
    /// (<see cref="CorrectedOriginal.CorrectMoney"/>).
    /// </summary>
    [GameDataFact]
    public void Whole_game_with_negative_cash_runs_frame_by_frame_to_the_teardown()
    {
        var money = new SetMoney(high: false);
        var r = Play(EndBy.Target, endWeek: 3, returnToMenu: false, human: true, money: money);
        Assert.Equal(ProgramStatus.Ended, r.Host.Machine.Status);
        AssertWeeks(r, lastWeek: 3);
        _out.WriteLine($"divisor 0 in {string.Join(", ", money.Hits.Select(h => h.ToString("X4")))}; frames with negative cash {string.Join(", ", money.NegativeFrames)}");
        Assert.Equal([0x0825, 0x0B9F, 0x141D, 0x1777], money.Hits.Order().Select(h => (int)h));
        Assert.All(money.NegativeFrames, n => Assert.True(n > 1000, $"{n} frames with negative cash"));
        LogCorrections(money);
        Assert.Contains(((ushort)0x20B3, (ushort)0x002A), money.Corrections); // a negative wealth at the end check
        Assert.Contains(((ushort)0x0A96, (ushort)0x066E), money.Corrections); // a debt with "$"
        Assert.Contains(((ushort)0x0A96, (ushort)0x05E3), money.Corrections); // a debt in the trade
    }

    /// <summary>
    /// #541: a game with very high amounts and debts and the robot battle in every week. Four computers, weeks 0 to 2 in full and
    /// week 3 to its end check, cash of −100,000 to 100 million, 32,767, 32,768, 65,535 and 65,536 among them (<see cref="SetMoney"/>):
    /// every frame's data segment, random state, picture and sound commands equal those of the original with the corrections of
    /// #541 (<see cref="CorrectedOriginal.CorrectMoney"/>) and #546 (long prices and amounts). The robots take more than the 32,767 the original can hold, and no
    /// battle changes the sum of all cash.
    /// </summary>
    [GameDataFact]
    public void Whole_game_with_very_high_cash_and_robot_battles_runs_frame_by_frame_to_the_teardown()
    {
        var money = new SetMoney(high: true);
        var r = Play(EndBy.Target, endWeek: 3, returnToMenu: false, human: false, robots: new RobotGame(RobotMenuKeys, Cycle: 1), money: money);
        Assert.Equal(ProgramStatus.Ended, r.Host.Machine.Status);
        AssertWeeks(r, lastWeek: 3);
        LogCorrections(money);
        _out.WriteLine($"battles {r.Battles}, most loot {money.MostLoot}, cash {string.Join(", ", money.Battles)}");
        Assert.True(money.MostLoot > 65_536, $"most loot {money.MostLoot}");
        Assert.True(money.Battles.Count >= 3);
        Assert.All(money.Battles, b => Assert.Equal(b.Before, b.After));
        foreach (var place in new (ushort, ushort)[] { (0x0EDE, 0x1656), (0x0EDE, 0x1CA5), (0x0825, 0x0999), (0x0825, 0x0360), (0x11A3, 0x1205), (0x141D, 0x0075), (0x1777, 0x047B) })
            Assert.Contains(place, money.Corrections);
    }

    private void LogCorrections(SetMoney money) =>
        _out.WriteLine($"corrections {string.Join(", ", money.Corrections.Order().Select(c => $"{c.Segment:X4}:{c.Offset:X4}"))}");

    private Outcome Play(EndBy endBy, int endWeek, bool returnToMenu, bool human, int maxFrames = MaxFrames, RobotGame? robots = null,
        SetMoney? money = null)
    {
        var start = ProgramStartDifferentialTests.ReferenceStart;
        var (clock, _, _) = ProgramStartDifferentialTests.OriginalInputs(start, ProgramStartDifferentialTests.NoExtraKeys);
        var p = OriginalProgram.Start(Dir, ProgramStartDifferentialTests.Options(start)).CorrectSideChoice();
        if (money is not null) p.CorrectZeroDivisors(h => money.Hits.Add(h)).CorrectMoney(h => money.Corrections.Add(h))
            .CorrectFields(h => money.Corrections.Add(h));
        var sound = new OriginalSoundRecorder(p);
        bool settings = endBy == EndBy.Regular || robots is not null;
        // a menu plan in retraces (settings or robot battle) replaces the plan by passes: it starts the game itself
        var plan = settings ? [] : human ? HumanMenuPlan : ComputerMenuPlan;
        int emuPasses = 0, emuRetraces = 0, emuAnchor = -1;
        bool keyPlan = settings;
        var emuDown = new Dictionary<byte, int>();
        var settingsKeys = robots?.MenuKeys ?? [.. LowestTargetKeys, (SettingsStartDelay, MenuKeys.Enter)];
        ushort menu = p.Segment(0x192D);
        foreach (ushort site in new ushort[] { 0x0345, 0x1AAD })
            p.Machine.AddCodeHook(menu, site, m =>
            {
                emuPasses++;
                foreach (var (n, key) in plan)
                    if (n == emuPasses && !(settings && key == MenuKeys.Enter)) m.ScheduleKey(m.Seconds + 0.001, key, MenuHold / 70.0);
                if (settings && emuPasses == 2) emuAnchor = emuRetraces;
            });
        if (settings)
        {
            // keys of the settings menu in retraces: written to the key table at the end of the retrace wait, released when
            // the menu waits for the release (as HostSettingsNewGameDifferentialTests, the finding of #296)
            void SetKey(byte sc, byte v) => p.WriteByte((ushort)(DgroupLayout.KeyState + sc), v);
            p.Machine.AddCodeHook(p.Segment(RetraceSegment), RetraceEntry, _ => emuRetraces++);
            p.Machine.AddCodeHook(p.Segment(RetraceSegment), RetraceEnd, _ =>
            {
                if (!keyPlan || emuAnchor < 0) return;
                int r = emuRetraces - 1 - emuAnchor;
                foreach (var (k, until) in emuDown.ToArray())
                    if (until <= r)
                    {
                        SetKey(k, 0);
                        emuDown.Remove(k);
                    }
                foreach (var (_, key) in settingsKeys.Where(x => x.Item1 == r))
                {
                    SetKey(key, 1);
                    emuDown[key] = r + MenuHold;
                }
            });
            foreach (var (off, _) in Traders.Tests.Menus.MenuHarness.WaitEdges192D)
                p.Machine.AddCodeHook(menu, off, _ =>
                {
                    if (!keyPlan) return;
                    foreach (byte k in emuDown.Keys) SetKey(k, 0);
                    emuDown.Clear();
                });
        }
        // bytes the loader and the C start-up set before main: host values (as in ProgramHostTests)
        new RefEmuProgramOracle(p).RunToCallSite(ProgramLoop.Step(1));
        var image = ProgramSteps.InitialState(File.ReadAllBytes(TestGameData.Dos("T.EXE"))).Bytes;
        var atMain = p.DataSegment();
        var compared = ComparedRanges(Enumerable.Range(0, DgroupLayout.Size).Where(i => image[i] != atMain[i]).ToHashSet());

        ushort loop = p.Segment(WeekLoop.Segment), call3 = WeekLoop.Step(WeekSteps.ReportCall).Site,
            call18 = WeekLoop.Step(WeekSteps.RobotCall).Site;
        ushort main = p.Segment(ProgramLoop.Segment);
        p.Machine.Run(40_000_000_000, m => m.Cpu.Cs == loop && m.Cpu.IP == call3);
        Assert.True(p.Machine.Cpu.Cs == loop && p.Machine.Cpu.IP == call3 && p.Week == 0, "original did not reach call 3 of week 0");
        keyPlan = false;

        var stub = new StubSoundHost();
        var host = new ProgramHost(Dir, new RecordedClock([clock]), new NoSaveFile(), skipRobotPhase: robots is null, returnToMenu, stub,
            originalRobots: robots is not null);
        var holds = new List<(long From, long To, byte Key)>();
        var settingsHeld = new Dictionary<byte, int>(); // settings keys by retrace of the host: key -> retrace of its release
        int hostAnchor = -1;
        int planned = 0;
        long f = 0;
        for (; f < 5000; f++)
        {
            int passes = host.Menu.Menu?.RandomCalls.Count(c => c.Argument == 1) ?? 0;
            for (; planned < plan.Length && host.Machine.NextStep == ProgramLoop.MainMenu && passes >= plan[planned].Passes; planned++)
                if (!(settings && plan[planned].Key == MenuKeys.Enter))
                    holds.Add((f, f + MenuHold, plan[planned].Key));
            int before = host.Retraces.Count;
            host.Frame(f, settings ? settingsHeld.Keys.ToList() : holds.Where(h => f >= h.From && f < h.To).Select(h => h.Key).ToList());
            if (host.Machine.WeekMachine is { NextStep: WeekSteps.ReportCall, Status: PhaseStatus.Waiting }) break;
            if (!settings) continue;
            // retrace timing as the original: the second main menu pass is the anchor, a poll frame without a retrace means the
            // menu waits for the release of a handled key
            if (hostAnchor < 0 && (host.Menu.Menu?.RandomCalls.Count(c => c.Argument == 1) ?? 0) >= 2) hostAnchor = before;
            if (hostAnchor < 0) continue;
            if (host.Retraces.Count == before)
            {
                settingsHeld.Clear();
                continue;
            }
            int r = host.Retraces.Count - 1 - hostAnchor;
            foreach (var (k, until) in settingsHeld.ToArray())
                if (until <= r) settingsHeld.Remove(k);
            foreach (var (_, key) in settingsKeys.Where(x => x.Item1 == r)) settingsHeld[key] = r + MenuHold;
        }
        Assert.True(host.Machine.WeekMachine is { NextStep: WeekSteps.ReportCall, Status: PhaseStatus.Waiting, Week: 0 }, "host did not reach the week report");
        Assert.Equal(human ? 0 : 1, host.Core.U8(DgroupLayout.IsComputer));
        if (robots is not null)
        {
            // chosen in the menus on both sides: ROBOT BATTLE on (level 4, 192D:0592) and the cycle
            Assert.Equal(1, host.Core.U8(DgroupLayout.RobotBattle));
            Assert.Equal(robots.Cycle, host.Core.U8(DgroupLayout.RobotCycle));
            Assert.Equal(1, p.ReadByte(DgroupLayout.RobotBattle));
            Assert.Equal(robots.Cycle, p.ReadByte(DgroupLayout.RobotCycle));
        }
        int checkedCommands = CompareSound(sound, stub, 0, "week 0, call 3");

        ushort retrace = p.Segment(RetraceSegment), waitKey = p.Segment(WaitKeySegment);
        var m = p.Machine;
        var frames = new Dictionary<(int Week, int Call), int>();
        byte? held = null;
        // the robot phase (RobotGame): the human walks with RobotPhaseFrameHarness.ExitWalker; pages flipped by 1C68 (its pass)
        int flips = 0, battleFrame = -1, played = 0, battles = 0, takeOvers = 0;
        bool loopEnded = false;
        (byte IsComputer, byte Control)? taken = null;
        var moves = new List<int>(); // calls of the move choice 150F:07C2 per battle (#350)
        void SetBoth(int offset, byte value)
        {
            p.WriteByte((ushort)offset, value);
            host.Core.Set(offset, value);
        }
        var robotDown = new HashSet<byte>();
        RobotPhaseFrameHarness.ExitWalker? walker = null;
        if (robots is not null)
        {
            ushort seg1C68 = p.Segment(0x1C68);
            m.AddCodeHook(p.Segment(0x21FD), 0x051F, mm =>
            {
                if (mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 2)) == seg1C68) flips++;
            });
            m.AddCodeHook(p.Segment(0x0EDE), 0x0009, _ =>
            {
                battles++;
                moves.Add(0);
            });
            m.AddCodeHook(p.Segment(0x150F), 0x07C2, _ => moves[^1]++);
            m.AddCodeHook(p.Segment(0x0EDE), 0x00C9, _ => loopEnded = true);
        }
        bool targetSet = false, f10Down = false, f10Up = false, ended = false, keyWait = false;
        int lastWeek = 0, lastStep = WeekSteps.ReportCall;
        int clicks = 0; // key clicks 21A7:0054(1, 16h) of the stations phase
        for (int frame = 0; ; frame++)
        {
            Assert.True(frame < maxFrames, $"the game did not end within {maxFrames} frames");
            bool hostDone = host.Machine.Status == ProgramStatus.Ended || (host.MenuReturn?.Returns ?? 0) > 0;
            m.Run(1);
            m.Run(8_000_000_000, mm => (mm.Cpu.Cs == retrace && mm.Cpu.IP == RetraceEntry) || (robots is null && mm.Cpu.Cs == loop && mm.Cpu.IP == call18)
                || (mm.Cpu.Cs == main && mm.Cpu.IP == ProgramLoop.TeardownSite) || (mm.Cpu.Cs == waitKey && mm.Cpu.IP == WaitKeyEntry));
            Assert.False(m.Exited, "original exited");
            if (robots is null && m.Cpu.Cs == loop && m.Cpu.IP == call18)
            {
                m.Cpu.IP = (ushort)(call18 + 5); // over the far call 1C68:000B as the host's stand-in skips it
                frame--;
                continue;
            }
            string where = $"frame {frame} (host frame {f}, week {lastWeek}, call {lastStep})";
            if (m.Cpu.Cs == main && m.Cpu.IP == ProgramLoop.TeardownSite)
            {
                Assert.True(hostDone, $"{where}: the original goes to its teardown, the host does not");
                ended = true;
                break;
            }
            Assert.False(hostDone, $"{where}: the host's game has ended, the original waits a retrace");
            if (m.Cpu.Cs == waitKey && m.Cpu.IP == WaitKeyEntry)
            {
                // the end screens' key wait: the host polls in this frame (its first poll after the last retrace); data
                // segment, picture and sound as there, then a key (RETURN) ends the wait on both sides (the host counts the
                // make in its next frame, DS:115D), and the week loop returns AL = 1
                where = $"key wait of the end screens (frame {frame}, host frame {f})";
                Assert.False(keyWait, $"{where}: a second key wait");
                keyWait = true;
                Assert.True(host.Screens.Ending?.Current is EndingStep { Polls: 1 },
                    $"{where}: the host does not poll its first time ({(host.Screens.Ending?.Current as EndingStep)?.Polls} polls)");
                Assert.True(p.RandomState == host.Core.U32(DgroupLayout.RandomSeed), $"{where}: random state");
                CompareDataSegment(p, host, compared, where);
                HostPictures.Compare(p, host, where);
                checkedCommands = CompareSound(sound, stub, checkedCommands, where);
                // 27C6:00D2 clears DS:115D first: the make comes a little later (as in EndingFrameHarness)
                p.Press(MenuKeys.Enter, delay: 0.02, hold: 0.05);
                f++;
                host.Frame(f, [MenuKeys.Enter]);
                frame--;
                continue;
            }
            var week = host.Machine.WeekMachine;
            Assert.True(week is not null, $"{where}: the host left the week loop, the original waits a retrace");
            lastWeek = week.Week;
            lastStep = week.NextStep;
            where = $"frame {frame} (host frame {f}, week {lastWeek}, call {lastStep}, its frame {frames.GetValueOrDefault((lastWeek, lastStep))})";
            Assert.True(host.Halt is null, $"{where}: the host halted ({host.Halt})");
            Assert.True(lastWeek == p.Week, $"{where}: week of the original {p.Week}");
            if (p.RandomState != host.Core.U32(DgroupLayout.RandomSeed))
                Assert.Fail($"{where}{(lastStep == WeekSteps.RobotCall ? $", battle frame {battleFrame}" : "")}: random state original {p.RandomState:X8}, " +
                    $"host {host.Core.U32(DgroupLayout.RandomSeed):X8}; data segment differs at {Differing(p, host, compared)}");
            CompareDataSegment(p, host, compared, where);
            if (lastStep == WeekSteps.RobotCall && host.Robots is { Parts.Count: > 0 } rp)
                where += $", robot part {rp.Parts[^1].Part} from its frame {rp.Parts[^1].Frame} (step frame {rp.Frames}), parts " +
                    string.Join(" ", rp.Parts.Select(x => $"{x.Part}@{x.Frame}"));
            if (host.Screens.Ending?.Current is EndingStep ending && lastStep == EndCheckStep.Call)
                where += $", end screens: retraces {ending.Retraces}, polls {ending.Polls}";
            if (lastStep is not (WeekSteps.ReportCall or WeekSteps.IncidentsCall)) HostPictures.Compare(p, host, where);
            else HostPictures.CompareShown(p, host, where);
            // the sound requests of the week report and the incidents go to the core after each of their frames (SoundAfterStep),
            // like their scenes possibly one frame later than in the original: compared at the next frame of another step
            if (lastStep is not (WeekSteps.ReportCall or WeekSteps.IncidentsCall))
                checkedCommands = CompareSound(sound, stub, checkedCommands, where);
            frames[(lastWeek, lastStep)] = frames.GetValueOrDefault((lastWeek, lastStep)) + 1;

            m.Run(4_000_000, mm => mm.Cpu.Cs == retrace && mm.Cpu.IP == RetraceEnd);
            Assert.True(m.Cpu.Cs == retrace && m.Cpu.IP == RetraceEnd, $"{where}: retrace wait did not end");
            // the end: the target after the end check of the week before (nothing reads it before the next week report), or F10
            // from the harvest of the end week until the end screens run
            if (money is not null && !host.GameOver)
            {
                if (!targetSet)
                {
                    p.WriteDword(DgroupLayout.Target, money.Target);
                    host.Core.Set(DgroupLayout.Target, money.Target);
                }
                money.Apply(host.Core, lastWeek, lastStep, SetBoth);
            }
            if (endBy == EndBy.Target && !targetSet && lastWeek == endWeek - 1 && lastStep > EndCheckStep.Call)
            {
                m.Mem.Write16(p.Dgroup, DgroupLayout.Target, 0);
                m.Mem.Write16(p.Dgroup, DgroupLayout.Target + 2, 0);
                host.Core.Set(DgroupLayout.Target, 0u);
                targetSet = true;
            }
            if (endBy == EndBy.F10 && !f10Down && lastWeek == endWeek && lastStep == WeekSteps.HarvestCall)
            {
                Key(p, EndCheck.EndKey, where);
                f10Down = true;
            }
            if (f10Down && !f10Up && host.GameOver)
            {
                Key(p, (byte)(EndCheck.EndKey | 0x80), where);
                f10Up = true;
            }
            // the human: one key every KeyEvery frames, held KeyHold frames; none pressed while the end screens run up to their
            // key wait (as in EndingFrameHarness), the next one ends them; in a robot game of computers only none at all (its
            // taken-over seat plays only in call 18)
            bool endScreens = host.GameOver && host.Screens.Ending?.Current is EndingStep { Polls: 0 };
            var phase = host.Robots;
            if (robots is not null && phase is not null && lastStep == WeekSteps.RobotCall && phase.Played > 0)
            {
                // the frames of the battle part counted from its first (as RobotPhaseFrameHarness), a new walker per phase
                if (phase.Played != played)
                {
                    played = phase.Played;
                    battleFrame = -1;
                    loopEnded = false;
                    walker = new RobotPhaseFrameHarness.ExitWalker(0, robots.Fight);
                }
                if (phase.Parts.Count > 0 && phase.Parts[^1].Part == Traders.Core.Robots.Phase.RobotPhasePart.Battle) battleFrame++;
            }
            if (robots?.TakeOver is int seat && phase is not null)
            {
                // the seat taken over from the battle to the end of call 18 on both sides (robot bought and placed by the computer)
                if (taken is null && lastStep == WeekSteps.RobotCall && phase.Parts is [.., (Traders.Core.Robots.Phase.RobotPhasePart.Battle, _)])
                {
                    taken = (p.ReadByte((ushort)(ControlReader.IsComputer + seat)), p.ReadByte((ushort)(ControlReader.ControlType + seat)));
                    SetBoth(ControlReader.IsComputer + seat, 0);
                    SetBoth(ControlReader.ControlType + seat, 4);
                    walker = new RobotPhaseFrameHarness.ExitWalker(seat, robots.Fight);
                    takeOvers++;
                }
                else if (taken is { } was && lastStep != WeekSteps.RobotCall)
                {
                    SetBoth(ControlReader.IsComputer + seat, was.IsComputer);
                    SetBoth(ControlReader.ControlType + seat, was.Control);
                    taken = null;
                }
            }
            if ((human || taken is not null) && robots is not null && lastStep == WeekSteps.RobotCall && walker is not null)
            {
                // the human in the robot phase: to the exit of the shop, the lineup, the battle as robots.Fight
                if (held is { } h)
                {
                    Key(p, (byte)(h | 0x80), where);
                    held = null;
                }
                var ds = new Dgroup(p.DataSegment()[..DgroupLayout.Size]);
                // Esc from frame EscAt of the battle on instead of the other keys, until the loop has ended (0EDE:00C9, the last
                // frame 21FD:0665 follows), so that no key is down when call 18 returns
                var want = new HashSet<byte>();
                if (robots.Fight?.EscAt is int esc && battleFrame >= esc)
                {
                    if (!loopEnded) want.Add(EscKey);
                }
                else if (walker.Key(ds, flips, frame, battleFrame) is { } wk) want.Add(wk);
                // one key event per frame (the host counts at most one make per frame as the original's last make DS:1158)
                if (robotDown.Except(want).FirstOrDefault() is var up and not 0)
                {
                    KeyAtRetrace(p, (byte)(up | 0x80));
                    robotDown.Remove(up);
                }
                else if (want.Except(robotDown).FirstOrDefault() is var down and not 0)
                {
                    KeyAtRetrace(p, down);
                    robotDown.Add(down);
                }
            }
            else if (robotDown.Count > 0)
            {
                foreach (byte k in robotDown) KeyAtRetrace(p, (byte)(k | 0x80));
                robotDown.Clear();
            }
            else if (frame % KeyEvery == 0 && !endScreens && (human || robots is null))
            {
                held = HumanCycle[frame / KeyEvery % HumanCycle.Length];
                Key(p, held.Value, where);
            }
            else if (held is { } k && frame % KeyEvery == KeyHold)
            {
                Key(p, (byte)(k | 0x80), where);
                held = null;
            }
            var keys = m.Mem.ReadBlock(p.Dgroup, DgroupLayout.KeyState, 0x80);
            f++;
            int issued = stub.Executed.Count;
            host.Frame(f, [.. Enumerable.Range(0, keys.Length).Where(sc => keys[sc] != 0).Select(sc => (byte)sc)]);
            if (lastStep == WeekSteps.StationsCall)
                clicks += stub.Executed.Skip(issued).Count(c => c is { Kind: SoundCommandKind.Effect, Bx: 0x16 });
        }
        Assert.True(ended);
        Assert.True(keyWait, "the original did not wait for a key at the end screens");
        Assert.True(endBy != EndBy.Target || targetSet, "target not set");
        Assert.True(endBy != EndBy.F10 || f10Up, "F10 not pressed and released");
        Assert.True(host.GameOver || host.MenuReturn is { Returns: 1 });

        // the teardown 1777:018C: data segment and picture as there (the host has ended or gone back to the menu in its frame)
        string at = "teardown 1777:018C";
        if (!returnToMenu)
        {
            CompareDataSegment(p, host, compared, at);
            HostPictures.CompareShown(p, host, at);
        }
        // the sound part of the teardown (218B:0153, 21A7:0043) and the program's exit: every command equal
        m.Run(4_000_000_000, mm => mm.Exited);
        Assert.True(m.Exited, "original did not exit after its teardown");
        var original = sound.Commands().Select(c => OriginalSoundRecorder.Comparable(c, m.LoadSegment)).ToList();
        var port = stub.Executed.Select(c => OriginalSoundRecorder.Comparable(c, 0)).ToList();
        Assert.True(original.SequenceEqual(port), $"sound commands at the exit: original {original.Count}, host {port.Count}; " +
            $"original tail {string.Join(", ", original.TakeLast(6))} | host tail {string.Join(", ", port.TakeLast(6))}");
        return new Outcome(host, p, frames, clicks, original.Count, battles, moves, takeOvers);
    }

    /// <summary>The commands issued since <paramref name="done"/> are equal on both sides; returns the number compared.</summary>
    private static int CompareSound(OriginalSoundRecorder sound, StubSoundHost stub, int done, string where)
    {
        var original = sound.Commands();
        var port = stub.Executed;
        for (int i = done; i < Math.Max(original.Count, port.Count); i++)
        {
            if (i >= original.Count || i >= port.Count)
                Assert.Fail($"{where}: sound command {i}: original {string.Join(", ", original.Skip(i - 2).Take(8))} | host {string.Join(", ", port.Skip(i - 2).Take(8))}");
            var a = OriginalSoundRecorder.Comparable(original[i], LoadSegment(original[i], port[i]));
            var b = OriginalSoundRecorder.Comparable(port[i], 0);
            Assert.True(a == b, $"{where}: sound command {i}: original {a}, host {b}");
        }
        return original.Count;
    }

    /// <summary>The name's segment of function 00h is the original's DS (relocated) and the host's DGROUP value: compared relative.</summary>
    private static ushort LoadSegment(SoundCommand original, SoundCommand port) =>
        original is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Load } ? (ushort)(original.Bx - port.Bx) : (ushort)0;

    /// <summary>Data segment ranges compared at every retrace: all but the loader's bytes and <see cref="ProgramHostTests.Ignored"/>.</summary>
    private static (int Offset, int Length)[] ComparedRanges(HashSet<int> loaded)
    {
        var skip = new bool[DgroupLayout.Size];
        foreach (int i in loaded) skip[i] = true;
        foreach (var (o, l) in ProgramHostTests.Ignored)
            for (int i = o; i < o + l && i < skip.Length; i++) skip[i] = true;
        var ranges = new List<(int, int)>();
        for (int i = 0; i < skip.Length;)
        {
            if (skip[i]) { i++; continue; }
            int a = i;
            while (i < skip.Length && !skip[i]) i++;
            ranges.Add((a, i - a));
        }
        return [.. ranges];
    }

    /// <summary>Diagnostics: the first compared data segment bytes that differ (offset original/host).</summary>
    private static string Differing(OriginalProgram p, ProgramHost host, (int Offset, int Length)[] compared)
    {
        var original = p.Machine.Mem.ReadBlock(p.Dgroup, 0, DgroupLayout.Size);
        var diffs = compared.SelectMany(r => Enumerable.Range(r.Offset, r.Length)).Where(i => original[i] != host.Core.Bytes[i]).Take(40);
        return string.Join(" ", diffs.Select(i => $"{i:X4}:{original[i]:X2}/{host.Core.Bytes[i]:X2}"));
    }

    private static void CompareDataSegment(OriginalProgram p, ProgramHost host, (int Offset, int Length)[] compared, string where)
    {
        var original = p.Machine.Mem.ReadBlock(p.Dgroup, 0, DgroupLayout.Size);
        foreach (var (o, l) in compared)
        {
            var a = original.AsSpan(o, l);
            var b = host.Core.Bytes.AsSpan(o, l);
            int k = a.CommonPrefixLength(b);
            if (k >= l) continue;
            int from = Math.Max(0, o + k - 4), n = Math.Min(12, DgroupLayout.Size - from);
            Assert.Fail($"{where}: DS:{o + k:X4} original {a[k]:X2}, host {b[k]:X2} (from DS:{from:X4} original " +
                $"{Convert.ToHexString(original, from, n)}, host {Convert.ToHexString(host.Core.Bytes, from, n)})");
        }
    }

    /// <summary>
    /// A key event in the original at the end of its retrace wait (0D73:00F7), where the host takes the key table for its next
    /// frame: the keyboard interrupt runs before the game goes on, so both sides read the new state from the same frame on.
    /// </summary>
    /// <summary>
    /// A key event in the original as its keyboard handler 27C6:0043 makes it (make: DS:1158 = scancode, DS:115D + 1, table entry 1;
    /// break: table entry 0), written at the end of its retrace wait. Used for the keys of the robot phase, which change every
    /// few frames: a scancode through the RefEmu's keyboard controller (10 ms apart, IRQ 1) can reach the original only after the
    /// battle's Esc check 0EDE:004A of the frame or after its next retrace.
    /// </summary>
    private static void KeyAtRetrace(OriginalProgram p, byte scancode)
    {
        byte sc = (byte)(scancode & 0x7F);
        if ((scancode & 0x80) != 0)
        {
            p.WriteByte((ushort)(DgroupLayout.KeyState + sc), 0);
            return;
        }
        p.WriteByte(KeyStateTable.LastMakeOffset, sc);
        p.WriteByte(KeyStateTable.MakeCountOffset, (byte)(p.ReadByte(KeyStateTable.MakeCountOffset) + 1));
        p.WriteByte((ushort)(DgroupLayout.KeyState + sc), 1);
    }

    private static void Key(OriginalProgram p, byte scancode, string where)
    {
        var m = p.Machine;
        ushort at = (ushort)(DgroupLayout.KeyState + (scancode & 0x7F));
        byte want = (byte)((scancode & 0x80) == 0 ? 1 : 0);
        ushort retrace = p.Segment(RetraceSegment);
        m.ScheduleScancode(m.Seconds, scancode);
        m.Run(200_000, mm => (mm.Mem.Read8(p.Dgroup, at) != 0 ? 1 : 0) == want || (mm.Cpu.Cs == retrace && mm.Cpu.IP == RetraceEntry));
        Assert.True((m.Mem.Read8(p.Dgroup, at) != 0 ? 1 : 0) == want, $"{where}: key {scancode:X2} not taken by the keyboard handler before the next retrace");
    }

    private sealed class NoSaveFile : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;

        public bool SaveGame(Dgroup state) => false;
    }
}
