using Traders.Core.Field;
using Traders.Core.Robots.Combat;
using Traders.Core.Robots.Field;
using Traders.RefEmu;
using Traders.Tests.Robots.Phase;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Combat;

/// <summary>
/// The flow routines of the battle one by one against the original (lane kampf part 1; finding docs/routines/0EDE_0009_kampf.md,
/// <see cref="BattleHarness"/>), on the state of a real battle entry with arranged fields; each case has its own seed. The
/// whole battle frame by frame: <c>RobotPhaseFrameDifferentialTests</c>.
/// </summary>
public class BattleDifferentialTests(ITestOutputHelper output)
{
    private const int Seed = 0x0EDE0009;

    private static readonly int[] Flags =
    [
        Traders.Core.Input.ControlReader.FlagRight, Traders.Core.Input.ControlReader.FlagLeft, Traders.Core.Input.ControlReader.FlagUp,
        Traders.Core.Input.ControlReader.FlagDown, Traders.Core.Input.ControlReader.FlagFire,
    ];

    private static ushort Grid(int x, int y) => (ushort)(BattleFieldLayout.Grid + 26 * x + y);

    private static void SetPlayer(OriginalProgram o, int p) => o.WriteByte(L.ActivePlayer, (byte)p);

    private static void RandomBytes(OriginalProgram o, Random r, int at, int count, Func<Random, int> value)
    {
        for (int i = 0; i < count; i++) o.WriteByte((ushort)(at + i), (byte)value(r));
    }

    private static void RandomWords(OriginalProgram o, Random r, int at, int count, Func<Random, int> value)
    {
        for (int i = 0; i < count; i++) o.WriteWord((ushort)(at + 2 * i), (ushort)value(r));
    }

    /// <summary>Random grid bytes with every value / 8 of 0..1Fh and random low bits.</summary>
    internal static void RandomGrid(OriginalProgram o, Random r)
    {
        for (int x = 0; x < 26; x++)
            for (int y = 0; y < 26; y++)
                if (r.Next(3) != 0) o.WriteByte(Grid(x, y), (byte)r.Next(256));
    }

    /// <summary>
    /// 0EDE:1C2D – loot of DS:37AA (players −1…4) with stocks around the limit 3E7h and negative, loot positive and negative,
    /// money with a carry into the high word and negative.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:1C2D
    [GameDataFact]
    public void Payout_matches_the_original()
    {
        var h = new BattleHarness();
        int capped = 0;
        for (int n = 0; n < 300; n++)
        {
            var r = new Random(Seed + n);
            int p = n < 280 ? n % 4 : r.Next(-1, 5);
            h.Begin(r, (o, rr) =>
            {
                SetPlayer(o, p);
                RandomWords(o, rr, L.Stock, 16, x => x.Next(4) switch { 0 => x.Next(990, 1000), 1 => x.Next(-40, 40), _ => x.Next(1200) });
                RandomWords(o, rr, L.Robot3D22, 16, x => x.Next(3) == 0 ? x.Next(-50, 50) : x.Next(60));
                RandomWords(o, rr, L.Robot4BDA, 4, x => x.Next(3) == 0 ? x.Next(-300, 0) : x.Next(0x8000));
                for (int i = 0; i < 4; i++) o.WriteDword((ushort)(L.Cash + 4 * i), (uint)(rr.Next(3) == 0 ? 0xFFFF0000u + (uint)rr.Next(0x10000) : (uint)rr.Next()));
            });
            h.CallOriginal(0x0EDE, 0x1C2D);
            Battle.Payout(h.D);
            h.AssertSame($"case {n}, p {p}");
            if (p is >= 0 and <= 3 && Enumerable.Range(0, 4).Any(w => h.D.S16(L.Stock + 8 * p + 2 * w) == BattleLayout.StockLimit)) capped++;
        }
        output.WriteLine($"capped {capped}");
        Assert.True(capped > 20);
    }

    /// <summary>0535:06CE – pieces on random fields, counters near the word limit.</summary>
    // [DIFFERENTIAL] 0535:06CE
    [GameDataFact]
    public void Pieces_on_the_field_are_counted_like_the_original()
    {
        var h = new BattleHarness();
        for (int n = 0; n < 60; n++)
        {
            var r = new Random(Seed + 1000 + n);
            h.Begin(r, (o, rr) =>
            {
                RandomGrid(o, rr);
                foreach (int t in new[] { L.Robot3016, L.Robot33DC, L.Robot40EC })
                    RandomWords(o, rr, t, 4, x => x.Next(2) == 0 ? x.Next(100) : x.Next(0x7FF0, 0x10000));
            });
            h.CallOriginal(0x0535, 0x06CE);
            Battle.CountPieces(h.D);
            h.AssertSame($"case {n}");
        }
    }

    /// <summary>
    /// 1E7E:0BCA with 1E7E:0C87 – the field animation: counters 0…3 and delays 0…2 (one step only at delay 1), positions at the
    /// field edge and inside, steps −1/0/1 in both directions, random grid values (every value / 8, so every branch of 0C87).
    /// </summary>
    // [DIFFERENTIAL] 1E7E:0BCA
    // [DIFFERENTIAL] 1E7E:0C87
    [GameDataFact]
    public void Field_animation_matches_the_original()
    {
        var h = new BattleHarness(blits: true);
        int steps = 0, blits = 0;
        for (int n = 0; n < 400; n++)
        {
            var r = new Random(Seed + 2000 + n);
            h.Begin(r, (o, rr) =>
            {
                RandomGrid(o, rr);
                o.WriteWord(L.FieldAnimFrames, (ushort)(rr.Next(5) == 0 ? 0 : rr.Next(1, 4)));
                o.WriteWord(L.FieldAnimDelay, (ushort)(rr.Next(4) == 0 ? rr.Next(0, 3) : 1));
                o.WriteWord(L.FieldAnimX, (ushort)rr.Next(0, 25));
                o.WriteWord(L.FieldAnimY, (ushort)rr.Next(0, 25));
                bool vertical = rr.Next(2) == 0;
                o.WriteByte(L.FieldAnimStepX, (byte)(vertical ? 0 : rr.Next(2) == 0 ? 1 : 0xFF));
                o.WriteByte(L.FieldAnimStepY, (byte)(vertical ? (rr.Next(2) == 0 ? 1 : 0xFF) : 0));
            });
            short before = h.D.S16(L.FieldAnimFrames);
            h.CallOriginal(0x1E7E, 0x0BCA);
            Battle.FieldAnimation(h.D, h.Output);
            h.AssertSame($"case {n}");
            if (h.D.S16(L.FieldAnimFrames) != before) steps++;
            blits += h.Output.Calls.Count;
        }
        output.WriteLine($"steps {steps}, blits {blits}");
        Assert.True(steps > 150 && blits > 200);
    }

    /// <summary>
    /// 0EDE:0362 with 0EDE:1D7E – flags 0…3 (bit 0 runs the battle preparation 150F:012E on the real field), flash counter −2…16h,
    /// VGA (DS:090E = 1, one retrace per step) and not.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0362
    // [DIFFERENTIAL] 0EDE:1D7E
    [GameDataFact]
    public void Flags_and_flash_match_the_original()
    {
        var h = new BattleHarness();
        int flashes = 0, ended = 0;
        for (int n = 0; n < 160; n++)
        {
            var r = new Random(Seed + 3000 + n);
            h.Begin(r, (o, rr) =>
            {
                o.WriteByte(L.BattleFlags, (byte)(n % 4 | (rr.Next(4) == 0 ? rr.Next(256) & 0xFC : 0)));
                o.WriteByte(BattleLayout.FlashCounter, (byte)(sbyte)rr.Next(-2, 0x17));
                o.WriteWord(Planting.CardMode, (ushort)(rr.Next(4) == 0 ? 2 : 1));
            });
            h.CallOriginal(0x0EDE, 0x0362);
            int frames = Battle.Flags(h.D, h.Output).Count();
            h.AssertSame($"case {n}", frames);
            if (h.Output.Calls.Count > 0) flashes++;
            if ((h.D.U8(L.BattleFlags) & 2) == 0 && h.Output.Calls.Count > 0) ended++;
        }
        output.WriteLine($"flashes {flashes}, ended {ended}");
        Assert.True(flashes > 40 && ended > 2);
    }

    /// <summary>0EDE:23BA – move sound for BattleMoved 0/1/other and DS:077E 0/1/other.</summary>
    // [DIFFERENTIAL] 0EDE:23BA
    [GameDataFact]
    public void Move_sound_matches_the_original()
    {
        var h = new BattleHarness();
        byte[] values = [0, 1, 2, 0xFF];
        int n = 0;
        foreach (byte moved in values)
            foreach (byte flag in values)
            {
                var r = new Random(Seed + 4000 + n++);
                h.Begin(r, (o, _) =>
                {
                    o.WriteByte(L.BattleMoved, moved);
                    o.WriteByte(BattleLayout.MovedBefore, flag);
                });
                h.CallOriginal(0x0EDE, 0x23BA);
                Battle.MoveSound(h.D, h.Output);
                h.AssertSame($"moved {moved}, flag {flag}");
            }
    }

    /// <summary>0EDE:20AC – objects of the battle (layers, save buffers, frames) from players at the entry.</summary>
    // [DIFFERENTIAL] 0EDE:20AC
    [GameDataFact]
    public void Objects_match_the_original()
    {
        var h = new BattleHarness();
        for (int n = 0; n < 4; n++)
        {
            var r = new Random(Seed + 5000 + n);
            h.Begin(r, (o, rr) => SetPlayer(o, rr.Next(-3, 8)));
            h.CallOriginal(0x0EDE, 0x20AC);
            Battle.Objects(h.D, h.Output);
            h.AssertSame($"case {n}");
            Assert.Equal(4 * (1 + 21 + 1 + 6), h.Output.Calls.Count);
        }
    }

    /// <summary>
    /// 0EDE:1CBB – base palette and the weather colours (0535:0B8D) for every weather 0…6.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:1CBB
    [GameDataFact]
    public void Palette_matches_the_original()
    {
        var h = new BattleHarness();
        for (int weather = 0; weather <= 6; weather++)
        {
            var r = new Random(Seed + 6000 + weather);
            int w = weather;
            h.Begin(r, (o, _) => o.WriteByte(L.Weather, (byte)w));
            h.CallOriginal(0x0EDE, 0x1CBB);
            Battle.Palette(h.D, h.Output);
            h.AssertSame($"weather {weather}");
        }
    }

    /// <summary>
    /// 0EDE:0388 with 0EDE:051C – start of the battle: per player start cell, panel (one page flip each), battle state; the
    /// computers' orders and targets 150F:000B/18A0 (random draws). Seats made human or computer at random, other random
    /// states and part bytes.
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0388
    // [DIFFERENTIAL] 0EDE:051C
    [GameDataFact]
    public void Start_matches_the_original()
    {
        var h = new BattleHarness();
        long draws = 0;
        for (int n = 0; n < 40; n++)
        {
            var r = new Random(Seed + 7000 + n);
            h.Begin(r, (o, rr) =>
            {
                RandomBytes(o, rr, L.IsComputer, 4, x => x.Next(2));
                if (n >= 20)
                {
                    RandomBytes(o, rr, L.RobotParts, 24, x => x.Next(20, 100));
                    for (int i = 0; i < 4; i++) o.WriteDword((ushort)(L.Robot376C + 4 * i), (uint)rr.Next(10, 200));
                    o.WriteByte(Traders.Core.Ai.Combat.CombatAiLayout.CommonTarget, (byte)(rr.Next(3) == 0 ? rr.Next(4) : 0xFF));
                    RandomBytes(o, rr, L.Rank, 4, x => x.Next(4));
                }
                o.WriteWord(Planting.CardMode, (ushort)(n % 5 == 4 ? 2 : 1));
            });
            h.CallOriginal(0x0EDE, 0x0388);
            int frames = Battle.Start(h.D, h.Random, h.Output).Count();
            h.AssertSame($"case {n}", frames);
            draws += h.Random.Calls;
        }
        output.WriteLine($"draws {draws}");
        Assert.True(draws > 0);
    }

    /// <summary>
    /// 0EDE:0388 then 0EDE:1C2D with money loot left over from an earlier battle (#541, review finding GB-1): the start of the battle
    /// clears it in full, so the payout gives nobody anything, as in the original. Multiples of 65,536 have the low word 0: clearing
    /// the word DS:4BDA alone would leave them standing (<see cref="Traders.Core.State.Dgroup.RobotLoot"/>).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:0388
    // [DIFFERENTIAL] 0EDE:1C2D
    [GameDataTheory]
    [InlineData(65_536, 131_072, 196_608, 262_144)]
    [InlineData(70_000, 65_536, 32_768, -65_536)]
    public void Start_clears_the_loot_of_an_earlier_battle_in_full(params int[] left)
    {
        var h = new BattleHarness();
        h.Begin(new Random(Seed + 7500), (o, _) =>
        {
            for (int p = 0; p < 4; p++) o.WriteWord((ushort)(L.Robot4BDA + 2 * p), unchecked((ushort)left[p]));
        });
        for (int p = 0; p < 4; p++) h.D.SetRobotLoot(p, left[p]);
        Assert.Equal(left, Enumerable.Range(0, 4).Select(h.D.RobotLoot));
        int[] cash = [.. Enumerable.Range(0, 4).Select(p => h.D.S32(L.Cash + 4 * p))];

        h.CallOriginal(0x0EDE, 0x0388);
        int frames = Battle.Start(h.D, h.Random, h.Output).Count();
        h.AssertSame("start", frames);
        for (int p = 0; p < 4; p++)
        {
            SetPlayer(h.Original, p);
            h.D.Set(L.ActivePlayer, (sbyte)p);
            h.CallOriginal(0x0EDE, 0x1C2D);
            Battle.Payout(h.D);
            h.AssertSame($"payout {p}", frames);
        }
        Assert.Equal(cash, Enumerable.Range(0, 4).Select(p => h.D.S32(L.Cash + 4 * p)));
        Assert.All(Enumerable.Range(0, 4), p => Assert.Equal(0, h.D.RobotLoot(p)));
    }

    /// <summary>
    /// 0EDE:00F1 – moves and hits of all players: modes 0Fh/10h/other, shot states 0…2 and cooldowns at random on the real
    /// battle state, control bits at random (the port's ported routines of lanes zug and treffer as the original's).
    /// </summary>
    // [DIFFERENTIAL] 0EDE:00F1
    [GameDataFact]
    public void Moves_and_hits_match_the_original()
    {
        var h = new BattleHarness();
        int sounds = 0;
        for (int n = 0; n < 200; n++)
        {
            var r = new Random(Seed + 8000 + n);
            h.Begin(r, (o, rr) =>
            {
                RandomBytes(o, rr, L.RobotPhaseMode, 4, x => x.Next(5) switch { 0 => 0x0E, 1 or 2 => 0x0F, _ => 0x10 });
                RandomWords(o, rr, L.ShotState, 4, x => x.Next(3) == 0 ? x.Next(3) : 0);
                RandomWords(o, rr, L.LaserCooldown, 4, x => x.Next(3) == 0 ? x.Next(0x50) : 0);
                RandomBytes(o, rr, Traders.Core.Input.ControlReader.Bits, 4, x => x.Next(0x20));
                foreach (int flag in Flags) RandomBytes(o, rr, flag, 4, x => x.Next(4) == 0 ? 1 : 0);
                o.WriteByte(L.BattleAlive, (byte)rr.Next(16));
                o.WriteWord(L.BattleCountdown, (ushort)rr.Next(1, 0x2711));
            });
            h.CallOriginal(0x0EDE, 0x00F1);
            Battle.MovesAndHits(h.D, h.Random, h.Output);
            h.AssertSame($"case {n}");
            sounds += h.Output.Calls.Count(c => c.StartsWith("Sound", StringComparison.Ordinal));
        }
        output.WriteLine($"sounds {sounds}");
    }

    /// <summary>
    /// The exception list of the lockstep (<see cref="RobotPhaseFrameHarness.Owned"/>, bytes of the output layers) holds none of
    /// the battle's state: loop fields, counters, flags, random state, field, loot and the battle lanes' shared fields.
    /// Counter-test: adding one of them to the list makes this test fail.
    /// </summary>
    [Fact]
    public void Owned_list_leaves_the_battle_state_compared()
    {
        int[] state =
        [
            L.ActivePlayer, L.BattleFlags, L.BattleAlive, L.RocketsInFlight, L.BattleCountdown, L.BattleCountdown + 1, L.BattleMoved,
            BattleLayout.MovedBefore, BattleLayout.FlashCounter, L.RandomSeed, L.RandomSeed + 3, L.FieldAnimFrames, L.FieldAnimDelay,
            L.FieldAnimX, L.FieldAnimY, L.FieldAnimStepX, L.FieldAnimStepY, L.LoopWare, L.RobotPhaseMode, L.ShotState,
            L.LaserCooldown, L.RobotDirection, L.Robot3D22, L.Robot4BDA, L.Robot3016, L.Robot33DC, L.Robot40EC,
            L.ObjectRecords + 2, L.ObjectRecords + 4 * L.ObjectStride + 2, L.ObjectFrame,
            .. Enumerable.Range(0, 26 * 26).Select(i => BattleFieldLayout.Grid + i),
            .. Enumerable.Range(0, 32).Select(i => L.Stock + i), .. Enumerable.Range(0, 16).Select(i => L.Cash + i),
        ];
        var owned = RobotPhaseFrameHarness.Owned;
        foreach (int at in state)
            foreach (var o in owned)
                Assert.False(at >= o.Offset && at < o.Offset + o.Length, $"DS:{at:X4} lies in the exception list ({o.Owner})");
    }
}
