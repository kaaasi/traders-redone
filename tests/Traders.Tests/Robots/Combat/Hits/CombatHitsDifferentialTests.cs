using Traders.Core.Ai.Combat;
using Traders.Core.Robots.Combat.Hits;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.Robots.Shared;
using Traders.Core.State;
using static Traders.Core.Robots.Combat.Hits.HitsLayout;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Hits;

/// <summary>
/// Differential tests of the hit routines 0EDE:0BEF/0C0D/0DC7/0FA1/1007/1039/11DA/12E8/136C/141A/167B/189C/1B83/1D26 and
/// 1E7E:08B5 (finding docs/routines/0EDE_0BEF_treffer.md) against the RefEmu (<see cref="CombatHitsHarness"/>): each case
/// builds a data segment from the load image with a randomised battle (own seed per case, <c>new Random(seed + n)</c>) and
/// compares data segment, random state DS:10D2, number of draws, AL and the sound and drawing calls. The arrangement covers
/// the cases of the finding: hits by proximity and on a robot cell, misses, reach 0 on free and taken cells, the field edges
/// (x −1/0/25/26, y 0/1/24/25), rockets turning at ±10, 400 steps and the last rocket, markers, obstacles of kind ≥ 8 and 7,
/// loot with small shares (minimum 20/4) and negative stock and cash, the three mine clock values and both random branches of
/// 1B83. Players are mostly 0..3, sometimes 4 or negative (16-bit index arithmetic).
/// </summary>
public class CombatHitsDifferentialTests
{
    private const ushort Seg = CombatHitsHarness.Seg;
    private static readonly Lazy<CombatHitsHarness> Shared = new(() => new CombatHitsHarness(p => p.CorrectMoney().CorrectFields()));

    private static short Word(Random r) => (short)(r.Next(8) switch
    {
        0 => r.Next(0x10000),
        1 => r.Next(-12, 12),
        2 => 0x7FF0 + r.Next(32),
        _ => r.Next(0, 3300),
    });

    private static byte Player(Random r) => r.Next(14) switch
    {
        0 => 4,
        1 => (byte)r.Next(0xFD, 0x100),
        _ => (byte)r.Next(4),
    };

    /// <summary>A field cell value: free, or kind 0..31 with or without bit 0 (kinds 2, 4, 5, 7, 8+ often).</summary>
    private static byte CellValue(Random r) => r.Next(6) switch
    {
        0 or 1 => (byte)r.Next(8),
        2 => (byte)((new[] { 2, 4, 5, 7, 8, 9, 12 }[r.Next(7)] << 3) | 1),
        _ => (byte)r.Next(256),
    };

    /// <summary>Randomised battle around every table the hit routines and their callees read or write.</summary>
    internal static Dgroup Arrange(CombatHitsHarness h, Random r)
    {
        var d = h.Fresh();
        // stray indices first, the players 0..3 last (the tables overlap at their ends as in the original's layout)
        foreach (int i in (int[])[-4, -3, -2, -1, 4, 5, 6, 7, 0, 1, 2, 3])
        {
            d.Set(L.ShotWeapon + i, (byte)(r.Next(8) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(L.RocketFlying + i, (byte)(r.Next(3) == 0 ? 0 : r.Next(1, 256)));
            d.Set(L.RocketTarget + i, (byte)(r.Next(8) == 0 ? r.Next(256) : r.Next(4)));
            d.Set(L.RobotPhaseMode + i, (byte)(r.Next(4) switch { 0 => 0x0F, 1 => r.Next(256), _ => 0x10 }));
            d.Set(L.Robot37A6 + i, (byte)r.Next(256));
            d.Set(L.HitFlash + i, (byte)r.Next(6));
            d.Set(L.Robot4BBA + i, (byte)r.Next(256));
            d.Set(L.RobotTurn + i, (byte)r.Next(3));
            d.Set(LastCellX + i, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(-2, 28)));
            d.Set(LastCellY + i, (byte)r.Next(-2, 28));
            d.Set(RocketStep + i, (byte)(r.Next(3) == 0 ? 1 : r.Next(256)));
            d.Set(RocketImageTimer + i, (byte)(r.Next(3) == 0 ? 1 : r.Next(256)));
            d.Set(RocketImage + i, (byte)r.Next(3));
            d.Set(MineSlot + i, (byte)(r.Next(6) == 0 ? r.Next(256) : r.Next(8)));
            d.Set(L.RobotType + i, (byte)(r.Next(4) == 0 ? 0xFF : r.Next(4)));
            d.Set(BattleFieldLayout.RobotX + i, (byte)(r.Next(6) == 0 ? r.Next(256) : r.Next(26)));
            d.Set(BattleFieldLayout.RobotY + i, (byte)(r.Next(6) == 0 ? r.Next(256) : r.Next(26)));
            d.Set(BattleFieldLayout.RobotLabel + i, (byte)(r.Next(2) == 0 ? 0xFF : r.Next(4)));
            d.Set(L.IsComputer + i, (byte)(r.Next(10) == 0 ? r.Next(256) : r.Next(2)));
            d.Set(CombatAiLayout.AttackTarget + i, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(4)));
            d.Set(CombatAiLayout.Threat + i, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(4)));
            d.Set(CombatAiLayout.Goal + i, (byte)r.Next(3));
            d.Set(RobotSharedLayout.BattleLevel + i, (byte)r.Next(9));
            d.Set(L.RobotFights + i, (byte)r.Next(2));

            short Small(int lo, int hi) => r.Next(5) == 0 ? Word(r) : (short)r.Next(lo, hi);
            d.Set(L.ShotX10 + 2 * i, Small(300, 2700));
            d.Set(L.ShotY10 + 2 * i, Small(-20, 2100));
            d.Set(L.RobotX10 + 2 * i, Small(300, 2700));
            d.Set(L.RobotY10 + 2 * i, Small(-20, 2100));
            d.Set(L.ShotDirection + 2 * i, Small(0, 16));
            d.Set(L.ShotRange + 2 * i, Small(0, 3));
            d.Set(L.ShotSteps + 2 * i, (short)(r.Next(4) switch { 0 => Word(r), 1 => 399, 2 => r.Next(14, 19), _ => r.Next(40) }));
            d.Set(L.ShotDirX + 2 * i, Small(-11, 12));
            d.Set(L.ShotDirY + 2 * i, Small(-11, 12));
            d.Set(L.ShotState + 2 * i, (short)r.Next(3));
            d.Set(ExplosionFrame + 2 * i, Small(0, 5));
            d.Set(L.LaserCooldown + 2 * i, Small(0, 11));
            d.Set(MineTimer + 2 * i, Small(-2, 26));
            d.Set(MineTarget + 2 * i, (short)(r.Next(3) == 0 ? -1 : r.Next(8) == 0 ? Word(r) : r.Next(4)));
            d.Set(L.Robot2EF8 + 2 * i, (ushort)(r.Next(3) == 0 ? 0 : r.Next(8) == 0 ? r.Next(0x10000) : r.Next(5)));
            d.Set(L.RobotCellX + 2 * i, Small(-1, 27));
            d.Set(L.RobotCellY + 2 * i, Small(-1, 27));
            d.Set(L.Robot4BDA + 2 * i, Word(r));
            d.Set(L.Robot376C + 4 * i, (ushort)(r.Next(3) == 0 ? 0 : r.Next(0x10000)));
            d.Set(L.Robot376E + 4 * i, (ushort)(r.Next(2) == 0 ? 0 : r.Next(0x10000)));
            d.Set(L.Cash + 4 * i, r.Next(4) == 0 ? r.Next(int.MinValue, int.MaxValue) : r.Next(-50, 500000));
            d.Set(LineupLayout.PanelX + 2 * i, Small(0, 300));
            d.Set(LineupLayout.PanelY + 2 * i, Small(0, 200));
            for (int k = 0; k < 4; k++)
            {
                d.Set(L.Stock + 8 * i + 2 * k, (short)(r.Next(4) == 0 ? Word(r) : r.Next(-20, 1000)));
                d.Set(L.Robot3D22 + 8 * i + 2 * k, Word(r));
            }
            for (int k = 0; k < 6; k++)
                d.Set(L.RobotParts + 6 * i + k, (byte)(r.Next(4) switch { 0 => r.Next(256), 1 => r.Next(10), _ => r.Next(100) }));
            for (int k = 0; k < Markers; k++)
            {
                d.Set(LineupLayout.MarkerX + Markers * i + k, (byte)(r.Next(3) == 0 ? 0xFF : r.Next(8) == 0 ? r.Next(256) : r.Next(26)));
                d.Set(LineupLayout.MarkerY + Markers * i + k, (byte)(r.Next(8) == 0 ? r.Next(256) : r.Next(26)));
            }
        }
        for (int i = 0; i < 26 * 26; i++) d.Set(BattleFieldLayout.Grid + i, CellValue(r));
        d.Set(L.BattleCountdown, (short)(r.Next(3) == 0 ? Word(r) : r.Next(-13, 13)));
        d.Set(L.RocketsInFlight, (byte)(r.Next(3) == 0 ? 1 : r.Next(256)));
        d.Set(L.BattleFlags, (byte)r.Next(256));
        d.Set(L.LoopWare, Word(r));
        d.Set(LootText, (ushort)r.Next(0x10000));
        d.Set(LootText + 2, (ushort)r.Next(0x10000));
        d.Set(L.RandomSeed, (uint)r.Next());
        d.Set(L.ActivePlayer, Player(r)); // last: Robot37A6[4] is DS:37AA
        return d;
    }

    private static short P(Dgroup d) => d.S8(L.ActivePlayer);

    /// <summary>A cell coordinate around the field's edges.</summary>
    private static short Coord(Random r) => (short)(r.Next(8) switch
    {
        0 => r.Next(-3, 2),
        1 => r.Next(23, 28),
        2 => r.Next(-128, 128),
        _ => r.Next(26),
    });

    /// <summary>A robot of another player in the battle near the shot of p, at ±40 and just beyond.</summary>
    private static void Near(Dgroup d, Random r)
    {
        short p = P(d);
        if (p is < 0 or > 3) return;
        int q = (p + 1 + r.Next(3)) & 3;
        d.Set(L.RobotPhaseMode + q, (byte)0x10);
        d.Set(L.RobotX10 + 2 * q, (short)(d.S16(L.ShotX10 + 2 * p) + r.Next(-41, 42)));
        d.Set(L.RobotY10 + 2 * q, (short)(d.S16(L.ShotY10 + 2 * p) + r.Next(-41, 42)));
    }

    private static void Count(Dictionary<string, int> seen, string key) => seen[key] = seen.GetValueOrDefault(key) + 1;

    private static void AssertSeen(Dictionary<string, int> seen, params string[] keys)
    {
        foreach (var k in keys)
            Assert.True(seen.GetValueOrDefault(k) > 0, $"case '{k}' not reached ({string.Join(", ", seen.Select(e => $"{e.Key}={e.Value}"))})");
    }

    // [DIFFERENTIAL] 0EDE:0BEF
    [GameDataFact]
    public void Fly_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 400; n++)
        {
            var d = Arrange(h, new Random(0x0BEF + n));
            h.Compare($"0BEF case {n}", d, Seg, 0x0BEF, [], (x, rnd, c) => { CombatHits.Fly(x, rnd, c); return null; });
            if (h.Reached.ContainsKey(0x0C0D)) Count(seen, "straight");
            if (h.Reached.ContainsKey(0x0DC7)) Count(seen, "rocket");
        }
        AssertSeen(seen, "straight", "rocket");
    }

    // [DIFFERENTIAL] 0EDE:0C0D
    [GameDataFact]
    public void StraightShot_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x0C0D + n);
            var d = Arrange(h, r);
            short p = P(d);
            if (r.Next(3) == 0 && p is >= 0 and <= 3)
            {
                // the shot stays in the cell it checked last
                short sx = d.S16(L.ShotX10 + 2 * p), sy = d.S16(L.ShotY10 + 2 * p);
                sbyte dir = d.S8(L.ShotDirection + 2 * p);
                int nx = sx + d.S8(StepX + dir), ny = sy + d.S8(StepY + dir);
                d.Set(LastCellX + p, (byte)((nx / 10 - 50) / 8));
                d.Set(LastCellY + p, (byte)((ny / 10 + 9) / 8));
            }
            h.Compare($"0C0D case {n}", d, Seg, 0x0C0D, [], (x, rnd, c) => { CombatHits.StraightShot(x, rnd, c); return null; });
            if (h.Reached.ContainsKey(0x11DA)) Count(seen, "cell");
            if (h.Reached.ContainsKey(0x1851)) Count(seen, "reset");
            if (h.Reached.ContainsKey(0x136C)) Count(seen, "robot");
            if (h.Calls.Count == 0) Count(seen, "silent");
        }
        AssertSeen(seen, "cell", "reset", "robot", "silent");
    }

    // [DIFFERENTIAL] 0EDE:0DC7
    [GameDataFact]
    public void Rocket_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 800; n++)
        {
            var r = new Random(0x0DC7 + n);
            var d = Arrange(h, r);
            short p = P(d);
            if (p is >= 0 and <= 3 && r.Next(2) == 0) d.Set(RocketStep + p, (byte)1);
            if (r.Next(2) == 0) Near(d, r);
            h.Compare($"0DC7 case {n}", d, Seg, 0x0DC7, [], (x, rnd, c) => { CombatHits.Rocket(x, rnd, c); return null; });
            if (h.Reached.ContainsKey(0x1039)) Count(seen, "moved");
            if (h.Calls.Contains("Sound(0002, 0000)")) Count(seen, "last rocket");
            if (h.Calls.Contains("Sound(0000, 0040)")) Count(seen, "rocket hit");
        }
        AssertSeen(seen, "moved", "last rocket", "rocket hit");
    }

    // [DIFFERENTIAL] 0EDE:0FA1
    [GameDataFact]
    public void FadeExplosion_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 300; n++)
        {
            var d = Arrange(h, new Random(0x0FA1 + n));
            h.Compare($"0FA1 case {n}", d, Seg, 0x0FA1, [], (x, rnd, c) => { CombatHits.FadeExplosion(x); return null; });
            if (h.Reached.ContainsKey(0x23AA)) Count(seen, "hidden");
        }
        AssertSeen(seen, "hidden");
    }

    // [DIFFERENTIAL] 0EDE:1007
    [GameDataFact]
    public void Bounds_matches_the_original()
    {
        var h = Shared.Value;
        short[] values = [short.MinValue, -1, 0, 1, 24, 25, 26, short.MaxValue];
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(0x1007 + n);
            var d = Arrange(h, r);
            short x = n < 64 ? values[n % 8] : Coord(r), y = n < 64 ? values[n / 8] : Coord(r);
            h.Compare($"1007({x},{y}) case {n}", d, Seg, 0x1007, [(ushort)x, (ushort)y],
                (s, rnd, c) => CombatHits.Bounds(s, x, y));
        }
    }

    // [DIFFERENTIAL] 0EDE:1039
    [GameDataFact]
    public void Proximity_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 1200; n++)
        {
            var r = new Random(0x1039 + n);
            var d = Arrange(h, r);
            short p = P(d);
            if (r.Next(3) != 0) Near(d, r);
            h.Compare($"1039 case {n}", d, Seg, 0x1039, [], (x, rnd, c) => CombatHits.Proximity(x, rnd, c));
            if (h.Calls.Contains("Sound(0000, 003F)")) Count(seen, "shot");
            if (h.Calls.Contains("Sound(0000, 0040)")) Count(seen, "rocket");
            if (h.Draws > 0) Count(seen, "draw");
        }
        AssertSeen(seen, "shot", "rocket", "draw");
    }

    // [DIFFERENTIAL] 0EDE:11DA
    [GameDataFact]
    public void CellHit_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x11DA + n);
            var d = Arrange(h, r);
            short x = Coord(r), y = Coord(r);
            if (r.Next(2) == 0 && x is >= 0 and < 26 && y is >= 0 and < 26)
            {
                int kind = new[] { 2, 4, 5, 5, 7, 8, 10, 3 }[r.Next(8)];
                d.Set(BattleFieldLayout.Grid + 26 * x + y, (byte)((kind << 3) | 1 | (r.Next(4) << 1)));
                if (kind == 5)
                {
                    int q = r.Next(4);
                    d.Set(BattleFieldLayout.RobotX + q, (byte)(x - r.Next(2)));
                    d.Set(BattleFieldLayout.RobotY + q, (byte)(y - r.Next(2)));
                }
                if (kind == 4)
                {
                    int j = r.Next(4), i = r.Next(7);
                    d.Set(LineupLayout.MarkerX + 7 * j + i, (byte)x);
                    d.Set(LineupLayout.MarkerY + 7 * j + i, (byte)y);
                }
                if (r.Next(2) == 0) d.Set(L.ShotSteps + 2 * (P(d) & 3), (short)r.Next(0, 17));
            }
            h.Compare($"11DA({x},{y}) case {n}", d, Seg, 0x11DA, [(ushort)x, (ushort)y],
                (s, rnd, c) => CombatHits.CellHit(s, x, y, c));
            if (h.Calls.Contains("Sound(0000, 0041)")) Count(seen, "stop");
            if (h.Reached.ContainsKey(0x136C)) Count(seen, "robot cell");
            if (h.Reached.ContainsKey(0x141A)) Count(seen, "loot");
            if (h.Reached.ContainsKey(0x167B)) Count(seen, "marker");
            if (h.Calls.Count == 2 && h.Calls[0].StartsWith("Blit8")) Count(seen, "obstacle");
            if (h.Calls.Count == 2 && h.Calls[1].StartsWith("Blit8")) Count(seen, "cleared");
        }
        AssertSeen(seen, "stop", "robot cell", "loot", "marker", "obstacle", "cleared");
    }

    // [DIFFERENTIAL] 0EDE:12E8
    [GameDataFact]
    public void Reach_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 400; n++)
        {
            var r = new Random(0x12E8 + n);
            var d = Arrange(h, r);
            short x = Coord(r), y = Coord(r);
            if (r.Next(2) == 0 && P(d) is >= 0 and <= 3) d.Set(L.ShotRange + 2 * P(d), (short)0);
            int draws = h.Compare($"12E8({x},{y}) case {n}", d, Seg, 0x12E8, [(ushort)x, (ushort)y],
                (s, rnd, c) => CombatHits.Reach(s, rnd, x, y, c));
            if (draws == 1) Count(seen, "debris");
            if (draws == 0 && h.Calls.Count == 1) Count(seen, "taken cell");
        }
        AssertSeen(seen, "debris", "taken cell");
    }

    // [DIFFERENTIAL] 0EDE:136C
    [GameDataFact]
    public void RobotHit_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 500; n++)
        {
            var r = new Random(0x136C + n);
            var d = Arrange(h, r);
            short x = Coord(r), y = Coord(r);
            if (r.Next(3) != 0)
            {
                int q = r.Next(4);
                d.Set(BattleFieldLayout.RobotX + q, (byte)(x - r.Next(3)));
                d.Set(BattleFieldLayout.RobotY + q, (byte)(y - r.Next(3)));
            }
            h.Compare($"136C({x},{y}) case {n}", d, Seg, 0x136C, [(ushort)x, (ushort)y],
                (s, rnd, c) => { CombatHits.RobotHit(s, x, y, c); return null; });
            Count(seen, h.Reached.ContainsKey(0x141A) ? "hit" : "none");
        }
        AssertSeen(seen, "hit", "none");
    }

    // [DIFFERENTIAL] 0EDE:141A
    [GameDataFact]
    public void Loot_matches_the_original()
    {
        var h = Shared.Value;
        for (int n = 0; n < 500; n++)
        {
            var r = new Random(0x141A + n);
            var d = Arrange(h, r);
            short q = (short)(r.Next(8) == 0 ? r.Next(-3, 8) : r.Next(4));
            if (r.Next(2) == 0 && P(d) is >= 0 and <= 3)
            {
                // small shares: the minimum 20 % and 4 % apply
                d.Set(L.RobotParts + 6 * P(d), (byte)r.Next(10));
                d.Set(L.RobotParts + 6 * P(d) + 1, (byte)r.Next(10));
            }
            h.Compare($"141A({q}) case {n}", d, Seg, 0x141A, [(ushort)q], (s, rnd, c) => { CombatHits.Loot(s, q, c); return null; });
            Assert.Equal(4, h.P.ReadWord(L.LoopWare)); // the global loop variable stays 4
        }
    }

    // [DIFFERENTIAL] 0EDE:167B
    [GameDataFact]
    public void RemoveMarker_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 300; n++)
        {
            var r = new Random(0x167B + n);
            var d = Arrange(h, r);
            short x = Coord(r), y = Coord(r);
            if (r.Next(2) == 0)
            {
                int j = r.Next(4), i = r.Next(7);
                d.Set(LineupLayout.MarkerX + 7 * j + i, (byte)x);
                d.Set(LineupLayout.MarkerY + 7 * j + i, (byte)y);
            }
            var before = (byte[])d.Bytes.Clone();
            h.Compare($"167B({x},{y}) case {n}", d, Seg, 0x167B, [(ushort)x, (ushort)y],
                (s, rnd, c) => { CombatHits.RemoveMarker(s, x, y); return null; });
            Count(seen, h.P.DataSegment().AsSpan(0, L.Size).SequenceEqual(before.AsSpan(0, L.Size)) ? "none" : "removed");
        }
        AssertSeen(seen, "none", "removed");
    }

    // [DIFFERENTIAL] 0EDE:1D26
    [GameDataFact]
    public void CountDownCooldown_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 300; n++)
        {
            var d = Arrange(h, new Random(0x1D26 + n));
            h.Compare($"1D26 case {n}", d, Seg, 0x1D26, [], (s, rnd, c) => { CombatHits.CountDownCooldown(s); return null; });
            if (h.Reached.ContainsKey(0x1D67)) Count(seen, "turn");
        }
        AssertSeen(seen, "turn");
    }

    // [DIFFERENTIAL] 0EDE:189C
    [GameDataFact]
    public void Mines_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 1500; n++)
        {
            var r = new Random(0x189C + n);
            var d = Arrange(h, r);
            short p = P(d);
            if (p is >= 0 and <= 3 && r.Next(4) != 0)
            {
                sbyte t = (sbyte)(d.U8(L.RobotType + p) + 1);
                short ticks = d.S16(MineTicks + 2 * t);
                d.Set(MineTimer + 2 * p, (short)(r.Next(3) switch { 0 => ticks - 6, 1 => ticks - 7, _ => 1 }));
                if (r.Next(2) == 0)
                {
                    // a robot of another player next to the marker of the next slot
                    sbyte slot = (sbyte)((d.S8(MineSlot + p) + 1) % 7);
                    if (slot < 0) slot = 0;
                    int q = (p + 1 + r.Next(3)) & 3;
                    d.Set(L.RobotPhaseMode + q, (byte)0x10);
                    d.Set(L.RobotCellX + 2 * q, (short)(d.S8(LineupLayout.MarkerX + 7 * p + slot) + r.Next(-3, 4)));
                    d.Set(L.RobotCellY + 2 * q, (short)(d.S8(LineupLayout.MarkerY + 7 * p + slot) + r.Next(-3, 4)));
                }
            }
            h.Compare($"189C case {n}", d, Seg, 0x189C, [], (s, rnd, c) => { CombatHits.Mines(s, rnd, c); return null; });
            if (h.Reached.ContainsKey(0x1B83)) Count(seen, "explode");
            if (h.Calls.Count == 1 && h.Calls[0].StartsWith("Blit8")) Count(seen, "marker again");
            if (h.Reached.ContainsKey(0x1AAC)) Count(seen, "search");
            if (h.Calls.Contains("Sound(0000, 0045)")) Count(seen, "armed");
        }
        AssertSeen(seen, "explode", "marker again", "search", "armed");
    }

    // [DIFFERENTIAL] 0EDE:1B83
    [GameDataFact]
    public void Explode_matches_the_original()
    {
        var h = Shared.Value;
        var seen = new Dictionary<string, int>();
        for (int n = 0; n < 600; n++)
        {
            var r = new Random(0x1B83 + n);
            var d = Arrange(h, r);
            short q = (short)(r.Next(6) switch { 0 => -1, 1 => r.Next(-4, 8), _ => r.Next(4) });
            if (q is >= 0 and <= 3 && r.Next(2) == 0)
            {
                short cx = d.S16(L.RobotCellX + 2 * q), cy = d.S16(L.RobotCellY + 2 * q);
                if (cx is >= 0 and < 26 && cy is >= 0 and < 26) d.Set(BattleFieldLayout.Grid + 26 * cx + cy, (byte)r.Next(8));
            }
            int draws = h.Compare($"1B83({q}) case {n}", d, Seg, 0x1B83, [(ushort)q],
                (s, rnd, c) => { CombatHits.Explode(s, rnd, q, c); return null; });
            Count(seen, $"draws {draws}");
        }
        AssertSeen(seen, "draws 0", "draws 1", "draws 4");
    }

    // [DIFFERENTIAL] 1E7E:08B5
    [GameDataFact]
    public void MineCell_matches_the_original()
    {
        var h = Shared.Value;
        for (int n = 0; n < 100; n++)
        {
            var r = new Random(0x08B5 + n);
            var d = Arrange(h, r);
            short x = Coord(r), y = Coord(r);
            h.Compare($"08B5({x},{y}) case {n}", d, CombatHitsHarness.Field, 0x08B5, [(ushort)x, (ushort)y],
                (s, rnd, c) => { CombatHits.MineCell(s, (ushort)x, (ushort)y, c); return null; });
        }
    }
}
