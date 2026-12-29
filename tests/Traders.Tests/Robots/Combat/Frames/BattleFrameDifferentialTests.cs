using Xunit.Abstractions;
using B = Traders.Tests.Robots.Combat.Frames.BattleFrameHarness;
using H = Traders.Tests.Robots.Phase.RobotPhaseFrameHarness;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Frames;

/// <summary>
/// The whole battle picture in lockstep with the original along the conditional paths (lane kampfbild, #360; finding
/// docs/routines/0EDE_0009_kampf.md): battles of call 18 from the entry of 0EDE:0009 of the default game to the return of
/// 0535:06CE, frame by frame (<see cref="B"/>: data segment, DS:10D2, random calls, frame counter, picture). A human (control
/// type 4) hunts the computers (<see cref="Hunter"/>), so that the conditional random calls of the battle occur in their
/// natural order: AI answers to hits (150F:1774, 0C7E), target search without a common target (18F1), damage (0EDE:16D2),
/// mines and explosions (189C, 1B83), sparks (1FC3), the end of a laser's range (12E8 → 1E7E:0E21). Together the cases reach
/// all 14 random call sites of the R11 battle routines. Further cases: the pause 21FD:0245 (key P, busy loops without a retrace)
/// a field action 1E7E:09FD with its animation 1E7E:0BCA and the end of the battle by the flash 0EDE:1D7E in regular
/// play. Expected values come only from the RefEmu.
/// </summary>
public class BattleFrameDifferentialTests(ITestOutputHelper output)
{
    private const int FieldActions = 0x377C, MineMarksX = 0x43FE, MineMarksY = 0x441A;
    private const byte PauseKey = 0x19;

    /// <summary>A robot as the R11 scene cases give the humans: parts 59, 100 shots, rockets as given.</summary>
    private static (int, byte[])[] Robot(int p, byte rockets) =>
        [(L.RobotParts + 6 * p, [59, 59, 59, 59, 59, 59]), (L.Robot376C + 4 * p, [100, 0, rockets, 0])];

    /// <summary>
    /// The hunt: every robot strong (the computers without rockets, so that a threatened computer answers with the laser,
    /// 150F:0C7E), every seat with 20 mines and seven marks spread over the field (the computers of these games buy none).
    /// </summary>
    private static (int, byte[])[] Hunt(int human)
    {
        var set = new List<(int, byte[])>();
        for (int p = 0; p < 4; p++)
        {
            set.AddRange(Robot(p, p == human ? (byte)5 : (byte)0));
            set.Add((L.Robot2EF8 + 2 * p, [20, 0]));
            set.Add((MineMarksX + 7 * p, [5, 12, 20, 5, 12, 20, 12]));
            set.Add((MineMarksY + 7 * p, [5, 5, 5, 12, 12, 12, 20]));
        }
        return [.. set];
    }

    private static readonly string[] CommonTarget = ["150F:00DA"];

    /// <summary>0EDE:13D0 – a laser hit a base (136C sets bit 1 of DS:37C7); 0EDE:1872 – a robot without shots back at its start.</summary>
    private const string FlashSet = "0EDE:13D0", BackToStart = "0EDE:1872";

    private static B.Case Case(string plan) => plan switch
    {
        // seat 1 hunts and flees after each shot; no common target (004C ends after random(4) at 00CC): all sites but 00DA
        "hunt" => new(H.Cycle1, 1, [(1, 4)], Hunt(1), [new Hunter(1, 4, [0, 2, 3], 200, flee: 300)], EscAt: 1850),
        // the same with the goal DS:08F4 = 0: 004C skips random(4) and draws the common target (00DA)
        "target" => new(H.Cycle2, 2, [(1, 4)], [.. Hunt(1), (L.Target, [0, 0, 0, 0])], [new Hunter(1, 4, [0, 2, 3], 200, flee: 300)],
            EscAt: 1000),
        // seat 0 enters the field and pauses (P held two frames, 30 frames released, P again three frames): busy loops 21FD:0245
        "pause" => new(H.Cycle2, 2, [(0, 4)], Robot(0, 0),
            [new Driver(0, 4, [Driver.Enter, Driver.Hold(null, 20), Driver.Hold(PauseKey, 2), Driver.Hold(null, 30),
                Driver.Hold(PauseKey, 3), Driver.Hold(null, 5)])], EscAt: 300),
        // week 3 of cycle 2 has holes in the plan DS:4478: seat 0 (three field actions) drives one cell down from its start to
        // the block (0, 1), faces down and holds fire 55 passes: 0548 → 09EA → 1E7E:09FD fills the holes (0, 2…4)
        "field" => new(H.Cycle2, 3, [(0, 4)], [.. Robot(0, 0), (FieldActions, [3])],
            [new Driver(0, 4, [Driver.Enter, Driver.FaceAxis(0, 1), Driver.DriveUntil((_, y) => y >= 5), Driver.Hold(null, 4),
                .. Driver.Fire(110), Driver.Hold(null, 60)])], EscAt: 600, Watch: ["1E7E:0BB5"]),
        // seat 0 with its last laser shot drives down to the start cell (3, 22) of seat 3 until x + y = 248 px, faces down left
        // and fires: the shot runs along the cell corners (3, 22) → (2, 23) into the base of seat 3 (cell value 5) within 16
        // steps (0EDE:11DA → 136C sets bit 1 of DS:37C7, the flash 1D7E); without shots left 0C0D sends the robot to its start
        // (1851, mode 0Fh), where it leaves (up). Seat 3 is a second human who leaves at once: a computer owner of the base would
        // answer the intruder in its quarter (150F:06E4 every 50 passes, 18A0 → 1BFE: DS:40E7 is 0 with five shots or fewer)
        // and stay in the field. The computers leave in the first pass (no target in week 2 of cycle 2), so the flash outlasts
        // DS:3488.
        "flash" => new(H.Cycle2, 2, [(0, 4), (3, 3)], [(L.RobotParts, [59, 59, 59, 59, 59, 59]), (L.Robot376C, [1, 0, 0, 0])],
            [new Driver(0, 4, [Driver.Enter, Driver.Face(8), Driver.DriveTo((x, y) => x / 10 + y / 10 >= 248), Driver.Hold(null, 2),
                Driver.Face(10), Driver.Hold(null, 2), .. Driver.Fire(3), Driver.Leave, Driver.Hold(null, 60)]),
             new Driver(3, 3, Driver.WaitUntil(d => (d.U8(L.BattleAlive) & 8) != 0), Driver.Leave)],
            EscAt: 2500, Watch: [FlashSet, BackToStart]),
        // seat 0 drives alone in the field with loot (oracle state: four wares, money), the computers have left
        "last human" => new(H.Cycle2, 2, [(0, 4)], Robot(0, 0),
            [new Driver(0, 4, [Driver.Enter, Driver.Hold(null, 40), Driver.DriveUntil((_, y) => y >= 5), Driver.Hold(null, 10_000)])],
            Inject: [.. Loot(0, 200)]),
        // the human leaves at once; computer 2, which has left too, is put back into the field with loot: the last one is a computer
        "last computer" => new(H.Cycle2, 2, [(0, 4)], [.. Robot(0, 0), .. Robot(2, 0)], [new Driver(0, 4, Driver.WaitUntil(d => (d.U8(L.BattleAlive) & 1) != 0), Driver.Leave)],
            Inject: [(200, L.BattleAlive, [4]), (200, L.RobotPhaseMode + 2, [0x10]), .. Loot(2, 200)]),
        _ => throw new ArgumentOutOfRangeException(nameof(plan)),
    };

    private static readonly short[] LootWares = [3, 0, 2, 998];

    private const short LootMoney = 777;

    /// <summary>The loot of a robot as 0EDE:1C2D credits it: DS:3D22 (four wares) and DS:4BDA (money), set at the end of a frame.</summary>
    private static (int, int, byte[])[] Loot(int p, int frame) =>
        [(frame, L.Robot3D22 + 8 * p, [.. LootWares.SelectMany(BitConverter.GetBytes)]), (frame, L.Robot4BDA + 2 * p, BitConverter.GetBytes(LootMoney))];

    private void Log(string plan, B.Result r)
    {
        output.WriteLine($"{plan}: {r.Retraces} retraces, {r.Polls} polls, {r.Draws} draws, {r.Pictures} pictures ({r.Distinct} distinct), " +
                         $"end {r.EndedBy}");
        foreach (string s in B.Sites)
            output.WriteLine($"  {s}: {r.BySite.GetValueOrDefault(s)} (first in frame {r.FirstFrame.GetValueOrDefault(s)})");
        foreach (var w in r.Watched) output.WriteLine($"  {w.Key} entered {w.Value} times");
    }

    /// <summary>
    /// The battle with a hunting human to Esc, in lockstep with the picture; the random call sites reached are named (#360).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009
    // [DIFFERENTIAL] 0EDE:16D2
    // [DIFFERENTIAL] 0EDE:1B83
    // [DIFFERENTIAL] 150F:0C7E
    // [DIFFERENTIAL] 150F:1774
    // [DIFFERENTIAL] 150F:18F1
    // [DIFFERENTIAL] 150F:004C
    [GameDataTheory]
    [InlineData("hunt")]
    [InlineData("target")]
    public void Random_order_matches_the_original_on_every_path(string plan)
    {
        var r = B.Run(Case(plan));
        Log(plan, r);
        Assert.Equal("3D48", r.EndedBy);
        Assert.True(r.Pictures > 900, "the battle was hardly drawn");
        var expected = plan == "hunt" ? B.Sites.Except(CommonTarget) : CommonTarget;
        foreach (string s in expected) Assert.True(r.BySite.GetValueOrDefault(s) > 0, $"{plan}: random call site {s} not reached");
        Assert.Empty(r.BySite.Keys.Except(B.Sites));
    }

    /// <summary>The pause 21FD:0245 (key P) in a running battle: busy loops without a retrace, frame for frame.</summary>
    // [DIFFERENTIAL] 21FD:0245
    [GameDataFact]
    public void Pause_matches_the_original()
    {
        var r = B.Run(Case("pause"));
        Log("pause", r);
        Assert.Equal("3D48", r.EndedBy);
        Assert.True(r.Polls >= 30, "no pause");
    }

    /// <summary>A field action 1E7E:09FD and its animation 1E7E:0BCA started by a human in regular play (not an oracle state).</summary>
    // [DIFFERENTIAL] 1E7E:09FD
    // [DIFFERENTIAL] 1E7E:0BCA
    [GameDataFact]
    public void Field_action_matches_the_original()
    {
        var r = B.Run(Case("field"));
        Log("field", r);
        Assert.Equal("3D48", r.EndedBy);
        Assert.Equal(1, r.Watched["1E7E:0BB5"]);
    }

    /// <summary>
    /// The battle ended by the flash 0EDE:1D7E in regular play (not an oracle state): a human's last laser shot hits a base,
    /// the robot returns to its start and leaves, and the loop of 0009 runs on only for bit 1 of DS:37C7.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:136C
    // [DIFFERENTIAL] 0EDE:1D7E
    [GameDataFact]
    public void Flash_end_matches_the_original()
    {
        var r = B.Run(Case("flash"));
        Log("flash", r);
        Assert.Equal("37C7", r.EndedBy);
        Assert.Equal(1, r.Watched[FlashSet]);
        Assert.Equal(1, r.Watched[BackToStart]);
    }

    /// <summary>
    /// #517: K through the host's <see cref="Traders.App.Deviations.EndBattleKey"/> in the port, Esc in the original, from the same frame on, with one loaded
    /// robot left in the field: frame by frame the same to the return of 0535:06CE – cash DS:3CD2, stock DS:3CF4, random state and the
    /// rest of the data segment, picture –, and the loot is credited. The press lasts one frame and falls on either retrace of a pass. Counter-checks
    /// (local), red: Esc for one frame only; the mode DS:43B2 or the shots not looked at (EndBattleKeyTests).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0009
    // [DIFFERENTIAL] 0EDE:1C2D
    [GameDataTheory]
    [InlineData("last human", 0, 300)]
    [InlineData("last human", 0, 301)]
    [InlineData("last computer", 2, 210)]
    [InlineData("last computer", 2, 211)]
    public void K_ends_the_battle_where_Esc_ends_it_in_the_original(string plan, int seat, int frame)
    {
        bool compared = false;
        var r = B.Run(Case(plan) with { EscAt = frame, EndKey = 1, AtEnd = (first, last) =>
        {
            compared = true;
            for (int w = 0; w < 4; w++)
                Assert.Equal(Math.Min(999, first.S16(L.Stock + 8 * seat + 2 * w) + LootWares[w]), last.S16(L.Stock + 8 * seat + 2 * w));
            Assert.Equal(first.U32(L.Cash + 4 * seat) + (uint)LootMoney, last.U32(L.Cash + 4 * seat));
        } });
        Log(plan, r);
        Assert.True(compared);
        Assert.Equal("3D48", r.EndedBy);
        Assert.InRange(r.Retraces, frame + 2, frame + 6);
    }

    /// <summary>
    /// Counter-tests: the original's two draws of an explosion (0EDE:1BF3, 1C0B) used the other way round, and a port whose
    /// pause does nothing – both must turn red.
    /// </summary>
    [GameDataFact]
    public void Mutations_are_caught()
    {
        foreach (var (plan, mutation) in new (string, B.Mutation)[] { ("hunt", B.Mutation.SwapExplosionDraws), ("pause", B.Mutation.NoPause) })
        {
            // the explosion's draws place only its picture (1E7E:0E21), so that case is caught by the picture
            var c = Case(plan) with { Mutate = mutation, Picture = plan == "hunt" };
            if (plan == "hunt") c = c with { EscAt = 500 };
            Xunit.Sdk.XunitException? e = null;
            try
            {
                B.Run(c);
            }
            catch (Xunit.Sdk.XunitException x)
            {
                e = x;
            }
            Assert.True(e is not null, $"{plan} {mutation}: not caught");
            output.WriteLine($"{plan} {mutation}: {e.Message.Split('\n')[0]}");
        }
    }
}
