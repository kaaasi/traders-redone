using Traders.App;
using Traders.Core;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Menus;
using Traders.Tests.Phases;
using Traders.Tests.Startup;

namespace Traders.Tests.App;

/// <summary>
/// #296 (R10S-1): the new game after the settings menu (F7) in the host against the RefEmu, from the program start to the
/// week report of week 0 (call 3), with four computers. Keys as in the whole-game probe of #275: F7 at the second pass of
/// the main menu loop (192D:0345), F2 four times (target 10000), RETURN leaves the settings, RETURN starts the game; or F7
/// and the two RETURNs alone. Finding docs/routines/192D_0007_menues.md ("Einstellungsmenü und Rechenzeit"): the keys are
/// timed in retrace waits (0D73:00D3) on both sides, as in <see cref="HostMenuPictureDifferentialTests"/>; then the number
/// of main menu passes (random(1) at 192D:0345), the random state DS:10D2 at 1777:0175 (before 0E31:0003), the land
/// quality DS:45DA and the whole data segment at call 3 are the original's. Timed in wall-clock time instead (the probe's
/// ScheduleKey at a fixed number of 1/70 s), the original's redraw of the main menu after the settings (192D:0A20 → 00C5)
/// costs computing time the port does not have: the original makes fewer passes before the start RETURN, enters
/// 0E31:0003 with another random state and draws another land.
/// Expected values come only from the RefEmu.
/// </summary>
// [DIFFERENTIAL] 192D:0A05 (settings menu, then 192D:00C5 and the main loop up to the new game 0E31:0003)
public sealed class HostSettingsNewGameDifferentialTests
{
    private static string Dir => TestGameData.DosDir;

    /// <summary>Program step of the new game 0E31:0003 (call site 1777:0175).</summary>
    private const int NewGameStep = 9;

    private const ushort Seg192D = 0x192D, SegRetrace = 0x0D73, RetraceEntry = 0x00D3, RetraceEnd = 0x00F7;

    /// <summary>A key pressed at the end of retrace <c>At</c> counted from the second main menu pass.</summary>
    private sealed record Press(int At, byte Key);

    /// <summary>Retraces a key is held (the menus poll once per pass of two retraces) unless the menu waits for its release.</summary>
    private const int Hold = 6;

    /// <summary>The probe's keys (HostWholeGameFrameDifferentialTests.LowestTargetKeys, start RETURN at 260).</summary>
    private static readonly Press[] LowestTarget =
    [
        new(0, MenuKeys.F7), new(80, MenuKeys.F2), new(100, MenuKeys.F2), new(120, MenuKeys.F2), new(140, MenuKeys.F2),
        new(180, MenuKeys.Enter), new(260, MenuKeys.Enter),
    ];

    private static readonly Press[] SettingsOnly = [new(0, MenuKeys.F7), new(180, MenuKeys.Enter), new(260, MenuKeys.Enter)];

    public static TheoryData<string> Scenarios => new(["lowest-target", "settings-only"]);

    private static Press[] Keys(string scenario) => scenario == "lowest-target" ? LowestTarget : SettingsOnly;

    /// <summary>
    /// What a side leaves at call 3 of week 0. <c>PassRetraces</c>: for every main menu pass from the second on, the retrace
    /// waits since the second pass (the pass's random(1) at 192D:0345 comes before the next wait, so the host frame that makes
    /// it starts at the same count), i.e. the retrace beat of the settings menu, its redraw and the passes after it
    /// exactly (#307: the pass count alone leaves up to two retraces unseen).
    /// </summary>
    private sealed record Outcome(byte[] Ds, uint SeedAtNewGame, uint Seed, int PassesAfterAnchor, int[] PassRetraces);

    /// <summary>
    /// [DIFFERENTIAL] 192D:0A05 – keys timed in retraces: passes, random state before 0E31:0003, land quality and the data
    /// segment at the week report equal (before #296 was traced, the probe saw DS:45DE original 00, host 02 here). The retrace
    /// beat is exact: the retraces at every main menu pass are the original's, so a retrace more or less in the settings menu
    /// or its redraw shows (#307; a pass lasts two retraces, so the pass count alone did not).
    /// </summary>
    [GameDataTheory]
    [MemberData(nameof(Scenarios))]
    public void New_game_after_the_settings_menu_has_the_original_land(string scenario)
    {
        var presses = Keys(scenario);
        var (original, compared) = RunOriginal(presses, wallClock: false);
        var host = RunHost(presses);
        Assert.Equal(original.PassesAfterAnchor, host.PassesAfterAnchor);
        Assert.True(original.PassRetraces.SequenceEqual(host.PassRetraces),
            $"{scenario}: retraces at the main menu passes since pass 2: original [{string.Join(", ", original.PassRetraces)}], " +
            $"host [{string.Join(", ", host.PassRetraces)}]");
        Assert.True(original.SeedAtNewGame == host.SeedAtNewGame,
            $"{scenario}: DS:10D2 at 0E31:0003 original {original.SeedAtNewGame:X8}, host {host.SeedAtNewGame:X8}");
        Assert.True(original.Ds.AsSpan(DgroupLayout.FieldQuality, 54).SequenceEqual(host.Ds.AsSpan(DgroupLayout.FieldQuality, 54)),
            $"{scenario}: land quality original {Convert.ToHexString(original.Ds, DgroupLayout.FieldQuality, 54)}, " +
            $"host {Convert.ToHexString(host.Ds, DgroupLayout.FieldQuality, 54)}");
        Assert.Equal(original.Seed, host.Seed);
        if (scenario == "lowest-target") Assert.Equal(10_000u, BitConverter.ToUInt32(host.Ds, DgroupLayout.Target));
        foreach (var (o, l) in compared)
        {
            int k = original.Ds.AsSpan(o, l).CommonPrefixLength(host.Ds.AsSpan(o, l));
            if (k < l) Assert.Fail($"{scenario}: DS:{o + k:X4} original {original.Ds[o + k]:X2}, host {host.Ds[o + k]:X2}");
        }
    }

    /// <summary>
    /// The finding of #296 reproduced (counter-check of the test above, cause in 192D_0007_menues.md): the same keys timed in
    /// wall-clock time on the original's side, as the probe of #275 schedules them. The original spends computing time in the
    /// redraw after the settings, so it makes fewer main menu passes (random(1)) before the start RETURN than the host, enters
    /// 0E31:0003 with another random state and draws another land (in the probe DS:10D2 is equal again at call 3: the draws
    /// of 0E31:0379 until a field of quality 3 is hit happened to absorb the offset). Asserts the deviation, so it turns red when the probe's
    /// way of timing no longer shows it.
    /// </summary>
    [GameDataFact]
    public void Wall_clock_key_times_give_the_original_fewer_passes_and_another_land()
    {
        var (original, _) = RunOriginal(LowestTarget, wallClock: true);
        var host = RunHost(LowestTarget);
        Assert.True(original.PassesAfterAnchor < host.PassesAfterAnchor,
            $"passes original {original.PassesAfterAnchor}, host {host.PassesAfterAnchor}");
        Assert.NotEqual(original.SeedAtNewGame, host.SeedAtNewGame);
        Assert.False(original.Ds.AsSpan(DgroupLayout.FieldQuality, 54).SequenceEqual(host.Ds.AsSpan(DgroupLayout.FieldQuality, 54)));
    }

    /// <summary>
    /// The original up to call 3 of week 0; keys from the second main menu pass on, timed in retraces (written to the key table
    /// at the end of the retrace wait and released when the menu waits for the release, as in
    /// <see cref="HostMenuPictureDifferentialTests"/>) or in wall-clock time (<see cref="PcMachine.ScheduleKey"/>, 1/70 s per
    /// step, as the probe). Also returns the ranges compared (all but the loader's bytes and <see cref="ProgramHostTests.Ignored"/>).
    /// </summary>
    private static (Outcome Outcome, (int Offset, int Length)[] Compared) RunOriginal(Press[] presses, bool wallClock)
    {
        var p = OriginalProgram.Start(Dir, ProgramStartDifferentialTests.Options(ProgramStartDifferentialTests.ReferenceStart));
        var m = p.Machine;
        int passes = 0, retraces = 0, anchor = -1, anchorPasses = 0;
        var passRetraces = new List<int>();
        uint seedAtNewGame = 0;
        var down = new Dictionary<byte, int>();
        void SetKey(byte sc, byte v) => p.WriteByte((ushort)(DgroupLayout.KeyState + sc), v);
        ushort menu = p.Segment(Seg192D);
        m.AddCodeHook(menu, 0x0345, mm =>
        {
            passes++;
            if (passes < 2) return;
            if (passes > 2)
            {
                passRetraces.Add(retraces - anchor);
                return;
            }
            anchorPasses = passes;
            anchor = retraces;
            passRetraces.Add(0);
            if (wallClock)
                foreach (var press in presses) mm.ScheduleKey(mm.Seconds + 0.001 + press.At / 70.0, press.Key, Hold / 70.0);
        });
        m.AddCodeHook(p.Segment(SegRetrace), RetraceEntry, _ => retraces++);
        if (!wallClock)
        {
            m.AddCodeHook(p.Segment(SegRetrace), RetraceEnd, _ =>
            {
                if (anchor < 0) return;
                int r = retraces - 1 - anchor;
                foreach (var (k, until) in down.ToArray())
                    if (until <= r)
                    {
                        SetKey(k, 0);
                        down.Remove(k);
                    }
                foreach (var press in presses.Where(x => x.At == r))
                {
                    SetKey(press.Key, 1);
                    down[press.Key] = r + Hold;
                }
            });
            foreach (var (off, _) in MenuHarness.WaitEdges192D)
                m.AddCodeHook(menu, off, _ =>
                {
                    foreach (byte k in down.Keys) SetKey(k, 0);
                    down.Clear();
                });
        }
        ushort main = p.Segment(ProgramLoop.Segment);
        m.AddCodeHook(main, 0x0175, _ => seedAtNewGame = p.RandomState);
        // bytes the loader and the C start-up set before main: host values (as in ProgramHostTests)
        new RefEmuProgramOracle(p).RunToCallSite(ProgramLoop.Step(1));
        var image = ProgramSteps.InitialState(File.ReadAllBytes(TestGameData.Dos("T.EXE"))).Bytes;
        var atMain = p.DataSegment();
        var compared = ComparedRanges(Enumerable.Range(0, DgroupLayout.Size).Where(i => image[i] != atMain[i]).ToHashSet());

        ushort loop = p.Segment(WeekLoop.Segment), call3 = WeekLoop.Step(WeekSteps.ReportCall).Site;
        m.Run(40_000_000_000, mm => mm.Cpu.Cs == loop && mm.Cpu.IP == call3);
        Assert.True(m.Cpu.Cs == loop && m.Cpu.IP == call3 && p.Week == 0, "original did not reach call 3 of week 0");
        Assert.True(seedAtNewGame != 0, "original did not call 0E31:0003");
        // compared at the first retrace of the week report, as the whole-game probe compares its frame 0
        m.Run(1);
        m.Run(8_000_000_000, mm => mm.Cpu.Cs == p.Segment(SegRetrace) && mm.Cpu.IP == RetraceEntry);
        Assert.True(m.Cpu.Cs == p.Segment(SegRetrace) && m.Cpu.IP == RetraceEntry, "original: no retrace in the week report");
        return (new Outcome(p.DataSegment(), seedAtNewGame, p.RandomState, passes - anchorPasses, [.. passRetraces]), compared);
    }

    /// <summary>The host up to its week report of week 0; keys from the second pass on by its retraces (one frame each).</summary>
    private static Outcome RunHost(Press[] presses)
    {
        var (clock, _, _) = ProgramStartDifferentialTests.OriginalInputs(ProgramStartDifferentialTests.ReferenceStart,
            ProgramStartDifferentialTests.NoExtraKeys);
        var host = new ProgramHost(Dir, new RecordedClock([clock]), new NoSaveFile(), skipRobotPhase: true, returnToMenu: false,
            new StubSoundHost());
        int Passes() => host.Menu.Menu?.RandomCalls.Count(c => c.Argument == 1) ?? 0;
        var held = new Dictionary<byte, int>();
        int anchor = -1, passesAtAnchor = 0, passesAtStart = -1;
        var passRetraces = new List<int>();
        uint seedAtNewGame = 0;
        long f = 0;
        for (; ; f++)
        {
            Assert.True(f < 5000, "host did not reach the week report");
            int before = host.Retraces.Count, step = host.Machine.NextStep;
            uint seed = host.Core.U32(DgroupLayout.RandomSeed);
            var menuBefore = host.Menu.Menu;
            int callsBefore = menuBefore?.RandomCalls.Count ?? 0;
            host.Frame(f, held.Keys.ToArray());
            // the passes started in this frame (the second sets the anchor below): the retraces made before the frame
            while (anchor >= 0 && passRetraces.Count < Passes() - 1) passRetraces.Add(before - anchor);
            // the frame in which the menu (step 8) ends and the new game (step 9) runs: the seed before 0E31:0003 is the seed
            // before the frame advanced by the menu's random calls of this frame (every random(n), n ≠ 0, is one step of 21FD:01BA)
            if (passesAtStart < 0 && step <= NewGameStep && host.Machine.NextStep > NewGameStep)
            {
                Assert.NotNull(menuBefore);
                Assert.Same(menuBefore, host.Menu.Menu);
                passesAtStart = Passes();
                Assert.DoesNotContain(menuBefore.RandomCalls.Skip(callsBefore), c => c.Argument == 0);
                for (int i = callsBefore; i < menuBefore.RandomCalls.Count; i++) seed = unchecked(seed * OriginalRandom.Multiplier + 1u);
                seedAtNewGame = seed;
            }
            if (host.Machine.WeekMachine is { NextStep: WeekSteps.ReportCall, Status: PhaseStatus.Waiting }) break;
            int made = host.Retraces.Count - before;
            if (anchor < 0 && Passes() >= 2)
            {
                anchor = before;
                passesAtAnchor = 2;
                passRetraces.Add(0);
            }
            if (anchor < 0) continue;
            if (made == 0)
            {
                // a poll frame: the menu waits for the release of a handled key; without a key held a core wait that the scene
                // does not answer with a retrace (a retrace the original does not have) would pass here unseen (#307, M1)
                Assert.True(held.Count > 0, $"host frame {f}: a wait without a retrace and without a key held");
                // ... and only a key poll counts: with a key held, any other core wait (a retrace the scene does not answer, a
                // flip) would otherwise take the place of the poll and clear the key unseen (#341, review r11-sammel B-1, M1c/M1d)
                Assert.True(LastMenuWait(host) == MenuWait.Poll,
                    $"host frame {f}: a core wait without a retrace that is no key poll ({LastMenuWait(host)}), key held");
                held.Clear();
                continue;
            }
            int r = host.Retraces.Count - 1 - anchor;
            foreach (var (k, until) in held.ToArray())
                if (until <= r) held.Remove(k);
            foreach (var press in presses.Where(x => x.At == r)) held[press.Key] = r + Hold;
        }
        Assert.True(host.Machine.WeekMachine is { NextStep: WeekSteps.ReportCall, Status: PhaseStatus.Waiting, Week: 0 }, "host did not reach the week report");
        host.Frame(f + 1, []); // the first frame of the week report
        return new Outcome(host.Core.Bytes.ToArray(), seedAtNewGame, host.Core.U32(DgroupLayout.RandomSeed), passesAtStart - passesAtAnchor,
            [.. passRetraces]);
    }

    private static readonly System.Reflection.FieldInfo MenuRun = typeof(MainMenuProgramStep).GetField(
        "_run", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("MainMenuProgramStep._run is gone: adapt LastMenuWait (#341)");

    /// <summary>The wait the main menu yielded in the frame just run (the core does not publish it; test-only read of its coroutine).</summary>
    private static MenuWait LastMenuWait(ProgramHost host) =>
        ((IEnumerator<MenuWait>)(MenuRun.GetValue(host.Menu) ?? throw new InvalidOperationException("menu not started"))).Current;

    /// <summary>Data segment ranges compared: all but the loader's bytes and <see cref="ProgramHostTests.Ignored"/>.</summary>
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

    private sealed class NoSaveFile : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;

        public bool SaveGame(Dgroup state) => false;

        public bool CalibrationFailed(int stick, int step) => false;
    }
}
