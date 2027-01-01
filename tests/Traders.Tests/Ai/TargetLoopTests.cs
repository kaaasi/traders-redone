using System.Security.Cryptography;
using Traders.Core;
using Traders.Core.Ai;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Rules;
using Traders.Core.State;
using Traders.RefEmu;
using Xunit.Abstractions;
using Controls = Traders.Core.Input.ControlReader;

namespace Traders.Tests.Ai;

/// <summary>
/// #554: a computer's figure walks to and fro between two targets for ever (<see cref="TargetLoop"/>). Made-up fields, no original
/// data: the field loop 0609:03E0 once with the bare choice 135D:000E (compared with the original in
/// <see cref="PlantingDifferentialTests"/>) and once as the game runs it. Where the bare choice ends, both must be the same pass
/// by pass: data segment, random state, outputs and computing time. Where it never ends, the game's must.
/// </summary>
public class TargetLoopTests(ITestOutputHelper output)
{
    /// <summary>Passes after which the bare choice counts as endless (the longest that ends needs fewer than 1000, see the output).</summary>
    private const int Endless = 6000;

    private const int WantKind = 0x40F6, CandCount = 0x48EC, CandX = 0x4654, CandY = 0x472C, CandKind = 0x2F31, LimitHigh = 0x48A2,
        TargetX = 0x40CE, TargetY = 0x40D6;

    /// <summary>The field's host without <see cref="TargetLoop"/>: the computer's turn is 135D:000E alone.</summary>
    private sealed class BareHost(Action<FieldEvent> output, LogicCost cost) : IPlantingHost
    {
        private readonly PlantingHost _host = new(output, cost);
        public LogicCost? Cost => cost;
        public void Emit(FieldEvent e) => output(e);
        public void ComputerTurn(Dgroup d, short x, short y) => PlantingAi.ComputerTurn(d, x, y, cost);
        public bool CanPlaceHq(Dgroup d) => _host.CanPlaceHq(d);
        public bool HasOwnNeighbour(Dgroup d, short x, short y) => _host.HasOwnNeighbour(d, x, y);
        public void ComputerPlacedHq(Dgroup d) => _host.ComputerPlacedHq(d);
        public void ComputerBoughtField(Dgroup d) => _host.ComputerBoughtField(d);
        public void ReadControls(Dgroup d) => _host.ReadControls(d);
        public IEnumerable<FieldWait> PauseCheck(Dgroup d) => _host.PauseCheck(d);
        public IEnumerable<FieldWait> WaitLoop(Dgroup d, OriginalRandom random, short mode) => _host.WaitLoop(d, random, mode);
    }

    private sealed record Course(bool Ended, int Passes, Dgroup State, uint Seed, byte[] Trace);

    /// <summary>Runs the field loop on a copy of <paramref name="start"/> for at most <paramref name="limit"/> passes.</summary>
    private static Course Play(Dgroup start, bool bare, int limit = Endless, Action<Dgroup, int>? eachPass = null)
    {
        var d = new Dgroup((byte[])start.Bytes.Clone());
        var random = new OriginalRandom(new RecordedClock([])) { Seed = 12345 };
        using var trace = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var cost = new LogicCost();
        void Output(FieldEvent e) => trace.AppendData(System.Text.Encoding.ASCII.GetBytes(e.ToString()));
        IPlantingHost host = bare ? new BareHost(Output, cost) : new PlantingHost(Output, cost);
        Planting.InitObjects(d, host);
        Planting.StartPositions(d);
        Planting.PlaceCursors(d, host);
        int n = 0;
        for (; Planting.Running(d) && n < limit; n++)
        {
            eachPass?.Invoke(d, n);
            Planting.Pass(d, random, host);
            trace.AppendData(d.Bytes);
            trace.AppendData(BitConverter.GetBytes(random.Seed));
            trace.AppendData(BitConverter.GetBytes(cost.Instructions));
        }
        return new Course(!Planting.Running(d), n, d, random.Seed, trace.GetHashAndReset());
    }

    private static void SetField(Dgroup d, int x, int y, int owner, int kind) => FieldGrid.Set(d, (short)x, (short)y, (short)owner, (short)kind);

    /// <summary>An empty field of the given size: all free, all players computers without an HQ, no wait between the passes.</summary>
    private static Dgroup Empty(int columns, int rows)
    {
        var d = new Dgroup();
        d.Set(FieldGrid.Columns, (short)columns);
        d.Set(FieldGrid.Rows, (short)rows);
        d.Set(DgroupLayout.ComputerIq, (short)2);
        d.Set(LimitHigh, (byte)10);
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
            d.Set(DgroupLayout.IsComputer + p, (byte)1);
            d.Set(DgroupLayout.HqX + p, (sbyte)-1);
            d.Set(DgroupLayout.HqY + p, (sbyte)-1);
            d.Set(Planting.SoldX + p, (sbyte)-1);
        }
        return d;
    }

    /// <summary>
    /// A field in play: land of a new game (0E31:0361), every player with an HQ (never two side by side, as 0609:074D demands) and
    /// some land, few fields free. Two HQs stand across a corner where possible: only then a figure can step to and fro.
    /// </summary>
    private static Dgroup InPlay(Random r)
    {
        int columns = r.Next(5, 10), rows = r.Next(4, 7);
        var d = Empty(columns, rows);
        NewGameLand.Create(d, new OriginalRandom(new RecordedClock([])) { Seed = (uint)r.Next() });
        for (int p = 0, tries = 0; p < 4; tries++)
        {
            int x = r.Next(columns), y = r.Next(rows);
            if (p == 1 && tries < 20)
            {
                x = d.S8(DgroupLayout.HqX) + (r.Next(2) == 0 ? 1 : -1);
                y = d.S8(DgroupLayout.HqY) + 1;
                if (x < 0 || x >= columns || y >= rows) continue;
            }
            d.Set(DgroupLayout.FieldQuality + x * 6 + y, (byte)3);
            d.Set(DgroupLayout.LoopX, (byte)x);
            d.Set(DgroupLayout.LoopY, (byte)y);
            if (!PlantingAiHelpers.CanPlant(d)) continue;
            SetField(d, x, y, p, 4);
            d.Set(DgroupLayout.HqX + p, (byte)x);
            d.Set(DgroupLayout.HqY + p, (byte)y);
            d.Set(WantKind + 2 * p, (short)r.Next(3));
            d.Set(DgroupLayout.Rockets + 2 * p, (short)r.Next(4));
            for (int w = 0; w < 4; w++) d.Set(DgroupLayout.Stock + 8 * p + 2 * w, (short)r.Next(60));
            p++;
        }
        int free = r.Next(1, 9);
        foreach (int cell in Enumerable.Range(0, columns * rows).OrderBy(_ => r.Next()))
        {
            int x = cell % columns, y = cell / columns;
            if (d.U8(FieldGrid.FreeFields) <= free) break;
            if (d.S8(FieldGrid.Owner + x * 6 + y) == -1) SetField(d, x, y, r.Next(4), r.Next(-1, 4) is var k && k < 0 ? -2 : k);
        }
        return d;
    }

    /// <summary>The second field round of the contest (0609:0080) for the players of the bit set <paramref name="winners"/>.</summary>
    private static Dgroup Contest(Random r, int winners)
    {
        var d = InPlay(r);
        for (int p = 0; p < 4; p++)
        {
            bool wins = (winners >> p & 1) != 0;
            d.Set(Planting.Mode + p, (byte)(wins ? 5 : 6));
            d.Set(Planting.Purchase + p, (byte)(wins ? 1 : 0));
        }
        d.Set(Planting.NoTime, (byte)1);
        return d;
    }

    /// <summary>The planting phase without oil consumption: purchases, candidates to plant, the way home.</summary>
    private static Dgroup Week(Random r)
    {
        var d = InPlay(r);
        for (int p = 0; p < 4; p++)
        {
            d.Set(Planting.Mode + p, (byte)3);
            d.Set(Planting.Purchase + p, (byte)r.Next(2));
            int n = 0;
            for (int x = 0; x < d.S16(FieldGrid.Columns); x++)
                for (int y = 0; y < d.S16(FieldGrid.Rows); y++)
                {
                    int cell = x * 6 + y;
                    if (d.S8(FieldGrid.Owner + cell) != p || d.S8(FieldGrid.Kind + cell) == 4 || r.Next(2) == 0) continue;
                    d.Set(CandX + 54 * p + n, (byte)x);
                    d.Set(CandY + 54 * p + n, (byte)y);
                    d.Set(CandKind + 54 * p + n, (byte)r.Next(d.U8(DgroupLayout.FieldQuality + cell) == 3 ? 3 : 4));
                    n++;
                }
            d.Set(CandCount + 2 * p, (short)n);
        }
        return d;
    }

    /// <summary>The first week without oil consumption on the land of a new game: the four computers look for their HQ.</summary>
    private static Dgroup FirstWeek(Random r)
    {
        var d = Empty(r.Next(6, 10), r.Next(5, 7));
        NewGameLand.Create(d, new OriginalRandom(new RecordedClock([])) { Seed = (uint)r.Next() });
        for (int p = 0; p < 4; p++)
        {
            d.Set(Planting.Mode + p, (byte)2);
            d.Set(Planting.Purchase + p, (byte)1);
        }
        return d;
    }

    /// <summary>
    /// Walks the bare choice of player <paramref name="p"/> from its HQ until the figure acts (null) or comes to a place again
    /// (the places it repeats from then on, with the action chosen at each).
    /// </summary>
    private static List<(short X, short Y, sbyte Action)>? Loop(Dgroup start, int p)
    {
        var d = new Dgroup((byte[])start.Bytes.Clone());
        d.Set(DgroupLayout.ActivePlayer, (byte)p);
        short x = d.S8(DgroupLayout.HqX + p), y = d.S8(DgroupLayout.HqY + p);
        var way = new List<(short X, short Y, sbyte Action)>();
        for (;;)
        {
            int before = way.FindIndex(w => w.X == x && w.Y == y);
            if (before >= 0) return way[before..];
            PlantingAi.ComputerTurn(d, x, y);
            sbyte action = d.S8(FieldCursor.Action + p);
            way.Add((x, y, action));
            switch (action)
            {
                case 0: x++; break;
                case 1: x--; break;
                case 2: y--; break;
                case 3: y++; break;
                default: return null;
            }
        }
    }

    /// <summary>A contest whose only winner never reaches a field in the original, and the places he repeats.</summary>
    private static IEnumerable<(Dgroup Start, int Winner, List<(short X, short Y, sbyte Action)> Loop)> EndlessContests(int seed)
    {
        for (var r = new Random(seed); ; )
        {
            int p = r.Next(4);
            var d = Contest(r, 1 << p);
            if (Loop(d, p) is { } loop) yield return (d, p, loop);
        }
    }

    [Theory]
    [InlineData("contest", 400_000, 10)]
    [InlineData("week", 150_000, 10)]
    [InlineData("first week", 200, 0)]
    public void Only_an_endless_walk_changes_and_it_ends(string round, int fields, int endlessAtLeast)
    {
        var r = new Random(554);
        int endless = 0, played = 0, longest = 0, repaired = 0;
        for (int n = 0; n < fields; n++)
        {
            int winners = r.Next(4) == 0 ? r.Next(1, 16) : 1 << r.Next(4);
            var start = round switch { "contest" => Contest(r, winners), "week" => Week(r), _ => FirstWeek(r) };
            // all fields with a figure that walks in a circle, and a sample of the others
            bool circle = round != "first week" && Enumerable.Range(0, 4).Any(p => start.U8(Planting.Mode + p) != 6 && Loop(start, p) is not null);
            if (!circle && round != "first week" && n % (fields / 200) != 0) continue;
            played++;
            var bare = Play(start, bare: true);
            var game = Play(start, bare: false);
            Assert.True(game.Ended, $"{round} {n}: the round does not end");
            if (bare.Ended)
            {
                longest = Math.Max(longest, bare.Passes);
                Assert.True(bare.Passes == game.Passes && bare.Seed == game.Seed, $"{round} {n}: {bare.Passes} and {game.Passes} passes");
                Assert.True(bare.Trace.AsSpan().SequenceEqual(game.Trace), $"{round} {n}: the course differs");
                continue;
            }
            endless++;
            repaired = Math.Max(repaired, game.Passes);
        }
        output.WriteLine($"{round}: {played} of {fields} fields played, {endless} endless in the original; passes at most {longest}, of the repaired {repaired}");
        Assert.True(endless >= endlessAtLeast, $"{round}: only {endless} endless fields");
    }

    /// <summary>
    /// Planting a field with the kind it already has leaves owners and kinds as they were, so only the figure's own action tells
    /// that its walk is new: it crosses the same places on its way to the next field and home, but it does not loop (WH-1).
    /// </summary>
    [Fact]
    public void Planting_the_same_kind_again_is_no_loop()
    {
        const int Player = 0, Kind = 1, HqColumn = 3, Row = 2;
        int[] columns = [5, 1]; // on both sides of the HQ, so the way to the second field leads back over the same places
        var start = Empty(8, 6);
        for (int p = 1; p < 4; p++) start.Set(Planting.Mode + p, (byte)6);
        SetField(start, HqColumn, Row, Player, 4);
        start.Set(DgroupLayout.HqX + Player, (sbyte)HqColumn);
        start.Set(DgroupLayout.HqY + Player, (sbyte)Row);
        start.Set(Planting.Mode + Player, (byte)3);
        for (int n = 0; n < columns.Length; n++)
        {
            SetField(start, columns[n], Row, Player, Kind);
            start.Set(CandX + 54 * Player + n, (byte)columns[n]);
            start.Set(CandY + 54 * Player + n, (byte)Row);
            start.Set(CandKind + 54 * Player + n, (byte)Kind);
        }
        start.Set(CandCount + 2 * Player, (short)columns.Length);
        for (int w = 0; w < 4; w++) start.Set(DgroupLayout.Stock + 8 * Player + 2 * w, (short)50);

        var original = Play(start, bare: true);
        var game = Play(start, bare: false);

        // the case is the one meant: both fields planted and paid for, owners and kinds as before
        static int Stock(Dgroup d) => Enumerable.Range(0, 4).Sum(w => d.S16(DgroupLayout.Stock + 8 * Player + 2 * w));
        Assert.True(original.Ended);
        Assert.Equal(Stock(start) - columns.Length * start.S8(Planting.PlantCost), Stock(original.State));
        Assert.True(start.Bytes.AsSpan(FieldGrid.Owner, 54).SequenceEqual(original.State.Bytes.AsSpan(FieldGrid.Owner, 54)));
        Assert.True(start.Bytes.AsSpan(FieldGrid.Kind, 54).SequenceEqual(original.State.Bytes.AsSpan(FieldGrid.Kind, 54)));
        Assert.True(game.Ended, "the round does not end");
        Assert.Equal(original.Trace, game.Trace);
    }

    /// <summary>The winner gets one free field, one of those the original rates best, and nothing else changes on the field.</summary>
    [Fact]
    public void The_winner_of_an_endless_contest_takes_one_of_the_best_free_fields()
    {
        foreach (var (start, p, _) in EndlessContests(1).Take(10))
        {
            var end = Play(start, bare: false).State;
            var d = new Dgroup((byte[])start.Bytes.Clone());
            d.Set(DgroupLayout.ActivePlayer, (byte)p);
            var best = new HashSet<int>();
            for (short x = 0; x < d.S16(FieldGrid.Columns); x++)
                for (short y = 0; y < d.S16(FieldGrid.Rows); y++)
                {
                    PlantingAi.ComputerTurn(d, x, y);
                    best.Add(d.S16(TargetX + 2 * p) * 6 + d.S16(TargetY + 2 * p));
                }
            int[] changed = [.. Enumerable.Range(0, 54).Where(c => start.U8(FieldGrid.Owner + c) != end.U8(FieldGrid.Owner + c))];
            int taken = Assert.Single(changed);
            Assert.Contains(taken, best);
            Assert.Equal(-1, start.S8(FieldGrid.Owner + taken));
            Assert.Equal(p, end.S8(FieldGrid.Owner + taken));
            Assert.Equal(start.U8(FieldGrid.FreeFields) - 1, end.U8(FieldGrid.FreeFields));
            Assert.Equal(start.U8(FieldGrid.OwnedFields + p) + 1, end.U8(FieldGrid.OwnedFields + p));
            Assert.True(start.Bytes.AsSpan(FieldGrid.Kind, 54).SequenceEqual(end.Bytes.AsSpan(FieldGrid.Kind, 54)));
        }
    }

    /// <summary>
    /// While a human still chooses, the field can change: the computer's figure goes on pacing as in the original. Once the human
    /// has left at his HQ nothing can change any more, and the computer takes its field.
    /// </summary>
    [Fact]
    public void A_human_still_choosing_is_waited_for()
    {
        const byte Insert = 0x52; // fire of the cursor keys
        const int Leaves = 700;
        foreach (var (start, p, _) in EndlessContests(2).Take(5))
        {
            int human = (p + 1) % 4;
            start.Set(DgroupLayout.IsComputer + human, (byte)0);
            start.Set(Controls.ControlType + human, (byte)KeyControls.RightKeys);
            start.Set(Planting.Mode + human, (byte)5);
            start.Set(Planting.Purchase + human, (byte)1);
            void Keys(Dgroup d, int pass) => d.Set(Controls.KeyTable + Insert, (byte)(pass == Leaves ? 1 : 0));

            Assert.Equal(Play(start, bare: true, Leaves, Keys).Trace, Play(start, bare: false, Leaves, Keys).Trace);
            Assert.False(Play(start, bare: true, Endless, Keys).Ended);
            var game = Play(start, bare: false, Endless, Keys);
            Assert.InRange(game.Passes, Leaves + 1, Leaves + 600);
            Assert.Equal(start.U8(FieldGrid.OwnedFields + p) + 1, game.State.U8(FieldGrid.OwnedFields + p));
            Assert.Equal(start.U8(FieldGrid.OwnedFields + human), game.State.U8(FieldGrid.OwnedFields + human));
        }
    }

    /// <summary>The cause in the original: at every place of the circle 135D:000E chooses the step to the next one, whatever was before.</summary>
    // [DIFFERENTIAL] 135D:000E – the endless walk of #554
    [GameDataFact]
    public void The_original_chooses_the_endless_walk_too()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        foreach (var (start, player, loop) in EndlessContests(3).Take(10))
        {
            start.Set(DgroupLayout.ActivePlayer, (byte)player);
            for (int i = 0; i < DgroupLayout.Size; i++) p.WriteByte((ushort)i, start.Bytes[i]);
            Assert.True(loop.Count >= 2);
            for (int round = 0; round < 2; round++)
                foreach (var (x, y, action) in loop)
                {
                    p.Call(0x135D, 0x000E, (ushort)x, (ushort)y);
                    Assert.Equal(action, unchecked((sbyte)p.ReadByte((ushort)(FieldCursor.Action + player))));
                }
        }
    }
}
