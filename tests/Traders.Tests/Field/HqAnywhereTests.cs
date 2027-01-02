using System.Security.Cryptography;
using System.Text;
using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Phases;
using Traders.Core.Rules;
using Traders.Core.State;
using Traders.RefEmu;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Field;

/// <summary>
/// #556: no allowed place is left for a player's first HQ (<see cref="HqAnywhere"/>). Made-up games, no original data: the field loop 0609:03E0
/// of the first week on the land of 0E31:0361, once with the bare rules of the original (each compared with it in
/// <see cref="PlantingDifferentialTests"/>, <c>PlantingAiHelpersDifferentialTests</c> and <c>Ai.PlantingDifferentialTests</c>) and once as the
/// game runs it. As long as nobody lacks an allowed place, both must be the same: data segment, random state, outputs and computing time.
/// Otherwise the bare phase need not end; the game's must, and everybody has an HQ.
/// </summary>
public class HqAnywhereTests(ITestOutputHelper output)
{
    /// <summary>Passes after which a round counts as endless (the longest that ends needs fewer than 1500, see the output).</summary>
    private const int Endless = 6000;

    private const byte Fire = 0x0A;

    /// <summary>The field's host; <paramref name="bare"/>: with the rules of the original alone. Humans are led by <see cref="Steer"/>.</summary>
    private sealed class TestHost(Action<FieldEvent> output, LogicCost cost, bool bare) : IPlantingHost
    {
        private readonly PlantingHost _host = new(output, cost);

        /// <summary>A human without an allowed place pressed fire for an HQ on a free field and got none.</summary>
        public int Refused { get; private set; }

        public LogicCost? Cost => cost;
        public void Emit(FieldEvent e) => _host.Emit(e);

        public void ComputerTurn(Dgroup d, short x, short y)
        {
            if (bare) PlantingAi.ComputerTurn(d, x, y, cost);
            else _host.ComputerTurn(d, x, y);
        }

        public bool CanPlaceHq(Dgroup d)
        {
            bool can = bare ? PlantingAiHelpers.CanPlant(d) : _host.CanPlaceHq(d);
            if (!can && d.U8(L.IsComputer + d.S8(L.ActivePlayer)) == 0 && !HqAnywhere.AnyAllowed(d) && HqAnywhere.IsFree(d, d.S8(L.LoopX), d.S8(L.LoopY))) Refused++;
            return can;
        }

        public bool HqBlocks(Dgroup d, short x, short y) => bare ? d.S8(FieldGrid.Kind + x * 6 + y) == 4 : _host.HqBlocks(d, x, y);
        public bool NoPlaceForHq(Dgroup d) => !bare && _host.NoPlaceForHq(d);
        public bool HasOwnNeighbour(Dgroup d, short x, short y) => _host.HasOwnNeighbour(d, x, y);
        public void ComputerPlacedHq(Dgroup d) => _host.ComputerPlacedHq(d);
        public void ComputerBoughtField(Dgroup d) => _host.ComputerBoughtField(d);
        public IEnumerable<FieldWait> PauseCheck(Dgroup d) => _host.PauseCheck(d);
        public IEnumerable<FieldWait> WaitLoop(Dgroup d, OriginalRandom random, short mode) => _host.WaitLoop(d, random, mode);

        public void ReadControls(Dgroup d)
        {
            _host.ReadControls(d);
            for (int p = 0; p < 4; p++)
                if (d.U8(L.IsComputer + p) == 0) d.Set(FieldCursor.Action + p, Steer(d, p));
        }
    }

    /// <summary>A human's action: to the nearest field that 074D allows, to the nearest free one if there is none, build, and leave at the HQ.</summary>
    private static byte Steer(Dgroup d, int p)
    {
        short x = d.S8(FieldCursor.CursorX + p), y = d.S8(FieldCursor.CursorY + p);
        if (d.U8(Planting.Mode + p) != 2) return Fire;
        bool allowed = HqAnywhere.AnyAllowed(d);
        var places = Cells(d).Where(c => allowed ? PlantingAiHelpers.CanPlant(d, c.X, c.Y) : d.S8(FieldGrid.Owner + c.X * 6 + c.Y) == -1)
            .OrderBy(c => Math.Abs(c.X - x) + Math.Abs(c.Y - y)).ToList();
        if (places.Count == 0) return 0xFF;
        var (tx, ty) = places[0];
        bool Hq(int cx, int cy) => d.S8(FieldGrid.Kind + cx * 6 + cy) == 4;
        if (ty > y && !Hq(x, y + 1)) return 3;
        if (ty < y && !Hq(x, y)) return 2;
        if (tx != x) return (byte)(tx > x ? 0 : 1);
        return ty == y ? Fire : (byte)(x + 1 < d.S16(FieldGrid.Columns) ? 0 : 1);
    }

    private static IEnumerable<(short X, short Y)> Cells(Dgroup d)
    {
        for (short x = 0; x < d.S16(FieldGrid.Columns); x++)
            for (short y = 0; y < d.S16(FieldGrid.Rows); y++)
                yield return (x, y);
    }

    private sealed record Course(bool Ended, int Passes, Dgroup State, uint Seed, long Cost, string Trace, int Refused, bool NoPlace);

    /// <summary>Runs the field loop on a copy of <paramref name="start"/>; NoPlace: some time a player still looked for an HQ and 074D allowed none.</summary>
    private static Course Play(Dgroup start, bool bare)
    {
        var d = new Dgroup((byte[])start.Bytes.Clone());
        var random = new OriginalRandom(new RecordedClock([])) { Seed = 12345 };
        using var trace = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var cost = new LogicCost();
        var host = new TestHost(e => trace.AppendData(Encoding.ASCII.GetBytes(e.ToString())), cost, bare);
        Planting.InitObjects(d, host);
        Planting.StartPositions(d);
        Planting.PlaceCursors(d, host);
        int n = 0;
        bool noPlace = false;
        for (; Planting.Running(d) && n < Endless; n++)
        {
            Planting.Pass(d, random, host);
            noPlace |= !HqAnywhere.AnyAllowed(d) && Enumerable.Range(0, 4).Any(p => d.U8(Planting.Mode + p) == 2);
        }
        return new Course(!Planting.Running(d), n, d, random.Seed, cost.Instructions, Convert.ToHexString(trace.GetHashAndReset()), host.Refused, noPlace);
    }

    /// <summary>The start of the first week: all free, no HQs, the last <paramref name="computers"/> seats computers, the others humans.</summary>
    private static Dgroup FirstWeek(int columns, int rows, int land, int oil, int computers, int seed)
    {
        var d = new Dgroup();
        d.Set(FieldGrid.Columns, (short)columns);
        d.Set(FieldGrid.Rows, (short)rows);
        d.Set(L.ComputerIq, (short)2);
        d.Set(0x08F1, (byte)land);
        d.Set(FieldCursor.TimeLimit, (byte)oil);
        d.Set(0x48A2, (byte)10);
        for (int i = 0; i < 54; i++)
        {
            d.Set(FieldGrid.Owner + i, (sbyte)-1);
            d.Set(FieldGrid.Kind + i, (sbyte)-2);
        }
        d.Set(FieldGrid.FreeFields, (byte)(columns * rows));
        // the kinds' yields by the quality of the soil and their second ware (made up, in the original's layout)
        sbyte[] yields = [2, 0, 1, 2, 0, 1, 2, 2, 1, 2, 0, 2];
        for (int i = 0; i < yields.Length; i++) d.Set(0x0902 + i, yields[i]);
        for (int k = 0; k < 3; k++) d.Set(0x08E7 + k, (byte)((k + 1) % 3));
        for (int p = 0; p < 4; p++)
        {
            d.Set(L.IsComputer + p, (byte)(p >= 4 - computers ? 1 : 0));
            d.Set(L.HqX + p, (sbyte)-1);
            d.Set(L.HqY + p, (sbyte)-1);
            d.Set(Planting.SoldX + p, (sbyte)-1);
            d.Set(Planting.Mode + p, (byte)2);
            d.Set(Planting.Purchase + p, (byte)1);
            d.Set(FieldCursor.TimeLeft + 2 * p, (short)40);
        }
        NewGameLand.Create(d, new OriginalRandom(new RecordedClock([])) { Seed = (uint)seed });
        return d;
    }

    private static void AssertCounters(Dgroup d)
    {
        int size = d.S16(FieldGrid.Columns) * d.S16(FieldGrid.Rows);
        int[] owners = [.. Cells(d).Select(c => (int)d.S8(FieldGrid.Owner + c.X * 6 + c.Y))];
        Assert.Equal(size, owners.Length);
        Assert.Equal(owners.Count(o => o == -1), d.U8(FieldGrid.FreeFields));
        for (int p = 0; p < 4; p++) Assert.Equal(owners.Count(o => o == p), d.U8(FieldGrid.OwnedFields + p));
    }

    /// <summary>Every size of the field, both kinds of land, with and without oil, one to four computers (the others humans).</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void First_week_ends_on_every_field_and_changes_only_without_an_allowed_place(int land, int oil)
    {
        int played = 0, lacking = 0, endless = 0, withHumans = 0, longest = 0, sideBySide = 0, refusedBare = 0;
        for (int columns = 4; columns <= 9; columns++)
            for (int rows = 3; rows <= 6; rows++)
                for (int computers = 1; computers <= 4; computers++)
                    for (int seed = 1; seed <= (columns * rows <= 16 ? 40 : 4); seed++)
                    {
                        var start = FirstWeek(columns, rows, land, oil, computers, seed);
                        string what = $"{columns} x {rows}, land {land}, oil {oil}, {computers} computers, seed {seed}";
                        played++;
                        var bare = Play(start, bare: true);
                        var game = Play(start, bare: false);
                        Assert.True(game.Ended, $"{what}: the phase does not end");
                        longest = Math.Max(longest, game.Passes);
                        if (!bare.NoPlace)
                        {
                            Assert.True(bare.Ended, $"{what}: the bare phase does not end");
                            Assert.Equal((bare.Passes, bare.Seed, bare.Cost, bare.Trace), (game.Passes, game.Seed, game.Cost, game.Trace));
                            Assert.True(bare.State.Bytes.AsSpan().SequenceEqual(game.State.Bytes), $"{what}: the data segment differs");
                            continue;
                        }
                        lacking++;
                        refusedBare += bare.Refused;
                        if (!bare.Ended)
                        {
                            endless++;
                            if (computers < 4) withHumans++;
                        }
                        Assert.Equal(0, game.Refused);
                        var d = game.State;
                        for (int p = 0; p < 4; p++)
                        {
                            int cell = d.S8(L.HqX + p) * 6 + d.S8(L.HqY + p);
                            Assert.True(d.S8(L.HqX + p) >= 0, $"{what}: player {p} has no HQ");
                            Assert.Equal((p, 4, 3), (d.S8(FieldGrid.Owner + cell), d.S8(FieldGrid.Kind + cell), d.S8(L.FieldQuality + cell)));
                        }
                        if (Cells(d).Any(c => c.X > 0 && d.S8(FieldGrid.Kind + c.X * 6 + c.Y) == 4 && d.S8(FieldGrid.Kind + (c.X - 1) * 6 + c.Y) == 4)) sideBySide++;
                        AssertCounters(d);
                    }
        output.WriteLine($"{played} first weeks, {lacking} lacking an allowed place, {endless} of them endless with the original's rules ({withHumans} with humans, " +
            $"{refusedBare} refusals); HQs side by side {sideBySide}; passes at most {longest}");
        Assert.True(endless >= 20 && withHumans >= 10 && refusedBare > 0, $"only {endless} endless phases, {withHumans} with humans");
    }

    /// <summary>A player without an HQ and not one free field: the phase ends, nothing is built, the field stays as it was.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void Without_any_free_field_the_phase_ends(byte computer, int oil)
    {
        var d = FirstWeek(4, 3, 0, oil, 4, 1);
        foreach (var (x, y) in Cells(d)) FieldGrid.Set(d, x, y, (short)(x % 3), -2);
        for (int p = 0; p < 3; p++)
        {
            FieldGrid.Set(d, (short)p, 1, (short)p, 4);
            d.Set(L.HqX + p, (byte)p);
            d.Set(L.HqY + p, (byte)1);
            d.Set(Planting.Mode + p, (byte)3);
        }
        d.Set(L.IsComputer + 3, computer);
        Assert.False(Play(d, bare: true).Ended);
        var game = Play(d, bare: false);
        Assert.True(game.Ended);
        Assert.Equal(-1, game.State.S8(L.HqX + 3));
        Assert.Equal(6, game.State.U8(Planting.Mode + 3));
        Assert.True(d.Bytes.AsSpan(FieldGrid.Owner, 54).SequenceEqual(game.State.Bytes.AsSpan(FieldGrid.Owner, 54)));
        Assert.True(d.Bytes.AsSpan(FieldGrid.Kind, 54).SequenceEqual(game.State.Bytes.AsSpan(FieldGrid.Kind, 54)));
        AssertCounters(game.State);
    }

    /// <summary>
    /// Four HQs side by side across the whole field: with the original's rule nobody gets from one half to the other, and a
    /// computer that wants to go there steps to and fro for ever. Here it takes the free field above, plants its land there and comes home.
    /// </summary>
    [Fact]
    public void Headquarters_side_by_side_do_not_wall_the_field()
    {
        for (int p = 0; p < 4; p++)
        {
            var d = FirstWeek(4, 5, 0, 0, 4, 1);
            for (int q = 0; q < 4; q++)
            {
                FieldGrid.Set(d, (short)q, 2, (short)q, 4);
                d.Set(L.FieldQuality + 6 * q + 2, (byte)3);
                d.Set(L.HqX + q, (byte)q);
                d.Set(L.HqY + q, (byte)2);
                d.Set(Planting.Mode + q, (byte)(q == p ? 3 : 6));
            }
            foreach (var (x, y) in Cells(d))
                if (y != 2 && (x, y) != (p, 0)) FieldGrid.Set(d, x, y, x, -2);
            d.Set(L.Stock + 8 * p, (short)60);
            d.Set(L.Stock + 8 * p + 2, (short)60);
            d.Set(L.Stock + 8 * p + 4, (short)60);
            Assert.False(Play(d, bare: true).Ended);
            var game = Play(d, bare: false);
            Assert.True(game.Ended, $"player {p}");
            Assert.Equal(p, game.State.S8(FieldGrid.Owner + 6 * p));
            AssertCounters(game.State);
        }
    }

    /// <summary>
    /// Fields in play with at least two HQs side by side: the contest's second field round (moves cost nothing) and the planting phase, without
    /// oil consumption and with it. Together with the end of the endless walk (<see cref="TargetLoop"/>, #554) every round ends, and every
    /// winner of the contest gets one field. Counter-check, red: HQs side by side block as in the original.
    /// </summary>
    [Theory]
    [InlineData(4, 3)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    [InlineData(8, 6)]
    public void Every_round_ends_with_headquarters_side_by_side(int columns, int rows)
    {
        int longest = 0, endless = 0, bareRounds = 0;
        var r = new Random(columns * 100 + rows);
        for (int n = 0; n < 6000; n++)
        {
            bool contest = n % 3 == 0;
            var d = FirstWeek(columns, rows, n % 2, n % 3 == 1 ? 0 : 1, 4, r.Next(1, int.MaxValue));
            short x0 = (short)r.Next(columns - 1), y0 = (short)r.Next(rows);
            for (int p = 0; p < 4; p++)
            {
                short x, y;
                do (x, y) = p == 0 ? (x0, y0) : p == 1 ? ((short)(x0 + 1), y0) : ((short)r.Next(columns), (short)r.Next(rows));
                while (!HqAnywhere.IsFree(d, x, y));
                FieldGrid.Set(d, x, y, (short)p, 4);
                d.Set(L.FieldQuality + 6 * x + y, (byte)3);
                d.Set(L.HqX + p, (byte)x);
                d.Set(L.HqY + p, (byte)y);
                d.Set(0x40F6 + 2 * p, (short)r.Next(3));
                d.Set(L.Rockets + 2 * p, (short)r.Next(4));
                for (int w = 0; w < 4; w++) d.Set(L.Stock + 8 * p + 2 * w, (short)r.Next(60));
            }
            int free = r.Next(1, 7);
            foreach (var (x, y) in Cells(d).OrderBy(_ => r.Next()).ToList())
                if (d.U8(FieldGrid.FreeFields) > free && HqAnywhere.IsFree(d, x, y)) FieldGrid.Set(d, x, y, (short)r.Next(4), -2);
            int winners = r.Next(1, 16);
            for (int p = 0; p < 4; p++)
            {
                bool plays = !contest || (winners >> p & 1) != 0;
                d.Set(Planting.Mode + p, (byte)(contest ? plays ? 5 : 6 : 3));
                d.Set(Planting.Purchase + p, (byte)(contest ? plays ? 1 : 0 : r.Next(2)));
                if (contest) continue;
                int count = 0; // land of the player that the computer wants to plant (135D:0935)
                foreach (var (x, y) in Cells(d))
                {
                    int cell = 6 * x + y;
                    if (d.S8(FieldGrid.Owner + cell) != p || d.S8(FieldGrid.Kind + cell) == 4 || r.Next(2) == 0) continue;
                    d.Set(0x4654 + 54 * p + count, (byte)x);
                    d.Set(0x472C + 54 * p + count, (byte)y);
                    d.Set(0x2F31 + 54 * p + count, (byte)r.Next(3));
                    count++;
                }
                d.Set(0x48EC + 2 * p, (short)count);
            }
            d.Set(Planting.NoTime, (byte)(contest ? 1 : 0));

            var game = Play(d, bare: false);
            Assert.True(game.Ended, $"{columns} x {rows}, field {n}: the round does not end");
            longest = Math.Max(longest, game.Passes);
            AssertCounters(game.State);
            if (contest && free >= 4)
                for (int p = 0; p < 4; p++)
                    Assert.Equal(d.U8(FieldGrid.OwnedFields + p) + (winners >> p & 1), game.State.U8(FieldGrid.OwnedFields + p));
            if (n % 100 > 1) continue;
            bareRounds++;
            if (!Play(d, bare: true).Ended) endless++;
        }
        output.WriteLine($"{columns} x {rows}: passes at most {longest}; with the original's rules {endless} of {bareRounds} are endless");
        Assert.True(endless > 0);
    }

    /// <summary>
    /// The contest's second field round with two HQs side by side, only player 2 chooses (WEH-2, #566): where <see cref="TargetLoop"/> holds the
    /// target, it works out the action anew with the original's block, and <see cref="HqAnywhere.StraightOn"/> has to correct it afterwards.
    /// Counter-check, red: StraightOn before Chosen in <see cref="PlantingHost.ComputerTurn"/> – the computer steps to and fro for ever.
    /// </summary>
    [Fact]
    public void Held_target_goes_straight_past_headquarters_side_by_side()
    {
        var d = FirstWeek(4, 5, 0, 1, 4, 1);
        foreach (var (x, y) in Cells(d)) d.Set(L.FieldQuality + 6 * x + y, (byte)1);
        (short X, short Y)[] hqs = [(1, 1), (2, 1), (1, 2), (2, 3)];
        for (int p = 0; p < 4; p++)
        {
            var (x, y) = hqs[p];
            FieldGrid.Set(d, x, y, (short)p, 4);
            d.Set(L.FieldQuality + 6 * x + y, (byte)3);
            d.Set(L.HqX + p, (byte)x);
            d.Set(L.HqY + p, (byte)y);
            d.Set(Planting.Mode + p, (byte)(p == 2 ? 5 : 6));
            d.Set(Planting.Purchase + p, (byte)(p == 2 ? 1 : 0));
        }
        string[] land = ["1.21", ".HH.", "0H11", "13H2", "22.3"]; // the owner, H: an HQ, '.': free
        foreach (var (x, y) in Cells(d))
            if (char.IsDigit(land[y][x])) FieldGrid.Set(d, x, y, (short)(land[y][x] - '0'), -2);
        d.Set(Planting.NoTime, (byte)1);
        var game = Play(d, bare: false);
        Assert.True(game.Ended, "the round does not end");
        Assert.Equal(d.U8(FieldGrid.OwnedFields + 2) + 1, game.State.U8(FieldGrid.OwnedFields + 2));
        AssertCounters(game.State);
    }

    /// <summary>A single HQ blocks as in the original, two or more side by side do not; an HQ above or below makes no difference.</summary>
    [Fact]
    public void Only_a_single_headquarters_blocks()
    {
        var d = FirstWeek(5, 4, 0, 0, 4, 1);
        void Hq(short x, short y) => FieldGrid.Set(d, x, y, 0, 4);
        Hq(1, 1);
        Hq(1, 2);
        Hq(3, 1);
        foreach (var (x, y) in Cells(d)) Assert.Equal(d.S8(FieldGrid.Kind + 6 * x + y) == 4, HqAnywhere.Blocks(d, x, y));
        Hq(2, 1);
        foreach (var (x, y) in Cells(d)) Assert.Equal((x, y) == (1, 2), HqAnywhere.Blocks(d, x, y));
    }

    /// <summary>
    /// The same standstill in the original: where the bare phase stands, 135D:000E chooses "fire" for the computer, 0609:069F refuses
    /// (for a human too), and neither changes a byte – so the next pass is the same.
    /// </summary>
    // [DIFFERENTIAL] 135D:000E – the computer without an allowed place for its HQ (#556)
    // [DIFFERENTIAL] 0609:069F – the HQ refused (#556)
    [GameDataFact]
    public void The_original_fires_in_vain_for_ever()
    {
        var o = OriginalProgram.LoadOnly(TestGameData.DosDir);
        int computers = 0, humans = 0;
        for (int seed = 1; computers < 5 || humans < 5; seed++)
        {
            Assert.True(seed < 2000);
            var stand = Play(FirstWeek(4, 3, 0, 1, seed % 2 == 0 ? 4 : 2, seed), bare: true);
            if (stand.Ended) continue;
            for (int i = 0; i < L.Size; i++) o.WriteByte((ushort)i, stand.State.Bytes[i]);
            for (int p = 0; p < 4; p++)
            {
                if (stand.State.U8(Planting.Mode + p) != 2) continue;
                bool computer = stand.State.U8(L.IsComputer + p) == 1;
                short x = stand.State.S8(FieldCursor.CursorX + p), y = stand.State.S8(FieldCursor.CursorY + p);
                o.WriteByte(L.ActivePlayer, (byte)p);
                byte[]? before = null;
                for (int pass = 0; pass < 5; pass++)
                {
                    if (computer) o.Call(0x135D, 0x000E, (ushort)x, (ushort)y);
                    Assert.Equal(Fire, o.ReadByte((ushort)(FieldCursor.Action + p)));
                    o.Call(0x0609, 0x069F);
                    byte[] after = o.DataSegment()[..L.Size];
                    if (before is not null) Assert.True(before.AsSpan().SequenceEqual(after), $"seed {seed}, player {p}, pass {pass}");
                    before = after;
                }
                Assert.Equal(0xFF, o.ReadByte((ushort)(L.HqX + p)));
                if (computer) computers++;
                else humans++;
            }
        }
        output.WriteLine($"{computers} computers and {humans} humans without a place");
    }
}
