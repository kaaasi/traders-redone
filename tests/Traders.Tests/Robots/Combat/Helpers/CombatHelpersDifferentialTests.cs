using Traders.Core.Robots.Combat.Helpers;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.RefEmu;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat.Helpers;

/// <summary>
/// Differential tests of the battle helpers 0EDE:0489/09C3/1851/1AAC/1D67/1DB2/1DCF/1DFF/1FC3/2284/22CF/2333/235F/23AA and
/// 1E7E:08D3/0E21 (finding docs/routines/0EDE_1D67_kampfhilfen.md) against the RefEmu: the same data segment and arguments go
/// into the original (direct far call) and the port; <see cref="CombatHelpersHarness"/> replays the port's drawing requests
/// with the original drawing routines and compares the data segments (incl. command list and random state DS:10D2) and the
/// number of random draws. Each case has its own seed (<c>new Random(seed + n)</c>). Players −4..7 cover the loop leftover 4
/// (Robot37A6[4] is DS:37AA itself) and negative bytes; values include signed edges.
/// </summary>
public class CombatHelpersDifferentialTests
{
    private const ushort Seg = 0x0EDE, Field = 0x1E7E;
    private const int Players = 12; // indices -4..7

    private static short Word(Random r) => (short)(r.Next(6) switch
    {
        0 => r.Next(0x10000),
        1 => r.Next(-12, 12),
        2 => 0x7FF0 + r.Next(32),
        _ => r.Next(0, 3300),
    });

    private static void Bytes(OriginalProgram p, Random r, int table, Func<Random, int> value, int count = Players, int first = -4)
    {
        for (int i = first; i < first + count; i++) p.WriteByte((ushort)(table + i), (byte)value(r));
    }

    private static void Words(OriginalProgram p, Random r, int table, Func<Random, int> value, int stride = 2)
    {
        for (int i = -4; i < 8; i++) p.WriteWord((ushort)(table + stride * i), (ushort)value(r));
    }

    /// <summary>Random battle state around every table the helpers read or write.</summary>
    private static void Arrange(OriginalProgram p, Random r)
    {
        p.WriteByte(L.ActivePlayer, (byte)(r.Next(10) switch { 0 => r.Next(-4, 0), 1 => 4, 2 => r.Next(5, 8), _ => r.Next(4) }));
        Words(p, r, L.RobotCellX, q => q.Next(4) == 0 ? Word(q) : q.Next(-2, 28));
        Words(p, r, L.RobotCellY, q => q.Next(4) == 0 ? Word(q) : q.Next(-2, 28));
        Words(p, r, L.RobotX10, q => Word(q));
        Words(p, r, L.RobotY10, q => Word(q));
        Words(p, r, L.ShotX10, q => Word(q));
        Words(p, r, L.ShotY10, q => Word(q));
        Words(p, r, L.RobotDirection, q => q.Next(5) == 0 ? q.Next(-8, 40) : q.Next(16));
        Bytes(p, r, L.HitFlash, q => q.Next(3) == 0 ? q.Next(256) : 0);
        Bytes(p, r, L.RobotTurn, q => q.Next(3) == 0 ? q.Next(256) : 0);
        Bytes(p, r, L.RobotPhaseMode, q => q.Next(3) switch { 0 => 0x0F, 1 => 0x10, _ => q.Next(256) });
        Bytes(p, r, L.IsComputer, q => q.Next(3) == 0 ? q.Next(256) : q.Next(2), 4, 0);
        Bytes(p, r, L.Robot37A6, q => q.Next(256), 4, 0); // index 4 is DS:37AA, kept
        Bytes(p, r, L.RobotFights, q => q.Next(2));
        if (r.Next(3) == 0)
        {
            Bytes(p, r, BattleFieldLayout.StartX, q => q.Next(256), 8, 0);
            Bytes(p, r, BattleFieldLayout.StartY, q => q.Next(256), 8, 0);
        }
        if (r.Next(3) == 0)
        {
            Words(p, r, LineupLayout.PanelX, q => Word(q));
            Words(p, r, LineupLayout.PanelY, q => Word(q));
        }
        for (int i = -24; i < 6 * 8; i++)
            p.WriteByte((ushort)(L.RobotParts + i), (byte)(r.Next(4) switch { 0 => r.Next(256), 1 => r.Next(10), _ => r.Next(100) }));
        for (int i = -4; i < 8; i++)
        {
            p.WriteWord((ushort)(L.Robot376C + 4 * i), (ushort)(r.Next(3) == 0 ? 0 : r.Next(0x10000)));
            p.WriteWord((ushort)(L.MoveDelay + 4 * i), (ushort)r.Next(0x10000));
            p.WriteWord((ushort)(L.MoveDelay + 4 * i + 2), (ushort)r.Next(0x10000));
        }
        for (int i = 0; i < 8 * L.ObjectStride; i++) p.WriteByte((ushort)(L.ObjectRecords + i), (byte)r.Next(256));
    }

    private static string Who(CombatHelpersHarness h) => $"player {h.D.S8(L.ActivePlayer)}";

    // [DIFFERENTIAL] 0EDE:0489
    [GameDataFact]
    public void PlaceAtStart_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 300; n++)
        {
            h.Begin(new Random(0x0489 + n), Arrange);
            string who = Who(h);
            CombatHelpers.PlaceAtStart(h.D);
            h.Original.Call(Seg, 0x0489);
            h.AssertSame($"0489 case {n} {who}", 0);
        }
    }

    /// <summary>
    /// #346: players 23h and 27h, whose RobotY10 resp. RobotX10 word lies on DS:37AA – the original reads DS:37AA again for
    /// every index, so the rest of 0489 works on the player just written there (start cells varied so the new player differs).
    /// Counter-test: reading DS:37AA once (the port before #346) leaves RobotIndex and the later words at the old player.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0489
    [GameDataFact]
    public void PlaceAtStart_reads_the_player_again_after_a_write_onto_it()
    {
        var h = new CombatHelpersHarness();
        int changed = 0;
        for (int n = 0; n < 60; n++)
        {
            sbyte player = n % 2 == 0 ? (sbyte)0x23 : (sbyte)0x27;
            h.Begin(new Random(0x346 + n), (o, r) =>
            {
                Arrange(o, r);
                o.WriteByte(L.ActivePlayer, (byte)player);
            });
            var once = (byte[])h.Port.Clone();
            CombatHelpers.PlaceAtStart(h.D);
            h.Original.Call(Seg, 0x0489);
            h.AssertSame($"0489 #346 case {n} player {player}", 0);
            if (h.D.S8(L.ActivePlayer) != player)
            {
                changed++;
                PlaceAtStartReadingOnce(new Traders.Core.State.Dgroup(once), player);
                Assert.False(once.AsSpan(0, L.Size).SequenceEqual(h.Port.AsSpan(0, L.Size)), $"case {n}: reading 37AA once gives the same state");
            }
        }
        Assert.True(changed > 40, $"the write onto 37AA changed the player in {changed} cases");
    }

    /// <summary>The port before #346 (counter-test): DS:37AA read once.</summary>
    private static void PlaceAtStartReadingOnce(Traders.Core.State.Dgroup d, short p)
    {
        int Word(int table) => (ushort)(table + (short)(p << 1));
        d.Set(Word(L.RobotCellX), (ushort)d.U8((ushort)(BattleFieldLayout.StartX + p)));
        d.Set(Word(L.RobotCellY), (ushort)d.U8((ushort)(BattleFieldLayout.StartY + p)));
        d.Set(Word(L.RobotX10), (short)(((d.S16(Word(L.RobotCellX)) << 3) + 0x35) * 10));
        d.Set(Word(L.RobotY10), (short)(((d.S16(Word(L.RobotCellY)) << 3) - 4) * 10));
        d.Set((ushort)(L.RobotIndex + p), unchecked((byte)p));
    }

    // [DIFFERENTIAL] 0EDE:09C3
    [GameDataFact]
    public void Quadrant_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        short[] values = [short.MinValue, -1, 0, 1, 12, 13, 14, 25, 26, short.MaxValue];
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(0x09C3 + n);
            h.Begin(r, Arrange);
            short x = n < 100 ? values[n % 10] : (short)r.Next(-20, 40), y = n < 100 ? values[n / 10] : (short)r.Next(-20, 40);
            byte port = CombatHelpers.Quadrant(x, y);
            byte al = (byte)h.Original.Call(Seg, 0x09C3, (ushort)x, (ushort)y).Ax;
            Assert.True(al == port, $"09C3({x},{y}): original {al}, port {port}");
            h.AssertSame($"09C3 case {n}", 0);
        }
    }

    // [DIFFERENTIAL] 0EDE:1851
    [GameDataFact]
    public void ResetRobot_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        int humans = 0;
        for (int n = 0; n < 400; n++)
        {
            h.Begin(new Random(0x1851 + n), Arrange);
            string who = Who(h);
            CombatHelpers.ResetRobot(h.D);
            h.Original.Call(Seg, 0x1851);
            h.AssertSame($"1851 case {n} {who}", 0);
            int p = h.D.S8(L.ActivePlayer);
            if (h.D.U8(L.IsComputer + p) == 0) humans++;
        }
        Assert.InRange(humans, 40, 360); // both branches of the human check
    }

    // [DIFFERENTIAL] 0EDE:1AAC
    [GameDataFact]
    public void NearestEnemy_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        int found = 0;
        for (int n = 0; n < 600; n++)
        {
            var r = new Random(0x1AAC + n);
            h.Begin(r, Arrange);
            if (n % 2 == 0) // equal distances and ties: several robots on the field near the point
                for (int i = 0; i < 4; i++)
                {
                    h.Original.WriteByte((ushort)(L.RobotPhaseMode + i), 0x10);
                    h.Original.WriteWord((ushort)(L.RobotCellX + 2 * i), (ushort)r.Next(8, 14));
                    h.Original.WriteWord((ushort)(L.RobotCellY + 2 * i), (ushort)r.Next(8, 14));
                }
            h.Original.DataSegment().CopyTo(h.Port, 0);
            short x = (short)(r.Next(8) == 0 ? Word(r) : r.Next(-2, 28)), y = (short)(r.Next(8) == 0 ? Word(r) : r.Next(-2, 28));
            short range = (short)(r.Next(4) switch { 0 => 0x3E8, 1 => r.Next(-3, 3), 2 => Word(r), _ => r.Next(0, 12) });
            short port = CombatHelpers.NearestEnemy(h.D, x, y, range);
            short ax = (short)h.Original.Call(Seg, 0x1AAC, (ushort)x, (ushort)y, (ushort)range).Ax;
            Assert.True(ax == port, $"1AAC({x},{y},{range}) case {n} {Who(h)}: original {ax}, port {port}");
            h.AssertSame($"1AAC case {n}", 0);
            if (ax >= 0) found++;
        }
        Assert.InRange(found, 100, 550);
    }

    // [DIFFERENTIAL] 0EDE:1D67
    // [DIFFERENTIAL] 0EDE:22CF
    [GameDataFact]
    public void SetTurn_and_frame_match_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 400; n++)
        {
            var r = new Random(0x1D67 + n);
            h.Begin(r, Arrange);
            string who = Who(h);
            if (n % 2 == 0)
            {
                short turn = (short)(r.Next(3) == 0 ? Word(r) : r.Next(0, 3));
                CombatHelpers.SetTurn(h.D, turn);
                h.Original.Call(Seg, 0x1D67, (ushort)turn);
                h.AssertSame($"1D67({turn}) case {n} {who}", 0);
            }
            else
            {
                CombatHelpers.UpdateRobotFrame(h.D);
                h.Original.Call(Seg, 0x22CF);
                h.AssertSame($"22CF case {n} {who}", 0);
            }
        }
    }

    // [DIFFERENTIAL] 0EDE:1DB2
    // [DIFFERENTIAL] 0EDE:1DCF
    [GameDataFact]
    public void Panel_and_part_bars_match_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(0x1DB2 + n);
            h.Begin(r, Arrange);
            string who = Who(h);
            if (n % 2 == 0)
            {
                CombatHelpers.DrawPanel(h.D, h.Commands);
                h.Original.Call(Seg, 0x1DB2);
                h.AssertSame($"1DB2 case {n} {who}", 0);
                Assert.Equal(4, h.Commands.Count);
            }
            else
            {
                short pair = (short)(r.Next(5) == 0 ? r.Next(-2, 6) : r.Next(3));
                CombatHelpers.DrawPartBar(h.D, pair, h.Commands);
                h.Original.Call(Seg, 0x1DCF, (ushort)pair);
                h.AssertSame($"1DCF({pair}) case {n} {who}", 0);
            }
        }
    }

    // [DIFFERENTIAL] 0EDE:1DFF
    [GameDataFact]
    public void Part_marks_match_the_original()
    {
        var h = new CombatHelpersHarness();
        int both = 0;
        for (int n = 0; n < 400; n++)
        {
            var r = new Random(0x1DFF + n);
            h.Begin(r, Arrange);
            short part = (short)(r.Next(6) == 0 ? r.Next(-3, 9) : r.Next(6));
            string who = Who(h);
            CombatHelpers.DrawPartMark(h.D, part, h.Commands);
            h.Original.Call(Seg, 0x1DFF, (ushort)part);
            h.AssertSame($"1DFF({part}) case {n} {who}", 0);
            if (h.Commands.Count == 2) both++;
        }
        Assert.InRange(both, 100, 380); // parts below 10 draw only the frame
    }

    // [DIFFERENTIAL] 0EDE:1FC3
    [GameDataFact]
    public void Sparks_match_the_original_with_two_draws()
    {
        var h = new CombatHelpersHarness();
        int sparks = 0, hits = 0;
        for (int n = 0; n < 400; n++)
        {
            h.Begin(new Random(0x1FC3 + n), Arrange);
            string who = Who(h);
            CombatHelpers.Sparks(h.D, h.Random, h.Commands);
            h.Original.Call(Seg, 0x1FC3);
            hits += h.SparkHits();
            h.AssertSame($"1FC3 case {n} {who}", 2);
            sparks += h.Commands.Count;
        }
        Assert.InRange(sparks, 300, 700); // random(3) ≠ 0 in about two of three draws
        Assert.InRange(hits, 100, sparks - 50); // both outcomes of the pixel test
    }

    // [DIFFERENTIAL] 0EDE:2284
    // [DIFFERENTIAL] 0EDE:235F
    [GameDataFact]
    public void Object_positions_match_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 400; n++)
        {
            h.Begin(new Random(0x2284 + n), Arrange);
            string who = Who(h);
            if (n % 2 == 0)
            {
                CombatHelpers.PlaceRobotObject(h.D);
                h.Original.Call(Seg, 0x2284);
                h.AssertSame($"2284 case {n} {who}", 0);
            }
            else
            {
                CombatHelpers.PlaceShotObject(h.D);
                h.Original.Call(Seg, 0x235F);
                h.AssertSame($"235F case {n} {who}", 0);
            }
        }
    }

    // [DIFFERENTIAL] 0EDE:2333
    // [DIFFERENTIAL] 0EDE:23AA
    [GameDataFact]
    public void Objects_hidden_match_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 200; n++)
        {
            h.Begin(new Random(0x2333 + n), Arrange);
            string who = Who(h);
            if (n % 2 == 0)
            {
                CombatHelpers.HideRobot(h.D);
                h.Original.Call(Seg, 0x2333);
                h.AssertSame($"2333 case {n} {who}", 0);
            }
            else
            {
                CombatHelpers.HideShot(h.D);
                h.Original.Call(Seg, 0x23AA);
                h.AssertSame($"23AA case {n} {who}", 0);
            }
        }
    }

    private static readonly short[] Cells = [-3, -1, 0, 0, 1, 2, 5, 12, 23, 24, 24, 25, 25, 26, 27];

    // [DIFFERENTIAL] 1E7E:08D3
    [GameDataFact]
    public void ClearCell_matches_the_original()
    {
        var h = new CombatHelpersHarness();
        for (int n = 0; n < 300; n++)
        {
            var r = new Random(0x08D3 + n);
            h.Begin(r, Arrange);
            ushort x = (ushort)Cells[r.Next(Cells.Length)], y = (ushort)Cells[r.Next(Cells.Length)];
            CombatHelpers.ClearCell(h.D, x, y, h.Commands);
            h.Original.Call(Field, 0x08D3, x, y);
            h.AssertSame($"08D3({(short)x},{(short)y}) case {n}", 0);
            Assert.Single(h.Commands);
        }
    }

    // [DIFFERENTIAL] 1E7E:0E21
    [GameDataFact]
    public void Debris_matches_the_original_with_one_draw()
    {
        var h = new CombatHelpersHarness();
        int second = 0;
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(0x0E21 + n);
            h.Begin(r, Arrange);
            ushort x = (ushort)(r.Next(4) == 0 ? r.Next(0x10000) : r.Next(0, 320)), y = (ushort)r.Next(0, 200);
            CombatHelpers.Debris(h.Random, x, y, h.Commands);
            h.Original.Call(Field, 0x0E21, x, y);
            h.AssertSame($"0E21({x},{y}) case {n}", 1);
            if (h.Commands[0].A == 8) second++;
        }
        Assert.InRange(second, 50, 150); // random(1) gives 0 and 1
    }
}
