using Microsoft.Xna.Framework.Input;
using Traders.App;
using Traders.App.BugReport;
using Traders.App.Deviations;
using Traders.App.Input;
using Traders.App.Rendering;
using Traders.Core;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Purchase;
using Traders.Core.State;
using Traders.Tests.App.BugReport;
using Traders.Tests.Audio;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// In the robot shop a human walks only while left or right is held (<see cref="WalkWhileHeld"/>, #511). The measure is the program with
/// <c>--original-laufen</c>, whose shop is the core's, compared with the original elsewhere (RobotShopFrameDifferentialTests).
/// </summary>
public class WalkWhileHeldTests(ITestOutputHelper output)
{
    private const byte Right = 0x4D, Left = 0x4B, Up = 0x48, Down = 0x50, Fire = 0x52, W = 0x11, A = 0x1E, S = 0x1F, D = 0x20, Z = 0x2C, X = 0x2D, Space = 0x39;

    private sealed class NoSaves : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;
        public bool SaveGame(Dgroup state) => false;
        public bool CalibrationFailed(int stick, int step) => true;
    }

    /// <summary>A program in the robot shop of week 0: players 1 and 2 (3 and 4 too with four humans) are human, with the right and the left keys.</summary>
    private sealed class Shop
    {
        public Shop(int humans, params string[] args)
        {
            Host = HostArguments.Parse(args).CreateProgram(TestGameData.DosDir, new RecordedClock([1]), new NoSaves());
            while (Host.Machine.NextStep < ProgramLoop.MainMenu) Next();
            var d = Host.Core;
            for (int p = 0; p < 4; p++)
            {
                d.Set(DgroupLayout.IsComputer + p, (byte)(p < humans ? 0 : 1));
                d.Set(DgroupLayout.ControlDevice + p, p % 2 == 0 ? KeyboardControls.RightKeys : KeyboardControls.LeftKeys);
                d.Set(DgroupLayout.Cash + 4 * p, 20_000);
            }
            d.Set(DgroupLayout.RobotBattle, (byte)1);
            d.Set(DgroupLayout.RobotCycle, (byte)1);
            ReportedGame.GoOn(Host, new RecordedClock([0x1234]), WeekSteps.RobotCall);
            Host.Played = e =>
            {
                if (e is PurchaseEvent { Call: PurchaseCall.Sound } sound && sound.Args[0] == 2) Walking.Add(sound.Args[1] != 0);
            };
            for (int i = 0; Passes < 3; i++)
            {
                Assert.True(i < 5000, "the shop does not begin");
                Next();
            }
        }

        public ProgramHost Host { get; }

        /// <summary>Starts (true) and ends of the walking sound.</summary>
        public List<bool> Walking { get; } = [];

        public int Passes => Host.Robots!.Purchase.Shop?.Passes ?? 0;

        /// <summary>One display frame (one retrace without the computing time).</summary>
        public void Next(params byte[] held) => Host.Frame((Host.Time?.VideoFrame ?? Host.LastFrame) + 1, held);

        /// <summary>Display frames to the end of the next pass, which reads the keys.</summary>
        public int Pass(params byte[] held)
        {
            int passes = Passes, frames = 0;
            for (; Passes == passes; frames++) Next(held);
            return frames;
        }

        public short At(int p) => Host.Core.S16(DgroupLayout.ObjectX + p * DgroupLayout.ObjectStride);

        public int Mode(int p) => Host.Core.U8(DgroupLayout.RobotPhaseMode + p);

        public int Step(int p) => Host.Core.S8(DgroupLayout.RobotStep + p);

        public short Done => Host.Core.S16(DgroupLayout.RobotPlayersDone);

        /// <summary>Until the computers have left and nobody walks.</summary>
        public Shop Alone(int computers)
        {
            for (int i = 0; Done < computers || Host.Core.U8(DgroupLayout.RobotWalkSound) != 0; i++)
            {
                Assert.True(i < 20_000, "the computers do not leave");
                Pass();
            }
            Walking.Clear();
            return this;
        }
    }

    private static readonly string[] Quick = [HostArguments.WithoutComputingTime];

    /// <summary>
    /// Both key controls, with W, A, S, D and with the original's left keys: two pixels a pass while the key is held, none from the first pass without it, also
    /// where the key goes just before the pass. With <c>--original-laufen</c> the pointer goes on. Counter-checks (local), red: the switch ignored; the step set to 0
    /// after the retrace instead of before; a key held at the pass before counted as pressed anew.
    /// </summary>
    [GameDataTheory]
    [InlineData(false, 0, Right, Left)]
    [InlineData(false, 1, D, A)]
    [InlineData(true, 0, Right, Left)]
    [InlineData(true, 1, X, Z)]
    public void A_human_walks_only_while_the_key_is_held(bool originalKeys, int player, byte right, byte left)
    {
        string[] args = originalKeys ? [.. Quick, HostArguments.OriginalKeys] : Quick;
        foreach (bool original in new[] { false, true })
        {
            var shop = new Shop(2, original ? [.. args, HostArguments.OriginalWalkOption] : args);
            int x = shop.At(player), other = shop.At(1 - player);
            foreach (var (key, step) in new[] { (left, -2), (right, 2), (left, -2) })
            {
                for (int i = 0; i < 7; i++)
                {
                    shop.Pass(key);
                    Assert.Equal(x += step, shop.At(player));
                }
                shop.Next(key); // the first of the two retraces of a pass
                for (int i = 0; i < 5; i++)
                {
                    shop.Pass();
                    Assert.Equal(original ? x += step : x, shop.At(player));
                }
            }
            Assert.Equal(other, shop.At(1 - player));
        }
    }

    /// <summary>
    /// A press as short as one display frame, wherever it falls between two passes, moves the pointer one step, once, with and without the computing time; one
    /// of two display frames one step or two. Counter-checks (local), red: no memory of keys let go; the memory not emptied by a pass; the codes of the
    /// original's left keys with W, A, S, D.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_short_press_moves_one_step(bool computingTime)
    {
        var shop = new Shop(2, computingTime ? [] : Quick).Alone(2);
        var lengths = new SortedDictionary<int, int>();
        for (int i = 0; i < 60; i++)
        {
            int length = shop.Pass();
            lengths[length] = lengths.GetValueOrDefault(length) + 1;
        }
        output.WriteLine("display frames of a pass: " + string.Join(", ", lengths.Select(l => $"{l.Key} ({l.Value} times)")));
        Assert.True(lengths.Keys.First() >= 2);
        for (int before = 0; before < 2 * lengths.Keys.Last(); before++)
            foreach (var (player, key, step) in new[] { (0, Right, 2), (0, Left, -2), (1, D, 2), (1, A, -2) })
                foreach (int frames in new[] { 1, 2 })
                {
                    shop.Pass();
                    shop.Walking.Clear();
                    for (int i = 0; i < before; i++) shop.Next();
                    int x = shop.At(player), other = shop.At(1 - player);
                    for (int i = 0; i < frames; i++) shop.Next(key);
                    for (int i = 0; i < 4; i++) shop.Pass();
                    int moved = (shop.At(player) - x) / step;
                    Assert.True(moved == 1 || frames == 2 && moved == 2, $"{key:X2} for {frames} after {before} frames: {moved} steps");
                    Assert.Equal(other, shop.At(1 - player));
                    Assert.Equal([true, false], shop.Walking);
                }
    }

    /// <summary>
    /// While both humans let go of a direction only when they stand, the shop is bit for bit that of the original: data segment with the random state after every
    /// pass, sound calls. They go to counters, buy, leave them, press up beside a counter (which stops them until the direction is let go, delay
    /// DS:3786), hold right and left at once (right counts). Counter-check (local), red: the step
    /// set to 0 although the key is held.
    /// </summary>
    [GameDataTheory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void With_a_direction_held_all_the_time_the_shop_is_the_original_one(int seed)
    {
        Shop held = new(2, Quick), original = new(2, [.. Quick, HostArguments.OriginalWalkOption]);
        var random = new Random(seed);
        byte[][] keys = [[Right, Left, Up, Down, Fire], [D, A, W, S, Space]];
        var now = new List<byte>[] { [Right], [A] };
        var seen = new HashSet<(int, int, int)>();
        for (int i = 0; i < 3000 && original.Done < 4; i++)
        {
            for (int p = 0; p < 2; p++)
            {
                if (random.Next(20) != 0) continue;
                now[p] = random.Next(original.Step(p) == 0 ? 8 : 5) switch { 0 or 1 => [keys[p][0]], 2 or 3 => [keys[p][1]], 4 => [keys[p][0], keys[p][1]], _ => [] };
                for (int k = 2; k < 5; k++)
                    if (random.Next(4) == 0) now[p].Add(keys[p][k]);
            }
            byte[] all = [.. now[0], .. now[1]];
            held.Pass(all);
            original.Pass(all);
            if (!held.Host.Core.Bytes.AsSpan().SequenceEqual(original.Host.Core.Bytes)) Assert.Fail($"pass {i}: the data segments differ");
            for (int p = 0; p < 2; p++) seen.Add((p, original.Mode(p), original.Step(p)));
        }
        Assert.Equal(original.Walking, held.Walking);
        for (int p = 0; p < 2; p++)
            foreach (var state in new[] { (p, 0x0B, 2), (p, 0x0B, -2), (p, 0x0B, 0), (p, 0x0C, 0) }) Assert.Contains(state, seen);
    }

    /// <summary>
    /// Right and left at once: right, as 0E9E:0035 reads it; the one still held goes on alone, and a short press of the other between two passes does not
    /// turn the pointer. Counter-check (local), red: a key let go counted although the other one is held.
    /// </summary>
    [GameDataFact]
    public void Right_wins_over_left()
    {
        var shop = new Shop(2, Quick);
        foreach (var (player, right, left) in new[] { (0, Right, Left), (1, D, A) })
        {
            int x = shop.At(player);
            foreach (var (keys, step) in new (byte[], int)[] { ([left], -2), ([left, right], 2), ([right], 2), ([right, left], 2), ([left], -2), ([], 0) })
                for (int i = 0; i < 3; i++)
                {
                    shop.Pass(keys);
                    Assert.Equal(x += step, shop.At(player));
                }
            for (int i = 0; i < 3; i++)
            {
                shop.Next(left, right);
                shop.Pass(left);
                Assert.Equal(x -= 2, shop.At(player));
            }
        }
    }

    /// <summary>
    /// The walking sound 1C68:1824 starts with the first who walks and ends with the last, also when one stops and goes again while the other
    /// walks on. Counter-check (local), red: the memory of keys let go not emptied by a pass.
    /// </summary>
    [GameDataFact]
    public void The_walking_sound_ends_with_the_last_who_walks()
    {
        var shop = new Shop(2, Quick).Alone(2);
        void Then(byte[] keys, params bool[] sounds)
        {
            shop.Walking.Clear();
            shop.Pass(keys);
            Assert.Equal(sounds, shop.Walking);
            for (int i = 0; i < 4; i++) shop.Pass(keys);
            Assert.Equal(sounds, shop.Walking);
        }
        Then([Right], true);
        Then([], false);
        Then([Left], true);
        Then([Left, D]);
        Then([D]); // player 1 stands, 2 walks on
        Then([D, Right]);
        Then([Right]);
        Then([], false);
        Then([]);
        Then([A, Left], true);
        Then([], false);
    }

    /// <summary>
    /// What the sound chip gets: while the key is held the noise is there, after it no note is left on and nothing more is written; the next walk writes the same
    /// again as the first. Long and very short walks, with the computing time as in the window. Counter-check (local), red: <c>--original-laufen</c>.
    /// </summary>
    [GameDataFact]
    public void The_noise_of_walking_is_silent_after_the_key()
    {
        var shop = new Shop(2).Alone(2);
        var on = new HashSet<int>();
        var writes = new List<(int Register, byte Value)>();
        ((Traders.App.Sound.HostSound)shop.Host.SoundHost).Written += w =>
        {
            writes.Add((w.Register, w.Value));
            if (w.Register is < 0xB0 or > 0xB8) return;
            if ((w.Value & 0x20) != 0) on.Add(w.Register);
            else on.Remove(w.Register);
        };
        for (int i = 0; i < 100; i++) shop.Next();
        Assert.Empty(on);
        List<(int, byte)>? first = null;
        foreach (int frames in new[] { 80, 80, 1, 2, 3, 5, 9, 1, 80 })
        {
            writes.Clear();
            bool heard = false;
            for (int i = 0; i < frames; i++)
            {
                shop.Next(i % 160 < 80 ? Right : Left);
                heard |= on.Count > 0;
            }
            Assert.True(heard || frames < 9, "nothing to hear");
            for (int i = 0; i < 20; i++) shop.Next();
            Assert.Empty(on);
            var written = writes.ToList();
            writes.Clear();
            for (int i = 0; i < 100; i++) shop.Next();
            Assert.Empty(writes);
            if (frames < 80) continue;
            first ??= written;
            int same = Math.Min(first.Count, written.Count) * 3 / 4;
            Assert.True(same > 20, $"{same} writes");
            Assert.Equal(first.Take(same), written.Take(same));
            output.WriteLine($"{written.Count} writes");
        }
    }

    /// <summary>
    /// The computers do not notice what the humans do: positions, steps, counters, purchases and the random state are after every pass those of the original's
    /// walking, while the humans press and let go; and the sound of the computers' walking is not cut off. Counter-check (local), red: the computers stopped too.
    /// </summary>
    [GameDataFact]
    public void The_computers_walk_as_before()
    {
        Shop held = new(2, Quick), original = new(2, [.. Quick, HostArguments.OriginalWalkOption]);
        int walked = 0;
        for (int i = 0; original.Done < 2; i++)
        {
            Assert.True(i < 20_000);
            byte[] keys = (i / 9 % 4) switch { 0 => [Right], 1 => [D], 2 => [A, Left], _ => [] };
            held.Pass(keys);
            original.Pass(keys);
            Assert.Equal(original.Host.LastFrame, held.Host.LastFrame);
            Dgroup a = held.Host.Core, b = original.Host.Core;
            Assert.Equal(b.U32(DgroupLayout.RandomSeed), a.U32(DgroupLayout.RandomSeed));
            for (int p = 2; p < 4; p++)
            {
                Assert.Equal((original.At(p), original.Step(p), original.Mode(p)), (held.At(p), held.Step(p), held.Mode(p)));
                foreach (var (at, size) in new[] { (DgroupLayout.RobotBudget + 4 * p, 4), (DgroupLayout.RobotStock + 16 * p, 16), (DgroupLayout.RobotParts + 6 * p, 6), (DgroupLayout.RobotType + p, 1) })
                    Assert.Equal(b.Bytes.AsSpan(at, size).ToArray(), a.Bytes.AsSpan(at, size).ToArray());
                if (held.Step(p) != 0) walked++;
            }
            Assert.Equal(Enumerable.Range(0, 4).Any(p => held.Step(p) != 0), a.U8(DgroupLayout.RobotWalkSound) == 1);
        }
        Assert.True(walked > 100);
    }

    /// <summary>
    /// Into a counter and out again, for every counter: standing in front of it without a key, up goes in; there right chooses the next item; down goes out, and the pointer stands until a key is pressed. In the end all leave and the shop is
    /// over, with no step left behind (DS:443E is read by the planting, <see cref="FreshStartData"/>).
    /// </summary>
    [GameDataFact]
    public void Counters_are_entered_and_left()
    {
        var shop = new Shop(2, Quick).Alone(2);
        var d = shop.Host.Core;
        (int Left, int Right) Edges(int c) => (d.S16(Traders.Core.Ai.RobotPurchaseLayout.ShopLeft + 4 * c), d.S16(Traders.Core.Ai.RobotPurchaseLayout.ShopRight + 4 * c));
        void GoTo(int player, int counter)
        {
            var (left, right) = Edges(counter);
            int middle = Math.Clamp((left + right) / 2, 4, 296);
            var (r, l) = player == 0 ? (Right, Left) : (D, A);
            while (Math.Abs(shop.At(player) - middle) > 1) shop.Pass(shop.At(player) < middle ? r : l);
            int x = shop.At(player);
            for (int i = 0; i < 3; i++) shop.Pass();
            Assert.Equal(x, shop.At(player));
        }
        foreach (var (player, right, up, down) in new[] { (0, Right, Up, Down), (1, D, W, S) })
            for (int c = 0; c <= 4; c++)
            {
                GoTo(player, c);
                int x = shop.At(player);
                shop.Pass(up);
                Assert.Equal(0x0C, shop.Mode(player));
                shop.Pass();
                shop.Pass();
                int item = d.U8(DgroupLayout.RobotItem + player);
                shop.Pass(right);
                shop.Pass();
                int kind = d.U8(DgroupLayout.RobotShop + player);
                bool one = d.U8(Traders.Core.Ai.RobotPurchaseLayout.ShopFirstItem + kind) == d.U8(Traders.Core.Ai.RobotPurchaseLayout.ShopLastItem + kind);
                Assert.Equal(one ? item : item + 1, d.U8(DgroupLayout.RobotItem + player));
                shop.Pass(down);
                Assert.Equal(0x0B, shop.Mode(player));
                for (int i = 0; i < 3; i++) shop.Pass(down);
                Assert.Equal((x, 0), (shop.At(player), shop.Step(player)));
                shop.Pass(right);
                Assert.Equal(x + 2, shop.At(player));
            }
        int exit = Enumerable.Range(0, 5).First(c => d.U8(RobotShopLayout.CounterShop + c) == 0);
        GoTo(0, exit);
        GoTo(1, exit);
        shop.Pass(Up, W);
        Assert.Equal(4, shop.Done);
        for (int i = 0; i < 20; i++) shop.Next();
        Assert.Equal(0u, d.U32(DgroupLayout.RobotStep));
        Assert.Equal(0, d.U8(DgroupLayout.RobotWalkSound));
    }

    /// <summary>
    /// F12 while walking, and the window losing the keyboard, let the key go: the pointer stands as the game goes on, although the key is still held,
    /// and walks once it is pressed again. Counter-check (local), red: the step left alone.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void F12_and_a_lost_keyboard_let_the_key_go(bool f12)
    {
        var shop = new Shop(2).Alone(2);
        var recorder = new BugReportRecorder(() => new ShownPicture(shop.Host.ShownVram, shop.Host.ShownDisplayStart, shop.Host.ShownDac), new RecentLines(1));
        var control = new BugReportControl(new HostLoop(shop.Host, new AudioThreadProbe.ManualTime(), () => null, TextWriter.Null), shop.Host, recorder,
            () => new("0.9.0", "abc", "", "Linux", "Fenster", "Ton", Privacy.Here()), new ReportStore([]), () => "", () => new DateTime(2026, 12, 26));
        var keyboard = new HostKeyboard(new HostOptions());
        bool game;
        void Update(bool active, params Keys[] pressed) =>
            control.Update(active, UsKeyboard.Hold(pressed), TimeSpan.FromSeconds(1 / 70.0), keys =>
            {
                game = true;
                byte[] held = [.. keyboard.Update(keys)];
                if (control.Window is null) shop.Next(held);
            });
        void Walks(int step, bool active, params Keys[] pressed)
        {
            for (int i = 0; i < 20; i++) Update(active, pressed);
            int x = shop.At(0);
            for (int i = 0; i < 40; i++) Update(active, pressed);
            Assert.True(step == 0 ? shop.At(0) == x : (shop.At(0) - x) * step > 0, $"{x} -> {shop.At(0)}");
            Assert.Equal(step != 0, shop.Host.Core.U8(DgroupLayout.RobotWalkSound) == 1);
        }
        game = false;
        Update(true);
        Walks(1, true, Keys.Right);
        if (f12)
        {
            Update(true, Keys.Right, Keys.F12);
            Assert.NotNull(control.Window);
            int x = shop.At(0);
            for (int i = 0; i < 100; i++) Update(true, Keys.Right);
            Assert.Equal(x, shop.At(0));
            Update(true, Keys.Right, Keys.Escape);
            Assert.Null(control.Window);
            Walks(0, true, Keys.Right);
        }
        else Walks(0, false, Keys.Right);
        Update(true);
        Walks(-1, true, Keys.Left);
        Assert.True(game);
    }

    /// <summary>The switch, and that nothing is touched outside of the shop's walking humans. Counter-check (local), red: the mode not looked at.</summary>
    [GameDataTheory]
    [InlineData(new string[0], true)]
    [InlineData(new[] { "--original-laufen" }, false)]
    [InlineData(new[] { "dos", "--original-laufen", "--original-tasten" }, false)]
    [InlineData(new[] { "--original-tasten", "--original-musik" }, true)]
    public void The_original_walking_only_comes_with_the_switch(string[] args, bool held)
    {
        var a = HostArguments.Parse(args);
        Assert.Equal(!held, a.OriginalWalk);
        var program = a.CreateProgram(TestGameData.DosDir, new RecordedClock([1]), new NoSaves());
        Assert.Equal(held, program.Walk is not null);
        program.Frame(0, []);
        Assert.Throws<InvalidOperationException>(program.UseWalkWhileHeld);

        // at a counter, in any other mode, and for computers every byte stays and no key is added
        var d = new Dgroup();
        new Random(511).NextBytes(d.Bytes);
        var walk = new WalkWhileHeld();
        var shop = new RobotShop(d, new OriginalRandom(new RecordedClock([])), KeyboardOnlyDevices.Instance);
        for (int mode = 0; mode < 256; mode++)
            for (int computer = 0; computer < 2; computer++)
            {
                if (mode == 0x0B && computer == 0) continue;
                for (int p = 0; p < 4; p++)
                {
                    d.Set(DgroupLayout.RobotPhaseMode + p, (byte)mode);
                    d.Set(DgroupLayout.IsComputer + p, (byte)computer);
                    d.Set(DgroupLayout.ControlDevice + p, (sbyte)(3 + p % 2));
                }
                byte[] before = [.. d.Bytes];
                walk.See([Right, D]);
                Assert.Empty(walk.Keys(d, shop, [], leftHand: true));
                Assert.Equal(before, d.Bytes);
            }
    }
}
