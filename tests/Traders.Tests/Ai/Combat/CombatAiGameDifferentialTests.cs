using Traders.Core;
using Traders.Core.Ai.Combat;
using Traders.Core.Menus;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using static Traders.Core.Ai.Combat.CombatAiLayout;

namespace Traders.Tests.Ai.Combat;

/// <summary>
/// The battle AI 150F on oracle states of real battles (<see cref="CombatAiStates"/>: two games, seven battles, computers and
/// humans, cycle 1 and 2, default IQ and IQ 0). Part 2: 004C, 06E4 and 07C2 (for each computer) called directly on captured
/// states and on variants of them (IQ, battle level, damaged robot, robot at the field edge), compared with the RefEmu as in
/// <see cref="CombatAiHarness"/>. Part 3, multi-round probe (AGENTS.md §5): in every captured frame of every battle the port of
/// 06E4 on the entry state must give the data segment the original had at the return of 06E4 in the running game (whole
/// DGROUP except the bytes of the timer and keyboard handlers, including DS:10D2), likewise 004C. Expected values come only
/// from the RefEmu.
/// </summary>
public class CombatAiGameDifferentialTests
{
    private static readonly Lazy<CombatAiHarness> Shared = new(() => new CombatAiHarness());

    private const int SampleEvery = 20;

    private static OriginalRandom Random(Dgroup d) => new(new RecordedClock([]), d.U32(DgroupLayout.RandomSeed));

    private static void AssertSame(string label, byte[] expected, Dgroup port)
    {
        for (int i = 0; i < DgroupLayout.Size; i++)
            if (expected[i] != port.Bytes[i] && !CombatAiStates.InterruptOwned(i))
                Assert.Fail($"{label}: DS:{i:X4} original {expected[i]:X2}, port {port.Bytes[i]:X2}");
    }

    // [DIFFERENTIAL] 150F:004C
    // [DIFFERENTIAL] 150F:06E4
    [GameDataFact]
    public void Battles_of_two_games_match_the_original_frame_by_frame()
    {
        var battles = CombatAiStates.All;
        int frames = 0, withHumans = 0, common = 0, long_ = 0;
        foreach (var b in battles)
        {
            var start = new Dgroup((byte[])b.StartEntry.Clone());
            var random = Random(start);
            CombatAi.StartBattle(start, random);
            start.Set(DgroupLayout.RandomSeed, random.Seed);
            AssertSame($"{b.Name}: 004C", b.StartExit, start);
            if (start.U8(CommonTarget) != 0xFF) common++;
            foreach (var (n, entry, exit) in b.Frames())
            {
                var d = new Dgroup(entry);
                var rnd = Random(d);
                CombatAi.ChooseMoves(d, rnd);
                d.Set(DgroupLayout.RandomSeed, rnd.Seed);
                AssertSame($"{b.Name}: 06E4 frame {n}", exit, d);
                frames++;
            }
            if (b.Humans.Length > 0) withHumans++;
            if (b.FrameChanges.Count >= 300) long_++;
        }
        Assert.Equal(7, battles.Count);
        Assert.True(long_ >= 5 && withHumans == 7 && common >= 1 && frames > 5000,
            $"battles with ≥ 300 frames {long_}, with humans {withHumans}, common target {common}, frames {frames}");
    }

    /// <summary>Every <see cref="SampleEvery"/>-th frame entry of every battle.</summary>
    private static IEnumerable<(string Label, byte[] Entry)> Samples() =>
        CombatAiStates.All.SelectMany(b => b.Frames().Where(f => f.Frame % SampleEvery == 0).Select(f => ($"{b.Name} frame {f.Frame}", f.Entry)));

    // [DIFFERENTIAL] 150F:004C
    [GameDataFact]
    public void StartBattle_matches_the_original_on_battle_entries_with_every_iq()
    {
        var h = Shared.Value;
        foreach (var b in CombatAiStates.All)
        for (int iq = -1; iq <= 3; iq++)
        foreach (byte all in new byte[] { 0, 1 })
        {
            var d = new Dgroup((byte[])b.StartEntry.Clone());
            d.Set(DgroupLayout.ComputerIq, (short)iq);
            d.Set(MenuLayout.AllComputers, all);
            h.Compare($"{b.Name}: 004C IQ {iq} all {all}", d, 0x004C, [], (x, rnd) => { CombatAi.StartBattle(x, rnd); return null; });
        }
    }

    // [DIFFERENTIAL] 150F:06E4
    // [DIFFERENTIAL] 150F:07C2
    [GameDataFact]
    public void Move_choice_matches_the_original_on_battle_frames_and_variants()
    {
        var h = Shared.Value;
        var calls = new Dictionary<ushort, int>();
        int states = 0;
        foreach (var (label, entry) in Samples())
        {
            foreach (var (variant, change) in Variants())
            {
                var d = new Dgroup((byte[])entry.Clone());
                change(d);
                h.Calls.Clear();
                h.Compare($"{label} {variant}: 06E4", d, 0x06E4, [], (x, rnd) => { CombatAi.ChooseMoves(x, rnd); return null; });
                for (byte p = 0; p < 4; p++)
                {
                    if (d.U8(DgroupLayout.IsComputer + p) != 1) continue;
                    var e = new Dgroup((byte[])d.Bytes.Clone());
                    e.Set(DgroupLayout.ActivePlayer, p);
                    h.Compare($"{label} {variant}: 07C2 player {p}", e, 0x07C2, [], (x, rnd) => { CombatAi.Dispatch(x, rnd); return null; });
                }
                foreach (var (k, v) in h.Calls) calls[k] = calls.GetValueOrDefault(k) + v;
                states++;
            }
        }
        Assert.True(states > 500, $"only {states} states");
        string reached = string.Join(", ", calls.OrderBy(c => c.Key).Select(c => $"{c.Key:X4} {c.Value}"));
        foreach (ushort e in new ushort[] { 0x07C2, 0x0964, 0x100B, 0x12CF, 0x11E9 })
            Assert.True(calls.GetValueOrDefault(e) >= 20, $"150F:{e:X4} reached only {calls.GetValueOrDefault(e)} times ({reached})");
    }

    /// <summary>The captured state and variants: battle levels shifted, robots damaged (parts low, no ammunition), robots at the field edge.</summary>
    private static IEnumerable<(string, Action<Dgroup>)> Variants()
    {
        yield return ("as captured", _ => { });
        yield return ("battle level +2/−2", d =>
        {
            for (int p = 0; p < 4; p++)
                d.Set(RobotSharedLayout.BattleLevel + p, (byte)(d.U8(RobotSharedLayout.BattleLevel + p) + (p % 2 == 0 ? 2 : -2)));
        });
        yield return ("damaged", d =>
        {
            for (int p = 0; p < 4; p++)
            {
                for (int k = 0; k < 6; k++) d.Set(DgroupLayout.RobotParts + 6 * p + k, (byte)(d.U8(DgroupLayout.RobotParts + 6 * p + k) / 3));
                d.Set(DgroupLayout.Robot376E + 4 * p, (ushort)0);
                d.Set(DgroupLayout.Robot376C + 4 * p, (ushort)(d.U16(DgroupLayout.Robot376C + 4 * p) / 4));
            }
        });
        yield return ("field edge", d =>
        {
            for (int p = 0; p < 4; p++)
            {
                int x = p % 2 == 0 ? 1 : 24, y = p < 2 ? 1 : 24;
                d.Set(DgroupLayout.RobotCellX + 2 * p, (ushort)x);
                d.Set(DgroupLayout.RobotCellY + 2 * p, (ushort)y);
                d.Set(DgroupLayout.RobotX10 + 2 * p, (ushort)((8 * x + 0x35) * 10));
                d.Set(DgroupLayout.RobotY10 + 2 * p, (ushort)((8 * y - 4) * 10));
            }
        });
    }
}
