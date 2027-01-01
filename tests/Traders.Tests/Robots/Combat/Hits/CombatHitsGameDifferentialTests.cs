using Traders.Core;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.State;
using Xunit.Abstractions;

namespace Traders.Tests.Robots.Combat.Hits;

/// <summary>
/// Multi-round probe of lane treffer (finding docs/routines/0EDE_0BEF_treffer.md): the hit routines on data segments from a
/// real game recorded by <see cref="CombatHitsGame"/> (at least four battles with shots, cycles 1 and 2, all players
/// computers).
/// Each state is replayed with <see cref="CombatHitsHarness"/>: the original routine (direct far call with the recorded
/// arguments) and the port run on it; data segment, DS:10D2, draws, AL and the sound and drawing calls must match. The human
/// probe replays the same states with players switched to human (IsComputer = 0): one with the shooter p human, one with all
/// four (the AI reactions 150F:1774/1736 and the reset 0EDE:1851 then take their human branches). Expected values come only
/// from the RefEmu.
/// </summary>
public class CombatHitsGameDifferentialTests(ITestOutputHelper output)
{
    private static readonly Lazy<CombatHitsHarness> Shared = new(() => new CombatHitsHarness(p => p.CorrectMoney().CorrectFields()));

    private static void Replay(CombatHitsHarness h, CombatHitsGame.Capture c, string label, Action<Dgroup>? change = null)
    {
        var d = new Dgroup((byte[])c.Data.Clone());
        change?.Invoke(d);
        short a0 = c.Args.Length > 0 ? (short)c.Args[0] : (short)0, a1 = c.Args.Length > 1 ? (short)c.Args[1] : (short)0;
        Func<Dgroup, OriginalRandom, List<HitCommand>, int?> port = c.Entry switch
        {
            0x0BEF => (s, r, l) => { CombatHits.Fly(s, r, l); return null; },
            0x0FA1 => (s, r, l) => { CombatHits.FadeExplosion(s); return null; },
            0x1D26 => (s, r, l) => { CombatHits.CountDownCooldown(s); return null; },
            0x189C => (s, r, l) => { CombatHits.Mines(s, r, l); return null; },
            0x11DA => (s, r, l) => CombatHits.CellHit(s, a0, a1, l),
            0x12E8 => (s, r, l) => CombatHits.Reach(s, r, a0, a1, l),
            0x136C => (s, r, l) => { CombatHits.RobotHit(s, a0, a1, l); return null; },
            0x141A => (s, r, l) => { CombatHits.Loot(s, a0, l); return null; },
            _ => (s, r, l) => { CombatHits.Explode(s, r, a0, l); return null; },
        };
        h.Compare(label, d, CombatHitsHarness.Seg, c.Entry, c.Args, port);
    }

    private static string Label(CombatHitsGame.Capture c) =>
        $"{c.Entry:X4}({string.Join(", ", c.Args.Select(a => (short)a))}) week {c.Week} cycle {c.Cycle} player {c.Player}";

    // [DIFFERENTIAL] 0EDE:0BEF
    // [DIFFERENTIAL] 0EDE:0FA1
    // [DIFFERENTIAL] 0EDE:1D26
    // [DIFFERENTIAL] 0EDE:189C
    // [DIFFERENTIAL] 0EDE:11DA
    // [DIFFERENTIAL] 0EDE:12E8
    [GameDataFact]
    public void Hits_of_four_battles_match_the_original()
    {
        var h = Shared.Value;
        var captures = CombatHitsGame.Recorded.Value;
        foreach (var c in captures) Replay(h, c, Label(c));

        // Coverage: at least four battles with shots, both cycles, the mine clock of every player in each of them, and the
        // explosion's fade-out (a battle may end before an explosion fades, so not required per battle).
        string summary = string.Join(", ", captures.GroupBy(c => (c.Entry, c.Week)).OrderBy(g => g.Key)
            .Select(g => $"{g.Key.Entry:X4}/w{g.Key.Week}:{g.Count()}"));
        var battles = captures.Where(c => c.Entry == 0x0BEF).Select(c => c.Week).Distinct().ToList();
        Assert.True(battles.Count >= CombatHitsGame.Battles, $"battles with shots {battles.Count}: {summary}");
        foreach (int w in battles)
            for (int pl = 0; pl < 4; pl++)
                Assert.True(captures.Any(c => c.Entry == 0x189C && c.Week == w && c.Player == pl), $"no 189C of {pl} in week {w}: {summary}");
        Assert.True(captures.Any(c => c.Entry == 0x0FA1), $"fade-out: {summary}");
        Assert.True(captures.Any(c => c.Entry == 0x0BEF && c.Cycle == 1), $"cycle 1: {summary}");
        Assert.True(captures.Any(c => c.Entry == 0x0BEF && c.Cycle == 2), $"cycle 2: {summary}");
        output.WriteLine(summary);
        Assert.Contains(captures, c => c.Entry == 0x11DA);
        Assert.Contains(captures, c => c.Entry == 0x12E8);
    }

    /// <summary>The recorded states with the shooter, then all four players, switched to human.</summary>
    // [DIFFERENTIAL] 0EDE:0BEF
    // [DIFFERENTIAL] 0EDE:11DA
    // [DIFFERENTIAL] 0EDE:136C
    // [DIFFERENTIAL] 0EDE:141A
    [GameDataFact]
    public void Hits_with_human_players_match_the_original()
    {
        var h = Shared.Value;
        foreach (var c in CombatHitsGame.Recorded.Value)
        {
            Replay(h, c, $"{Label(c)}, shooter human", d => d.Set(DgroupLayout.IsComputer + (c.Player & 3), (byte)0));
            Replay(h, c, $"{Label(c)}, all human", d =>
            {
                for (int i = 0; i < 4; i++) d.Set(DgroupLayout.IsComputer + i, (byte)0);
            });
        }
    }

    /// <summary>Robot hits with loot and mines going off, if the recorded battles had them (listed, not required).</summary>
    // [DIFFERENTIAL] 0EDE:136C
    // [DIFFERENTIAL] 0EDE:141A
    // [DIFFERENTIAL] 0EDE:1B83
    [GameDataFact]
    public void Rare_hits_of_the_recorded_battles_match_the_original()
    {
        var h = Shared.Value;
        var rare = CombatHitsGame.Recorded.Value.Where(c => c.Entry is 0x136C or 0x141A or 0x1B83).ToList();
        foreach (var c in rare) Replay(h, c, Label(c));
        Assert.Contains(rare, c => c.Entry == 0x136C);
    }
}
