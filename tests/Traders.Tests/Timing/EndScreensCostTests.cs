using Traders.Core;
using Traders.Core.Ending;
using Traders.Core.Field;
using Traders.Core.Pixels;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Ending;
using Traders.Tests.Phases;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the end check and the end screens 20B3:0005 (#429 A063, rechenzeit-folge part 4; finding
/// docs/routines/20B3_008E_ende.md): the whole routine in the RefEmu as in <see cref="EndScreensDifferentialTests"/> (output,
/// pages, sound, the report and the key wait stubbed with a far return; segment 20B3, 21FD:0620/0634, the field routines
/// 0609:1F2D/11E7/13C5/1FCC/1FE0/21BA, the game's drawing routines 0609:1ED9/1256/1879, 21AF:0412/045E/022B/00CA, 0825:06CB/07C4
/// and random() run in the original), the port's <see cref="EndCheck.Decide"/> and <see cref="EndScreens.Run"/> with a
/// <see cref="Traders.Core.Phases.LogicCost"/>. Between two consecutive recorded calls (the sound calls 21A7:0054, the pixel
/// reads and the traced object and border routines left out as points) the port charges exactly the instructions the
/// original executes, its stubs' far returns subtracted (the output counts those routines) and the port's sound effect
/// charges subtracted (the stub does not run the effect). States: a real game at the end check (weeks 0 and 3, target 0 or
/// F10) and set states (ties, all tied, display mode 2, the counters of the ranking at their limits).
/// </summary>
public class EndScreensCostTests
{
    private static readonly HashSet<string> NoPoint =
    [
        nameof(FieldEventKind.Sound), nameof(EndingEventKind.ReadPixel), nameof(FieldEventKind.ShowObject),
        nameof(EndingEventKind.HideObject), nameof(FieldEventKind.DrawBorder), nameof(FieldEventKind.PaletteColour),
        nameof(FieldEventKind.ObjectBuffers), nameof(FieldEventKind.ObjectImage), nameof(FieldEventKind.ResetObjectRestore),
    ];

    private static readonly Lazy<byte[][]> GameStates = new(() =>
    {
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        var states = new byte[4][];
        for (int week = 0; week < 4; week++)
        {
            Assert.True(p.RunToWeekStart(week, 900), $"week {week} not reached");
            Assert.True(p.RunToRoutine(EndScreensHarness.Seg, EndScreensHarness.Entry, 900), $"end check of week {week} not reached");
            states[week] = p.DataSegment();
        }
        return states;
    });

    // [DIFFERENTIAL] 20B3:0005 – instruction count between the calls of the whole end check (real game)
    // [DIFFERENTIAL] 20B3:069A – instruction count of the reveal (with 21FD:01BA and the pixel reads)
    [GameDataTheory]
    [InlineData(0, false, 1)]
    [InlineData(3, true, 6)]
    public void End_screens_cost_the_instructions_of_the_original_in_a_real_game(int week, bool f10, int seed)
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Mem.WriteBlock((uint)p.Dgroup << 4, GameStates.Value[week]);
        if (f10) p.WriteByte((ushort)(L.KeyState + EndCheck.EndKey), 1);
        else p.WriteDword((ushort)L.Target, 0);
        Check($"week {week}{(f10 ? " F10" : "")}", p, seed);
    }

    // [DIFFERENTIAL] 20B3:0863 – instruction count of the ranking (counters at their limits)
    // [DIFFERENTIAL] 20B3:008E – instruction count of the closing picture (ties, all tied)
    // [DIFFERENTIAL] 0825:07C4 – instruction count (weeks above 39)
    [GameDataTheory]
    [InlineData(new uint[] { 70_000, 70_000, 5, 5 }, 1, null, 12, 0)]
    [InlineData(new uint[] { 30_000, 30_000, 30_000, 30_000 }, 1, null, 13, 85)]
    [InlineData(new uint[] { 10, 20, 30, 40 }, 2, null, 16, 39)]
    [InlineData(new uint[] { 1_000, 2_000, 3_000, 4_000 }, 1, new short[] { 0x1EC, 1, 3, 1, 100, 1 }, 17, 40)]
    [InlineData(new uint[] { 4_000, 4_000, 2_000, 1_000 }, 1, new short[] { 0x43, 1, 2, 6, 99, 6 }, 19, 7)]
    [InlineData(new uint[] { 4_000, 3_000, 2_000, 1_000 }, 1, new short[] { 0x43, 0, 0xFF, 6, 99, 6 }, 22, 120)]
    public void End_screens_cost_the_instructions_of_the_original_in_set_states(uint[] wealth, short mode, short[]? counters,
        int seed, short week)
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        EndScreensDifferentialTests.SetWealth(p, wealth);
        p.WriteDword((ushort)L.Target, 0);
        p.WriteWord((ushort)Planting.CardMode, (ushort)mode);
        p.WriteWord((ushort)L.Week, (ushort)week);
        p.WriteDword((ushort)L.RandomSeed, (uint)(0x1357_9BDF * seed));
        if (counters is { } c)
        {
            p.WriteWord(EndScreens.Walk, (ushort)c[0]);
            p.WriteWord(EndScreens.BlinkTimer, (ushort)c[1]);
            p.WriteByte(EndScreens.BlinkStep, (byte)c[2]);
            p.WriteWord(EndScreens.Bow1, (ushort)c[3]);
            p.WriteWord(EndScreens.Drink, (ushort)c[4]);
            p.WriteWord(EndScreens.Bow2, (ushort)c[5]);
        }
        Check($"set {seed}", p, seed);
    }

    private static void Check(string label, OriginalProgram p, int seed)
    {
        p.Machine.Out8(0x21, 0xFF);
        var h = new EndScreensHarness(p, EndScreensDifferentialTests.Script(seed), costs: true);
        var before = p.DataSegment().AsSpan(0, L.Size).ToArray();
        h.Run();

        var d = new Dgroup(before);
        var random = new OriginalRandom(new RecordedClock([]), d.U32(L.RandomSeed));
        var recorder = new EndScreensRecorder(EndScreensDifferentialTests.Script(seed))
        {
            State = d,
            PixelReadCost = Traders.Core.Disasters.Catastrophes.PixelReadCost,
        };
        recorder.CountCosts();
        Assert.True(EndCheck.Decide(d, recorder.Cost), $"{label}: the port's decision does not end the game");
        foreach (var _ in EndScreens.Run(d, random, recorder, new EndingPage(new RulePage()))) { }

        Assert.Equal(h.Calls.Count, recorder.Calls.Count);
        for (int i = 0; i < h.Calls.Count; i++)
            Assert.True(h.Calls[i] == recorder.Calls[i], $"{label}: call {i}: original {h.Calls[i]}, port {recorder.Calls[i]}");
        var points = Enumerable.Range(0, h.Calls.Count).Where(i => !NoPoint.Contains(h.Calls[i][..h.Calls[i].IndexOf('(')])).ToList();
        var differ = new List<string>();
        long lastOriginal = h.EntryStamp, lastStubs = 0, lastPort = 0, lastSound = 0;
        string from = "entry 20B3:0005";
        foreach (int i in points)
        {
            long original = h.Stamps[i] - lastOriginal - (h.StubsBefore[i] - lastStubs);
            long port = recorder.Stamps[i] - lastPort - (recorder.SoundBefore[i] - lastSound);
            if (original != port) differ.Add($"{from} → {i} {h.Calls[i]}: original {original}, port {port}");
            (lastOriginal, lastStubs, lastPort, lastSound) = (h.Stamps[i], h.StubsBefore[i], recorder.Stamps[i], recorder.SoundBefore[i]);
            from = $"{i} {h.Calls[i]}";
        }
        Assert.True(differ.Count == 0, $"{label}: {differ.Count} of {points.Count} stretches differ: {string.Join("; ", differ.Take(12))}");
    }
}
