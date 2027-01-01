using Microsoft.Xna.Framework.Input;
using Traders.App;
using Traders.App.BugReport;
using Traders.App.Deviations;
using Traders.App.Input;
using Traders.App.Rendering;
using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Robots.Phase;
using Traders.Core.State;
using Traders.Tests.App.BugReport;
using Traders.Tests.Audio;
using Xunit.Abstractions;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.App;

/// <summary>
/// When only one robot is left in the battle, a hint stands and K ends it (<see cref="EndBattleKey"/>, #517). The measure is the program with
/// <c>--original-kampf</c>, whose battle is the core's; that K credits the loot as Esc does in the original is compared with the RefEmu in
/// BattleFrameDifferentialTests.K_ends_the_battle_where_Esc_ends_it_in_the_original.
/// </summary>
public class EndBattleKeyTests(ITestOutputHelper output)
{
    private const byte K = EndBattleKey.Key, Esc = 0x01, Up = 0x48, Down = 0x50, Right = 0x4D, Fire = 0x52, W = 0x11, S = 0x1F, Space = 0x39, P = 0x19;

    private const byte InField = 0x10, AtStart = 0x0F;

    private static readonly string[] Quick = [HostArguments.WithoutComputingTime];

    private sealed class NoSaves : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;
        public bool SaveGame(Dgroup state) => false;
    }

    /// <summary>
    /// A program in call 18 of week 0: four computers buy and place robots; when the battle begins, players 1 and 2 become human (right and left keys)
    /// with strong robots, and the computers lose their shots, so that they leave the battle in its first pass.
    /// </summary>
    private sealed class Battle
    {
        private int _passes;

        public Battle(params string[] args)
        {
            Host = HostArguments.Parse(args).CreateProgram(TestGameData.DosDir, new RecordedClock([1]), new NoSaves());
            while (Host.Machine.NextStep < ProgramLoop.MainMenu) Next();
            for (int p = 0; p < 4; p++)
            {
                D.Set(L.IsComputer + p, (byte)1);
                D.Set(L.Cash + 4 * p, 20_000);
            }
            D.Set(L.Target, 1_000_000u); // the end check goes on
            for (int k = 0; k < 4; k++) D.Set(L.WarePrice + 2 * k, (short)10); // call 1 of the week, which the planning before the trade reads
            D.Set(L.RobotBattle, (byte)1);
            D.Set(L.RobotCycle, (byte)1);
            ReportedGame.GoOn(Host, new RecordedClock([0x1234]), WeekSteps.RobotCall);
            Host.Played = e =>
            {
                if (InPart && e is FieldEvent { Kind: FieldEventKind.FlipPages }) _passes++;
                if (InPart && e is FieldEvent { Kind: FieldEventKind.LastFrame }) Ended = true;
            };
            Until(() => InPart, 60_000, "battle");
            for (int p = 0; p < 4; p++)
            {
                D.Set(L.IsComputer + p, (byte)(p < 2 ? 0 : 1));
                D.Set(ControlReader.ControlType + p, p % 2 == 0 ? KeyControls.RightKeys : KeyControls.LeftKeys);
                D.Set(L.RobotFights + p, (byte)1);
                for (int i = 0; i < 6; i++) D.Set(L.RobotParts + 6 * p + i, (byte)59);
                D.Set(L.Robot376C + 4 * p, (short)(p < 2 ? 100 : 0));
                D.Set(L.Robot376C + 4 * p + 2, (short)(p < 2 ? 5 : 0));
            }
            Until(() => _passes >= 3, 1000, "first passes");
            Assert.Equal(3, D.U8(L.BattleAlive));
        }

        public ProgramHost Host { get; }

        public Dgroup D => Host.Core;

        public int Passes => _passes;

        /// <summary>The loop of the battle has ended.</summary>
        public bool Ended { get; private set; }

        public bool InPart => Host.Machine.WeekMachine?.NextStep == WeekSteps.RobotCall && Host.Robots!.Parts is [.., (RobotPhasePart.Battle, _)];

        public bool Hint => Host.BattleEnd?.Offered ?? false;

        public byte Mode(int p) => D.U8(L.RobotPhaseMode + p);

        /// <summary>One display frame (one retrace without the computing time).</summary>
        public void Next(params byte[] held) => Host.Frame((Host.Time?.VideoFrame ?? Host.LastFrame) + 1, held);

        public void Until(Func<bool> done, int limit, string what, params byte[] held)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.True(i < limit, $"{what} not reached");
                Next(held);
            }
        }

        /// <summary>To the end of the next pass, which reads the keys.</summary>
        public void Pass(params byte[] held)
        {
            int passes = Passes;
            Until(() => Passes != passes, 100, "next pass", held);
        }

        public uint[] Picture()
        {
            var shown = new uint[FramePresenter.Width * FramePresenter.Height];
            FramePresenter.Present(Host.ShownVram, Host.ShownDisplayStart, Host.ShownDac, shown);
            return shown;
        }

        /// <summary>Player 1 enters the field, player 2 leaves the battle: the hint stands.</summary>
        public Battle Alone()
        {
            Until(() => Mode(0) == InField, 100, "field", Fire);
            for (int i = 0; i < 3; i++) Pass();
            Until(() => D.U8(L.BattleAlive) == 1, 100, "player 2 out", W);
            for (int i = 0; i < 3; i++) Pass();
            Assert.Equal(Host.BattleEnd is not null, Hint);
            return this;
        }
    }

    /// <summary>The same battle with and without the switch, held side by side: the same keys, or K here and Esc there.</summary>
    private sealed class Pair
    {
        public Pair(params string[] args)
        {
            Here = new Battle(args);
            Original = new Battle([.. args, HostArguments.OriginalBattleOption]);
            Assert.Null(Original.Host.BattleEnd);
            Compare(keys: true);
        }

        public Battle Here { get; }

        public Battle Original { get; }

        /// <summary>One display frame with the same keys on both sides: every byte, the picture and the retrace are the same.</summary>
        public void Next(params byte[] held)
        {
            Here.Next(held);
            Original.Next(held);
            Compare(keys: true);
        }

        /// <summary>One display frame with keys of its own on either side; the key table and the counter of presses are not compared.</summary>
        public void Next(byte[] here, byte[] original)
        {
            Here.Next(here);
            Original.Next(original);
            Compare(keys: false);
        }

        public void Pass(params byte[] held)
        {
            for (int passes = Here.Passes; Here.Passes == passes;) Next(held);
        }

        private void Compare(bool keys)
        {
            string where = $"retrace {Here.Host.LastFrame}, pass {Here.Passes}";
            Assert.True(Here.Host.LastFrame == Original.Host.LastFrame, $"{where}: the original is at retrace {Original.Host.LastFrame}");
            byte[] a = Here.D.Bytes, b = Original.D.Bytes;
            if (!keys)
            {
                a = [.. a];
                b.AsSpan(L.KeyState, 0x80).CopyTo(a.AsSpan(L.KeyState));
                b.AsSpan(KeyStateTable.MakeCountOffset, 1).CopyTo(a.AsSpan(KeyStateTable.MakeCountOffset));
            }
            int same = a.AsSpan().CommonPrefixLength(b);
            Assert.True(same == b.Length, $"{where}: DS:{same:X4} differs");
            if (!Here.Picture().AsSpan().SequenceEqual(Original.Picture())) Assert.Fail($"{where}: the pictures differ");
        }

        /// <summary>K here for some frames is nothing: no hint before, the battle goes on as in the original.</summary>
        public void Nothing(string what)
        {
            Assert.False(Here.Hint, $"{what}: the hint stands");
            Next(K);
            Next(K);
            Next();
            Assert.Equal(0, Here.D.U8(L.BattleEscKey));
            Assert.False(Here.Ended, $"{what}: K has ended the battle");
        }
    }

    /// <summary>
    /// The hint and K need exactly one robot in the battle, that one in the field, and nothing in the air: not with two in the field, not with a second one
    /// waiting at its start, not with a shot, an explosion, a rocket or the flash, not once a finished player comes back with "down". In between the hint comes
    /// back. The press between does nothing, bit for bit. Counter-checks (local), red: each part of the condition left out.
    /// </summary>
    [GameDataFact]
    public void Hint_and_key_need_one_robot_in_the_field_and_nothing_in_the_air()
    {
        var pair = new Pair(Quick);
        var here = pair.Here;
        void Until(Func<bool> done, string what, params byte[] held)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.True(i < 3000, $"{what} not reached");
                pair.Next(held);
            }
        }
        void Both(int offset, byte value)
        {
            here.D.Set(offset, value);
            pair.Original.D.Set(offset, value);
        }
        int Shot() => here.D.S16(L.ShotState);

        pair.Nothing("both at the start");
        Until(() => here.Mode(0) == InField, "player 1 in the field", Fire);
        pair.Pass();
        pair.Nothing("the second one waits at its start");
        Until(() => here.Mode(1) == InField, "player 2 in the field", Space);
        pair.Pass();
        pair.Nothing("two in the field");
        // a rocket for player 2, who is back at his start (set by hand as 0EDE:1851 leaves it) and out before it ends
        for (int i = 0; i < 28; i++) pair.Pass(Fire);
        Until(() => here.D.U8(L.RocketsInFlight) != 0, "rocket");
        Both(L.RobotPhaseMode + 1, AtStart);
        pair.Next();
        pair.Nothing("the second one is back at its start");
        Until(() => here.D.U8(L.BattleAlive) == 1, "player 2 out", W);
        Assert.Equal((1, 1), (here.D.U8(L.RocketsInFlight), Shot()));
        pair.Nothing("rocket");
        Until(() => Shot() == 2 || here.D.U8(L.RocketsInFlight) == 0, "end of the rocket");
        pair.Nothing("explosion");
        Until(() => Shot() == 0, "end of the explosion");
        Assert.True(here.Hint);

        // a laser: the shot flies, hits or ends
        for (int i = 0; i < 3; i++) pair.Pass(Fire);
        Until(() => Shot() == 1, "laser");
        pair.Nothing("laser");
        Until(() => Shot() == 0, "end of the laser");
        Assert.True(here.Hint);

        // the shot of one who has left, and a rocket counted alone
        foreach (var (offset, value) in new[] { (L.ShotState + 6, 2), (L.RocketsInFlight, 1) })
        {
            byte before = here.D.U8(offset);
            Both(offset, (byte)value);
            pair.Next();
            Assert.Equal(value, here.D.U8(offset));
            pair.Nothing($"DS:{offset:X4}");
            Both(offset, before);
            pair.Next();
            Assert.True(here.Hint);
        }

        // the flash 0EDE:1D7E
        Both(L.BattleFlags, 2);
        pair.Next();
        pair.Nothing("flash");
        Until(() => here.D.U8(L.BattleFlags) == 0, "end of the flash");
        Assert.True(here.Hint);

        // player 2 comes back
        Until(() => here.D.U8(L.BattleAlive) == 3, "player 2 back", S);
        pair.Nothing("player 2 is back");
        Until(() => here.D.U8(L.BattleAlive) == 1, "player 2 out again", W);
        Assert.True(here.Hint);

        // the last one at its start: he only has to leave
        Both(L.RobotPhaseMode, AtStart);
        pair.Next();
        pair.Nothing("the last one at its start");
    }

    /// <summary>
    /// A press of one display frame ends the battle wherever it falls between two passes, with and without the computing time: from then on every frame is that of the
    /// original with Esc held from the same frame to the end of the loop. After the loop the core sees no Esc, and the week goes on over the end check into the trade as there.
    /// Counter-check (local), red: Esc for one retrace only.
    /// </summary>
    [GameDataTheory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    public void A_short_press_ends_the_battle_like_Esc(bool computingTime, int before)
    {
        var pair = new Pair(computingTime ? [] : Quick);
        pair.Here.Alone();
        pair.Original.Alone();
        for (int i = 0; i < before; i++) pair.Next();
        pair.Next([K], [Esc]);
        Assert.False(pair.Here.Hint);
        int frames = 1;
        for (; !pair.Here.Ended; frames++)
        {
            Assert.True(frames < 12, "K does not end the battle");
            Assert.Equal(1, pair.Here.D.U8(L.BattleEscKey));
            pair.Next([], [Esc]);
        }
        Assert.True(pair.Original.Ended);
        var seen = new HashSet<int>();
        for (int i = 0; pair.Here.Host.Machine.WeekMachine is not { NextStep: WeekSteps.TradeCall }; i++)
        {
            Assert.True(i < 1000, "the trade does not come");
            pair.Next();
            Assert.False(pair.Here.Hint);
            Assert.Equal(0, pair.Here.D.U8(L.BattleEscKey));
            seen.Add(pair.Here.Host.Machine.WeekMachine!.NextStep);
        }
        for (int i = 0; i < 200; i++) pair.Next();
        Assert.False(pair.Here.Host.GameOver);
        output.WriteLine($"{frames} display frames to the end of the loop, then calls {string.Join(", ", seen)}");
    }

    /// <summary>
    /// K held since before the hint does nothing, however long; let go and pressed again it counts. Counter-check (local), red: the key instead of its press.
    /// </summary>
    [GameDataFact]
    public void A_key_held_before_the_hint_does_not_count()
    {
        var b = new Battle();
        b.Until(() => b.Mode(0) == InField, 200, "field", Fire);
        b.Until(() => b.D.U8(L.BattleAlive) == 1, 200, "player 2 out", W, K);
        Assert.True(b.Hint);
        for (int i = 0; i < 100; i++) b.Next(K);
        Assert.True(b.Hint);
        Assert.False(b.Ended);
        b.Next();
        b.Next(K);
        b.Until(() => b.Ended, 12, "end");
    }

    /// <summary>
    /// In the pause (P) nothing happens on K; the battle ends after the pause. Esc alone ends the battle at any time, with the hint and without. Counter-check: see
    /// <see cref="A_short_press_ends_the_battle_like_Esc"/>.
    /// </summary>
    [GameDataFact]
    public void K_in_the_pause_counts_after_it()
    {
        var b = new Battle(Quick).Alone();
        for (int i = 0; i < 4; i++) b.Next(P);
        for (int i = 0; i < 20; i++) b.Next();
        int passes = b.Passes;
        b.Next(K);
        for (int i = 0; i < 100; i++) b.Next();
        Assert.Equal(passes, b.Passes);
        Assert.False(b.Ended);
        for (int i = 0; i < 10; i++) b.Next(P);
        Assert.Equal((passes, false), (b.Passes, b.Ended));
        b.Until(() => b.Ended, 6, "end");

        foreach (bool alone in new[] { false, true })
        {
            b = new Battle(Quick);
            if (alone) b.Alone();
            b.Until(() => b.Ended, 6, "end with Esc", Esc);
            Assert.False(b.Hint);
        }
    }

    /// <summary>
    /// The pause while the rocket of the last robot flies, K pressed in the pause and held over going on and the end of the flight (R13-T1, #534): the hint
    /// comes back with the end of the flight and not before, K counts only when let go and pressed again. Up to that press the battle is bit for bit that of
    /// <c>--original-kampf</c> with the same keys, where K does nothing afterwards either. Counter-checks (local), red: K counts without a new press; the hint
    /// stands during the flight; the pause forgets that K is held; a press in the pause or in the flight is kept for the hint.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void K_held_from_the_pause_over_the_end_of_a_rocket_does_not_count(bool computingTime)
    {
        var pair = new Pair(computingTime ? [] : Quick);
        Battle here = pair.Here, original = pair.Original;
        Assert.Equal(computingTime, here.Host.Time is not null);
        bool Flying() => here.D.U8(L.RocketsInFlight) != 0 || here.D.S16(L.ShotState) != 0;
        void Until(Func<bool> done, string what, params byte[] held)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.True(i < 3000, $"{what} not reached");
                pair.Next(held);
            }
        }
        // the same keys on both sides; K ends nothing, and the hint stands exactly when nothing is in the air
        void Held(params byte[] held)
        {
            pair.Next(held);
            Assert.Equal(!Flying() && here.D.U8(L.BattleFlags) == 0, here.Hint);
            Assert.Equal((0, false), (here.D.U8(L.BattleEscKey), here.Ended));
        }

        // a rocket of player 1 for player 2, who is back at his start (set by hand as 0EDE:1851 leaves it) and out before it ends
        Until(() => here.Mode(0) == InField, "player 1 in the field", Fire);
        Until(() => here.Mode(1) == InField, "player 2 in the field", Space);
        for (int i = 0; i < 29; i++) pair.Pass(Fire);
        Until(() => here.D.U8(L.RocketsInFlight) != 0, "rocket");
        foreach (var b in new[] { here, original }) b.D.Set(L.RobotPhaseMode + 1, AtStart);
        Until(() => here.D.U8(L.BattleAlive) == 1, "player 2 out", W);
        Assert.Equal((InField, 1, 1), (here.Mode(0), here.D.U8(L.RocketsInFlight), here.D.S16(L.ShotState)));

        // P: the battle stands, the rocket in the air; K goes down in the pause and stays down
        for (int i = 0; i < 12; i++) Held(P);
        int passes = here.Passes;
        for (int i = 0; i < 20; i++) Held();
        for (int i = 0; i < 20; i++) Held(K);
        for (int i = 0; i < 12; i++) Held(K, P);
        Assert.Equal((passes, 1), (here.Passes, here.D.U8(L.RocketsInFlight)));

        // on again: the flight, its end and a while with the hint
        int flight = 0;
        for (; !here.Hint; flight++)
        {
            Assert.True(flight < 3000, "the hint does not come back");
            Held(K);
        }
        Assert.True(here.Passes > passes + 1, "the rocket did not fly on after the pause");
        for (int i = 0; i < 100; i++) Held(K);
        Assert.True(here.Hint);
        output.WriteLine($"{flight} display frames, {here.Passes - passes} passes from the pause to the last one, retrace {here.Host.LastFrame}, display frame {here.Host.Time?.VideoFrame}");

        // let go and pressed again: the end here, nothing with the switch
        Held();
        passes = original.Passes;
        here.Next(K);
        here.Until(() => here.Ended, 12, "end");
        for (int i = 0; i < 100; i++)
        {
            original.Next(K);
            Assert.Equal((0, false), (original.D.U8(L.BattleEscKey), original.Ended));
        }
        Assert.True(original.Passes > passes);
    }

    /// <summary>
    /// Without K the battle is bit for bit that of <c>--original-kampf</c> to the trade: data segment, picture, retraces, sound; the hint has stood meanwhile.
    /// Both drive, shoot, go out and come back with random keys.
    /// </summary>
    [GameDataTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void Without_the_key_the_battle_is_the_original_one(int seed)
    {
        var pair = new Pair();
        var sounds = new List<object>[] { [], [] };
        foreach (var (b, list) in new[] { (pair.Here, sounds[0]), (pair.Original, sounds[1]) })
            ((Traders.App.Sound.HostSound)b.Host.SoundHost).Written += w => list.Add(w);
        pair.Here.Alone();
        pair.Original.Alone();
        var random = new Random(seed);
        byte[] keys = [Up, Down, Right, Fire, W, S, Space];
        var held = new HashSet<byte>();
        int hints = 0;
        for (int i = 0; i < 6000 && !pair.Here.Ended; i++)
        {
            if (random.Next(12) == 0)
            {
                byte key = keys[random.Next(keys.Length)];
                if (!held.Remove(key)) held.Add(key);
            }
            pair.Next([.. held]);
            if (pair.Here.Hint) hints++;
        }
        while (!pair.Here.Ended) pair.Next(Esc);
        for (int i = 0; i < 500; i++) pair.Next();
        output.WriteLine($"{hints} display frames with the hint, {sounds[0].Count} OPL writes");
        Assert.True(hints > 0);
        Assert.NotEmpty(sounds[0]);
        Assert.Equal(sounds[1], sounds[0]);
    }

    /// <summary>
    /// F12 while the hint stands: the report's picture is the game's, without the hint; K typed into the report does nothing, nor does K still held when the
    /// window closes. Pressed again it ends the battle.
    /// </summary>
    [GameDataFact]
    public void F12_works_while_the_hint_stands()
    {
        var b = new Battle().Alone();
        var recorder = new BugReportRecorder(() => new ShownPicture(b.Host.ShownVram, b.Host.ShownDisplayStart, b.Host.ShownDac), new RecentLines(1));
        string folder = Directory.CreateTempSubdirectory("traders-kampf-").FullName;
        try
        {
            var control = new BugReportControl(new HostLoop(b.Host, new AudioThreadProbe.ManualTime(), () => null, TextWriter.Null), b.Host, recorder,
                () => new("0.9.0", "abc", "", "Linux", "Fenster", "Ton", Privacy.Here()), new ReportStore([folder]), () => "", () => new DateTime(2026, 12, 28));
            var keyboard = new HostKeyboard(new HostOptions());
            void Update(params Keys[] pressed) => control.Update(true, UsKeyboard.Hold(pressed), TimeSpan.FromSeconds(1 / 70.0), keys =>
            {
                byte[] held = [.. keyboard.Update(keys)];
                if (control.Window is null) b.Next(held);
            });
            Update();
            Update(Keys.F12);
            Assert.NotNull(control.Window);
            Assert.True(b.Hint);
            for (int i = 0; i < 5; i++)
            {
                Update(Keys.K);
                Update();
            }
            Update(Keys.LeftControl, Keys.Enter);
            string file = control.Window!.SavedTo!;
            Assert.Equal(b.Picture(), PngReader.Colours(File.ReadAllBytes(Path.Combine(UnpackedReport.Folder(file), Report.PictureFile))));
            Update();
            Update(Keys.K); // closes the window
            Assert.Null(control.Window);
            for (int i = 0; i < 30; i++) Update(Keys.K);
            Assert.True(b.Hint);
            Assert.False(b.Ended);
            Update();
            Update(Keys.K);
            for (int i = 0; i < 12; i++) Update();
            Assert.True(b.Ended);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Plays the running game of a session to its end screens. In every battle player 1 is made human and enters the field with a strong robot, the computers leave
    /// without shots, and K ends the battle ten frames after the hint has come. K is pressed again and again in the head of the battle too, where DS:3488 still has
    /// the one bit of the battle before: no hint stands there, and the battle begins.
    /// </summary>
    /// <returns>Week, call, random state, sound commands and picture of every frame; the battles ended with K.</returns>
    private static (List<(int, int, uint, int, int)> Frames, int Battles) PlayWithK(HostSession s, int endWeek)
    {
        var frames = new List<(int, int, uint, int, int)>();
        int battles = 0, inBattle = 0, hint = 0, leftovers = 0;
        (byte Computer, byte Control) seat = default;
        bool loopEnded = false;
        s.Host.Played = e => loopEnded |= e is FieldEvent { Kind: FieldEventKind.LastFrame };
        var d = s.Core;
        for (long until = s.Next + 200_000; s.Ending is null;)
        {
            Assert.True(s.Next < until, $"the game did not end (week {s.Host.Machine.WeekMachine?.Week}, call {s.Host.Machine.WeekMachine?.NextStep})");
            bool offered = s.Host.BattleEnd!.Offered;
            var keys = s.GameKeys(endWeek); // F10 is read by the end check right behind the battle
            if (s.Host.Machine.WeekMachine is not { NextStep: WeekSteps.RobotCall } || s.Host.Robots!.Parts is not [.., (RobotPhasePart.Battle, _)])
            {
                Assert.False(offered);
                Assert.Equal(0, d.U8(L.BattleEscKey));
                Assert.True(inBattle == 0 || hint >= 10, "the battle ended without K");
                inBattle = hint = 0;
            }
            else
            {
                if (inBattle++ == 0)
                {
                    seat = (d.U8(L.IsComputer), d.U8(ControlReader.ControlType));
                    d.Set(L.IsComputer, (byte)0);
                    d.Set(ControlReader.ControlType, KeyControls.RightKeys);
                    d.Set(L.RobotFights, (byte)1);
                    for (int i = 0; i < 6; i++) d.Set(L.RobotParts + i, (byte)59);
                    for (int p = 0; p < 4; p++) d.Set(L.Robot376C + 4 * p, 0u);
                    if (battles > 0 && d.U8(L.BattleAlive) == 1) leftovers++;
                    loopEnded = false;
                }
                Assert.True(inBattle < 400, "K does not end the battle");
                if (loopEnded)
                {
                    // a computer again behind the loop: the planning of the computers comes in the frame in which call 18 returns
                    d.Set(L.IsComputer, seat.Computer);
                    d.Set(ControlReader.ControlType, seat.Control);
                }
                else if (offered)
                {
                    Assert.Equal(InField, d.U8(L.RobotPhaseMode));
                    if (++hint == 10)
                    {
                        keys = [.. keys, K];
                        battles++;
                    }
                }
                else if (d.U8(L.RobotPhaseMode) != InField && inBattle % 6 < 3) keys = [.. keys, Fire, K]; // the head and the first pass
            }
            s.Frame(keys);
            var hash = new HashCode();
            hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(s.Picture().AsSpan()));
            var week = s.Host.Machine.WeekMachine;
            frames.Add((week?.Week ?? -1, week?.NextStep ?? -1, d.U32(L.RandomSeed), s.GameSoundCount, hash.ToHashCode()));
        }
        Assert.Equal(battles - 1, leftovers);
        return (frames, battles);
    }

    /// <summary>
    /// A whole session (AGENTS.md §5): the same game twice, every battle ended with K, each to its end and back to the menu; then the game saved after the first
    /// one is loaded and goes on. The second game is frame by frame the first one, its end screens take as long, and the loaded one runs like the
    /// same file in a fresh session. Counter-checks (local), red: nothing set back after a battle; the mode DS:43B2 not looked at.
    /// </summary>
    [GameDataFact]
    public void A_session_of_games_with_battles_ended_by_K()
    {
        const int menuFade = 60;
        static HostSession Session(byte[]? file = null)
        {
            var session = new HostSession(robots: true) { SaveFile = file };
            session.Host.UseEndBattleKey();
            session.ToMenu(1);
            return session;
        }
        void Same((List<(int, int, uint, int, int)> Frames, int Battles) a, (List<(int, int, uint, int, int)> Frames, int Battles) b, string what)
        {
            output.WriteLine($"{what}: {a.Frames.Count} frames, {a.Battles} battles");
            for (int i = menuFade; i < Math.Min(a.Frames.Count, b.Frames.Count); i++) Assert.True(a.Frames[i] == b.Frames[i], $"{what}, frame {i}: {a.Frames[i]} and {b.Frames[i]}");
            Assert.Equal((a.Frames.Count, a.Battles), (b.Frames.Count, b.Battles));
        }

        var s = Session();
        s.Keys(MenuKeys.F6, MenuKeys.F1, MenuKeys.Enter); // level 4, robot battle every week (nobody can pay for a robot in week 0)
        s.Start(0x5EED0517, dialogLast: false, MenuKeys.Enter);
        var first = PlayWithK(s, endWeek: 2);
        int end = s.PlayToEnd(endWeek: 2);
        s.ToMenu(2);
        s.Keys(MenuKeys.F8, MenuKeys.S, MenuKeys.Enter);
        Assert.NotNull(s.SaveFile);
        s.Start(0x5EED0517, dialogLast: true, MenuKeys.Enter, MenuKeys.N);
        var second = PlayWithK(s, endWeek: 2);
        Assert.Equal(2, first.Battles);
        Same(first, second, "second game");
        Assert.Equal(end, s.PlayToEnd(endWeek: 2));

        s.ToMenu(3);
        s.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter);
        s.Start(0x5EED0518, dialogLast: true, MenuKeys.Enter, MenuKeys.A);
        var loaded = PlayWithK(s, endWeek: 4);
        var fresh = Session(s.SaveFile);
        fresh.Keys(MenuKeys.F8, MenuKeys.L, MenuKeys.Enter);
        fresh.Start(0x5EED0518, dialogLast: true, MenuKeys.Enter, MenuKeys.A);
        Same(PlayWithK(fresh, endWeek: 4), loaded, "loaded game");
        Assert.Equal(2, loaded.Battles);
        Assert.Equal(fresh.PlayToEnd(endWeek: 4), s.PlayToEnd(endWeek: 4));
    }

    /// <summary>The hint is whole in every window from 320 × 200 on, at the bottom in the middle, and the font has all its characters.</summary>
    [Fact]
    public void The_hint_fits_into_the_window()
    {
        Assert.Equal("Last robot: K ends the battle", EndBattleKey.Hint);
        Assert.All(EndBattleKey.Hint, c => Assert.True(PixelFont.Has(c)));
        var canvas = EndBattleKey.Draw();
        // text and plate, with an empty line all around the text
        Assert.Equal(2, canvas.Pixels.Distinct().Count());
        uint plate = canvas.Pixels[0];
        for (int x = 0; x < canvas.Width; x++) Assert.Equal((plate, plate), (canvas.Pixels[x], canvas.Pixels[^(x + 1)]));
        for (int y = 0; y < canvas.Height; y++) Assert.Equal((plate, plate), (canvas.Pixels[y * canvas.Width], canvas.Pixels[(y + 1) * canvas.Width - 1]));
        for (int scale = 1; scale <= 8; scale++)
            foreach (int height in new[] { 200 * scale, 240 * scale })
            {
                var (x, y, s) = EndBattleKey.Place(320 * scale, height);
                Assert.True(s >= 1 && x >= 0 && y >= height / 2, $"{scale}: {x}, {y}, {s}");
                Assert.Equal(height, y + canvas.Height * s);
                Assert.InRange(320 * scale - (2 * x + canvas.Width * s), 0, 1);
            }
    }

    /// <summary>
    /// The switch. Every other combination of the bytes the condition reads offers nothing. Counter-check (local), red: a part of the condition left out.
    /// </summary>
    [GameDataTheory]
    [InlineData(new string[0], true)]
    [InlineData(new[] { "--original-kampf" }, false)]
    [InlineData(new[] { "dos", "--original-kampf", "--original-tasten" }, false)]
    [InlineData(new[] { "--original-laufen", "--original-tasten" }, true)]
    public void The_original_battle_only_comes_with_the_switch(string[] args, bool key)
    {
        var a = HostArguments.Parse(args);
        Assert.Equal(!key, a.OriginalBattle);
        var program = a.CreateProgram(TestGameData.DosDir, new RecordedClock([1]), new NoSaves());
        Assert.Equal(key, program.BattleEnd is not null);
        program.Frame(0, []);
        Assert.Throws<InvalidOperationException>(program.UseEndBattleKey);

        var d = program.Core;
        for (int alive = 0; alive < 16; alive++)
            for (int field = 0; field < 16; field++)
            {
                d.Set(L.BattleAlive, (byte)alive);
                for (int p = 0; p < 4; p++) d.Set(L.RobotPhaseMode + p, (field >> p & 1) != 0 ? InField : AtStart);
                Assert.Equal(alive is 1 or 2 or 4 or 8 && (field & alive) != 0, EndBattleKey.OnlyOneLeft(d));
            }
    }

    /// <summary>The report of the user (#517) as single values: three are done, the last one, a computer, is in the field and nothing flies.</summary>
    [GameDataFact]
    public void The_state_of_the_report_offers_the_key()
    {
        var program = HostArguments.Parse([]).CreateProgram(TestGameData.DosDir, new RecordedClock([1]), new NoSaves());
        var d = program.Core;
        for (int last = 0; last < 4; last++)
        {
            d.Set(L.BattleAlive, (byte)(1 << last));
            for (int p = 0; p < 4; p++) d.Set(L.RobotPhaseMode + p, p == last ? InField : AtStart);
            var end = new EndBattleKey();
            end.Done(d, battle: false);
            Assert.False(end.Offered); // the same bytes outside of the battle
            end.Done(d, battle: true);
            Assert.True(end.Offered);
            end.LoopEnded();
            end.Done(d, battle: true);
            Assert.False(end.Offered);
        }
    }
}
