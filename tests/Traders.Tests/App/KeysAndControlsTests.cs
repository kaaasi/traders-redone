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
using Traders.Core.State;
using Traders.Tests.Audio;
using Traders.Vga;
using Xunit.Abstractions;
using P = Traders.App.Input.KeyPosition;

namespace Traders.Tests.App;

/// <summary>
/// Keys and controls of the host (#490): keys by place, Enter as a fire key (<see cref="EnterFires"/>), key controls only for human players
/// (<see cref="KeyboardControls"/>), W, A, S and D as the left keys (<see cref="LeftHandKeys"/>, #501), and the switch <c>--original-tasten</c> that turns these deviations off. What the original does with the scancodes
/// is checked elsewhere (<see cref="HostInputDifferentialTests"/>, ControlReaderDifferentialTests, the frame tests of the host).
/// </summary>
public class KeysAndControlsTests(ITestOutputHelper output)
{
    private const byte Enter = 0x1C, Fire = 0x52;
    private const int MakeCount = KeyStateTable.MakeCountOffset;

    /// <summary>
    /// Enter gives 1Ch and 52h, Ins and keypad 0 stay, 52h goes with the last of them. With the original's keys Enter gives 1Ch alone. Two keys of
    /// one code stay as at the PC, where the first break clears it. Counter-checks, red: 52h taken from the table alone, keypad Enter left out, the
    /// switch ignored, Enter gives 52h alone.
    /// </summary>
    [Fact]
    public void Enter_fires_as_well_and_fire_ends_with_the_last_key()
    {
        var k = new HostKeyboard(new HostOptions());
        Assert.Equal([Enter, Fire], k.Update([P.Enter]));
        Assert.Equal([Enter, Fire], k.Update([P.Enter, P.Insert]));
        Assert.Equal([Fire], k.Update([P.Insert]));
        Assert.Empty(k.Update([]));
        Assert.Equal([Fire], k.Update([P.Insert]));
        Assert.Equal([Enter, Fire], k.Update([P.Insert, P.Enter]));
        Assert.Equal([Enter, Fire], k.Update([P.Enter]));
        Assert.Empty(k.Update([]));
        Assert.Equal([Enter, Fire], k.Update([P.KeypadEnter]));
        Assert.Equal([Enter, Fire], k.Update([P.KeypadEnter, P.Keypad0]));
        Assert.Equal([Fire], k.Update([P.Keypad0]));
        Assert.Empty(k.Update([]));
        k.Update([P.Enter, P.KeypadEnter]);
        Assert.Contains(Fire, k.Update([P.Enter]));
        Assert.Empty(k.Update([]));

        var original = new HostKeyboard(new HostOptions { OriginalKeys = true });
        Assert.Equal([Enter], original.Update([P.Enter]));
        Assert.Equal([Enter], original.Update([P.KeypadEnter]));
        Assert.Equal([Fire], original.Update([P.Insert]));
        foreach (var keyboard in new[] { k, original })
        {
            keyboard.Update([P.Insert, P.Keypad0]);
            Assert.Empty(keyboard.Update([P.Insert]));
            keyboard.Update([]);
        }
    }

    /// <summary>Several keys held at once all reach the game, whatever their order. A key that is not mapped does nothing.</summary>
    [Fact]
    public void Both_players_can_hold_their_keys_at_once()
    {
        var k = new HostKeyboard(new HostOptions());
        Assert.Equal([0x10, 0x1C, 0x2C, 0x39, 0x48, 0x4B, 0x52], k.Update([P.Up, P.Left, P.Enter, P.Q, P.Z, P.Space, P.F12, P.LeftWindows]));
        Assert.Equal([0x10, 0x39], k.Update([P.Space, P.Q]));
        Assert.Empty(k.Update([])); // the window lost the keyboard
    }

    /// <summary>
    /// The switch reaches the keyboard of the window (review F1): <see cref="HostGame"/> makes it from its options, and there is no other way to make one.
    /// Counter-checks, red: Enter always fires, Enter never fires, the switch the other way round.
    /// </summary>
    [Theory]
    [InlineData(new string[0], true)]
    [InlineData(new[] { "--original-tasten" }, false)]
    [InlineData(new[] { "dos", "--original-tasten", "--aspect" }, false)]
    [InlineData(new[] { "--original-ende" }, true)]
    public void Enter_fires_unless_the_switch_is_given(string[] args, bool fires)
    {
        var keyboard = new HostKeyboard(HostArguments.Parse(args).Options);
        foreach (var enter in new[] { P.Enter, P.KeypadEnter })
        {
            Assert.Equal(fires ? [Enter, Fire] : [Enter], keyboard.Update([enter]));
            Assert.Empty(keyboard.Update([]));
        }
    }

    /// <summary>Counter-check: the option ignored, or the default the original's keys → red.</summary>
    [GameDataTheory]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--original-tasten" }, true)]
    [InlineData(new[] { "dos", "--original-tasten", "--aspect" }, true)]
    [InlineData(new[] { "--original-ende" }, false)]
    public void The_original_keys_only_come_with_the_switch(string[] args, bool original)
    {
        var a = HostArguments.Parse(args);
        Assert.Equal(original, a.Options.OriginalKeys);
        var program = a.CreateProgram(TestGameData.DosDir, new RecordedClock([1]));
        Assert.Equal(!original, program.KeyboardControlsOnly);
        Assert.Equal(new sbyte[] { 4, 3, 0, 1 }, Types(program)); // all four are computers at the start: untouched
    }

    /// <summary>
    /// Where T.EXE reads the two codes Enter now sends: 1Ch (DS:3D63) in the menus 192D only, 52h (DS:3D99) in the control reader 0E9E:0035 only. Every
    /// direct operand of the program counts, whatever the instruction. Any key: DS:115D is only read by 27C6:00D2, which clears it first.
    /// </summary>
    // [ORIGINAL] 192D:0328, 192D:0554, 192D:0BD4, 192D:1146, 192D:1290, 192D:1A90 – 1Ch; 0E9E:00AF – 52h; 27C6:00DD – any key
    [GameDataFact]
    public void The_original_reads_Enter_and_fire_in_different_places()
    {
        var exe = File.ReadAllBytes(TestGameData.Dos("T.EXE"));
        int header = BitConverter.ToUInt16(exe, 8) * 16;
        // cmp byte [address], 0 is how all of them are read; the shorter pattern finds any other instruction with the address
        List<string> Compares(int address) => Find([0x80, 0x3E, (byte)address, (byte)(address >> 8)]);
        List<string> Find(byte[] pattern)
        {
            var found = new List<string>();
            for (int i = header; i + pattern.Length <= header + 0x28DC0; i++) // up to DGROUP
                if (exe.AsSpan(i, pattern.Length).SequenceEqual(pattern)) found.Add($"{i - header:X5}");
            return found;
        }
        static string At(int segment, int offset) => $"{segment * 16 + offset:X5}";
        int[] menus = [0x0328, 0x0335, 0x0554, 0x0561, 0x0BD4, 0x0BE1, 0x1146, 0x1153, 0x1290, 0x1299, 0x1A90, 0x1A9D];
        Assert.Equal(menus.Select(o => At(0x192D, o)), Compares(0x3D47 + Enter));
        Assert.Equal([At(0x0E9E, 0x00AF)], Compares(0x3D47 + Fire));
        Assert.Equal(12, Find([0x63, 0x3D]).Count);
        Assert.Single(Find([0x99, 0x3D]));
        Assert.Equal([At(0x27C6, 0x0071), At(0x27C6, 0x00DA), At(0x27C6, 0x00DF)], Find([0x5D, 0x11]));
    }

    // ------------------------------------------------------------------ programs

    private sealed class Saves(Action<Dgroup>? load = null) : IMenuHost
    {
        public int Calibrations { get; private set; }

        public bool LoadGame(Dgroup state)
        {
            load?.Invoke(state);
            return load is not null;
        }

        public bool SaveGame(Dgroup state) => false;

        public bool CalibrationFailed(int stick, int step)
        {
            Calibrations++;
            return true;
        }
    }

    private static ProgramHost Program(bool original, IMenuHost? saves = null) =>
        HostArguments.Parse(original ? [HostArguments.WithoutComputingTime, HostArguments.OriginalKeys] : [HostArguments.WithoutComputingTime])
            .CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]), saves ?? new Saves());

    private static void Frame(ProgramHost program, IReadOnlyCollection<byte> held) => program.Frame(program.LastFrame + 1, held);

    private static IEnumerable<sbyte> Types(ProgramHost program) => Enumerable.Range(0, 4).Select(p => program.Core.S8(DgroupLayout.ControlDevice + p));

    private static bool InMenu(ProgramHost program) => program.Machine.WeekMachine is null;

    /// <summary>
    /// The host's keyboard as it was until #490: labels, the table of that time (<see cref="UsKeyboard.Before490"/>), keys in the order of their labels.
    /// </summary>
    private sealed class OldKeyboard
    {
        private readonly KeyStateTable _table = new();
        private HashSet<Keys> _held = [];

        public List<byte> Update(IEnumerable<Keys> pressed)
        {
            var now = pressed.Where(UsKeyboard.Before490.ContainsKey).ToHashSet();
            foreach (var (keys, up) in new[] { (_held.Except(now).Order(), 0x80), (now.Except(_held).Order(), 0) })
                foreach (var key in keys)
                {
                    int code = UsKeyboard.Before490[key];
                    if (code > 0xFF) _table.Receive(0xE0);
                    _table.Receive((byte)(code & 0x7F | up));
                }
            _held = now;
            return [.. Enumerable.Range(0, KeyStateTable.Size).Select(i => (byte)i).Where(_table.IsDown)];
        }
    }

    /// <summary>Offsets where the data segments differ, without <paramref name="except"/>.</summary>
    private static string Differences(ProgramHost a, ProgramHost b, params int[] except)
    {
        byte[] x = a.Core.Bytes, y = b.Core.Bytes;
        var different = new List<string>();
        for (int i = 0; different.Count < 20; i++)
        {
            i += x.AsSpan(i).CommonPrefixLength(y.AsSpan(i));
            if (i >= x.Length) break;
            if (!except.Contains(i)) different.Add($"{i:X4}");
        }
        return string.Join(" ", different);
    }

    private static uint[] Picture(ProgramHost program)
    {
        var pixels = new uint[320 * 200];
        FramePresenter.Present(program.ShownVram, program.ShownDisplayStart, program.ShownDac, pixels);
        return pixels;
    }

    /// <summary>Keys in the menus, by frames after the menu began: players 1 and 2 human, then Enter through main and controls menu.</summary>
    private static Keys[] ToTheGame(long t) => t switch
    {
        >= 100 and < 106 => [Keys.F1],
        >= 120 and < 126 => [Keys.F2],
        >= 140 and < 150 => [Keys.Enter],
        >= 300 and < 310 => [Keys.Enter],
        _ => [],
    };

    /// <summary>Two people at one keyboard: every 12 frames each key of both controls is held or not.</summary>
    /// <param name="one">One of so many keys is held.</param>
    private sealed class TwoPlayers(int seed, Keys fire1, double one = 4)
    {
        private readonly Random _random = new(seed);
        private Keys[] _held = [];
        private int _frame;

        public Keys[] Next() => _frame++ % 12 == 0
            ? _held = [.. new[] { Keys.Up, Keys.Down, Keys.Left, Keys.Right, fire1, Keys.Q, Keys.A, Keys.Z, Keys.X, Keys.Space }.Where(_ => _random.NextDouble() < 1 / one)]
            : _held;
    }

    /// <summary>
    /// Without Enter in the game and on a US keyboard nothing has changed but the places of player 2 (#501: W, S, A, D for Q, A, Z, X): a game of two people
    /// over three weeks, with the keyboard as it was, is bit for bit the game with the keyboard as it is, menus included – but for the key byte of 52h while Enter is held in a menu, and the
    /// counter of the makes, which counts both codes. Both players move and fire. Counter-checks, red: one place of player 2 mapped elsewhere, Enter
    /// 52h without 1Ch, a control type of a computer player changed.
    /// </summary>
    [GameDataFact]
    public void A_game_without_Enter_is_the_game_as_before()
    {
        ProgramHost before = Program(original: true), now = Program(original: false);
        var old = new OldKeyboard();
        var keyboard = new HostKeyboard(new HostOptions());
        var players = new TwoPlayers(1, Keys.Insert);
        long menu = -1;
        int enters = 0;
        bool entered = false;
        var acted = new HashSet<(int, sbyte)>();
        while (InMenu(before) || before.Core.S16(DgroupLayout.Week) < 3)
        {
            Assert.True(before.LastFrame < 100_000);
            if (menu < 0 && before.Machine.NextStep == ProgramLoop.MainMenu) menu = before.LastFrame;
            var labels = !InMenu(before) ? players.Next() : menu < 0 ? [] : ToTheGame(before.LastFrame - menu);
            bool enter = labels.Contains(Keys.Enter);
            if (enter && !entered) enters++;
            entered = enter;
            Frame(before, old.Update(labels));
            Frame(now, keyboard.Update(UsKeyboard.Hold(InMenu(before) ? labels : [.. labels.Select(LeftHand)]).Positions));
            string where = $"frame {before.LastFrame}, week {before.Core.S16(DgroupLayout.Week)}";
            string different = Differences(before, now, enter ? [DgroupLayout.KeyState + Fire, MakeCount] : [MakeCount]);
            if (different.Length > 0) Assert.Fail($"{where}: {different}");
            Assert.Equal((byte)(before.Core.U8(MakeCount) + enters), now.Core.U8(MakeCount));
            if (before.LastFrame % 50 == 0 && !Picture(before).AsSpan().SequenceEqual(Picture(now))) Assert.Fail($"{where}: the pictures differ");
            if (!InMenu(before)) Acted(before, acted);
        }
        AssertBothActed(acted);
        output.WriteLine($"{before.LastFrame} frames, {enters} times Enter");
    }

    /// <summary>The key of player 2 that does since #501 what this one does in the original.</summary>
    private static Keys LeftHand(Keys original) => original switch
    {
        Keys.Q => Keys.W, Keys.A => Keys.S, Keys.Z => Keys.A, Keys.X => Keys.D, _ => original,
    };

    private static void Acted(ProgramHost program, HashSet<(int, sbyte)> acted)
    {
        for (int p = 0; p < 2; p++) acted.Add((p, program.Core.S8(ControlReader.Action + p)));
    }

    /// <summary>Right, left, up, down and fire of both players.</summary>
    private static void AssertBothActed(HashSet<(int, sbyte)> acted)
    {
        for (int p = 0; p < 2; p++)
            foreach (var action in new[] { ControlAction.Right, ControlAction.Left, ControlAction.Up, ControlAction.Down, ControlAction.Fire })
                Assert.Contains((p, (sbyte)action), acted);
    }

    /// <summary>
    /// A game of two people on any keyboard, player 1 with the cursor keys and Enter, player 2 with W, A, S, D (#501) and Space, is the
    /// game the original's scancodes give with Ins as the fire key – the byte of 1Ch (read by no phase) and the counter of the makes apart. The scancodes
    /// of the other game are written out here. The old keys of player 2, pressed at random on top (Q, and Y and X of a German keyboard), change nothing. In the
    /// second game most of the keys are held most of the time. Counter-checks, red: Enter without 52h, A and S also as the key they are in the menus, an old
    /// key still steering, up and down exchanged.
    /// </summary>
    [GameDataTheory]
    [InlineData(P.Enter, 2, 4)]
    [InlineData(P.KeypadEnter, 7, 1.5)]
    public void A_game_of_two_people_with_Enter_as_fire(P enter, int seed, double one)
    {
        // by the label of the original's key on a US keyboard: the place that does the same now, the code the original reads
        var keys = new Dictionary<Keys, (P Place, byte Code)>
        {
            [Keys.Up] = (P.Up, 0x48), [Keys.Down] = (P.Down, 0x50), [Keys.Left] = (P.Left, 0x4B), [Keys.Right] = (P.Right, 0x4D), [Keys.Enter] = (enter, Fire),
            [Keys.Q] = (P.W, 0x10), [Keys.A] = (P.S, 0x1E), [Keys.Z] = (P.A, 0x2C), [Keys.X] = (P.D, 0x2D), [Keys.Space] = (P.Space, 0x39),
        };
        ProgramHost original = Program(original: true), now = Program(original: false);
        var keyboard = new HostKeyboard(new HostOptions());
        var menuKeys = new OldKeyboard();
        var players = new TwoPlayers(seed, Keys.Enter, one);
        var stray = new Random(seed);
        P[] old = [P.Q, P.Z, P.X], strayed = [];
        long menu = -1;
        var acted = new HashSet<(int, sbyte)>();
        while (InMenu(original) || original.Core.S16(DgroupLayout.Week) < 2)
        {
            Assert.True(original.LastFrame < 100_000);
            if (menu < 0 && original.Machine.NextStep == ProgramLoop.MainMenu) menu = original.LastFrame;
            if (InMenu(original))
            {
                var labels = menu < 0 ? [] : ToTheGame(original.LastFrame - menu);
                Frame(original, menuKeys.Update(labels));
                Frame(now, keyboard.Update(UsKeyboard.Hold(labels).Positions));
            }
            else
            {
                var labels = players.Next();
                Frame(original, [.. labels.Select(k => keys[k].Code)]);
                if (stray.Next(9) == 0) strayed = [.. old.Where(_ => stray.Next(2) == 0)];
                Frame(now, keyboard.Update(labels.Select(k => keys[k].Place).Concat(strayed)));
                Acted(now, acted);
            }
            string different = Differences(original, now, [MakeCount, DgroupLayout.KeyState + Enter, .. InMenu(original) ? new[] { DgroupLayout.KeyState + Fire } : []]);
            if (different.Length > 0) Assert.Fail($"frame {original.LastFrame}: {different}");
        }
        AssertBothActed(acted);
    }

    /// <summary>
    /// The Enter that confirms a menu never fires in the game, however long it is held: the menu goes on when it is released. Through all menus that end
    /// with Enter, held for five seconds each, the program is the one of the original's keys, from the menu into the week report, the first
    /// screen that waits for fire; no player's fire is ever reported there. Counter-check, red: 52h held on after Enter was released.
    /// </summary>
    [GameDataTheory]
    [InlineData(P.Enter)]
    [InlineData(P.KeypadEnter)]
    public void Enter_held_in_the_menus_does_not_fire_in_the_game(P enter)
    {
        ProgramHost original = Program(original: true), now = Program(original: false);
        HostKeyboard plain = new(new HostOptions { OriginalKeys = true }), fires = new(new HostOptions());
        void Run(int frames, params P[] held)
        {
            for (int i = 0; i < frames; i++)
            {
                Frame(original, plain.Update(held));
                Frame(now, fires.Update(held));
                string different = Differences(original, now, held.Contains(enter) ? [MakeCount, DgroupLayout.KeyState + Fire] : [MakeCount]);
                if (different.Length > 0) Assert.Fail($"frame {now.LastFrame}: {different}");
                for (int p = 0; p < 4; p++) Assert.Equal(0, now.Core.U8(ControlReader.FlagFire + p));
            }
        }

        while (now.Machine.NextStep < ProgramLoop.MainMenu) Run(1);
        Run(100);
        Run(5, P.F1);
        Run(20);
        Run(5, P.F2);
        Run(20);
        foreach (var sub in new[] { P.F6, P.F7, P.F8, P.F9 })
        {
            Run(5, sub);
            Run(150);
            Run(350, enter);
            Run(150);
        }
        Run(350, enter); // main menu
        Assert.True(InMenu(now));
        Run(150);
        Run(350, enter); // controls menu
        Assert.True(InMenu(now));
        int waited = 0;
        while (InMenu(now)) { Run(1); Assert.True(++waited < 200); }
        Run(1500); // the week report comes and waits until both people have fired
        Assert.Equal(WeekSteps.ReportCall, now.Machine.WeekMachine!.NextStep);
        bool fired = false;
        for (int i = 0; i < 20 && !fired; i++)
        {
            Frame(now, fires.Update([enter])); // pressed anew it fires
            fired = now.Core.S8(ControlReader.Action) == (sbyte)ControlAction.Fire;
        }
        Assert.True(fired);
        output.WriteLine($"{now.LastFrame} frames");
    }

    // ------------------------------------------------------------------ W, A, S, D (#501)

    /// <summary>The places whose key means one thing in the menus and another in the game.</summary>
    private static readonly P[] LeftHandPlaces = [P.W, P.A, P.S, P.D, P.Q, P.Z, P.X];

    /// <summary>
    /// Where T.EXE reads the codes of the seven places: 10h, 1Eh and 1Fh in the menus 192D (quit; "continue?"; sound and save), 10h, 1Eh, 2Ch and 2Dh in the
    /// control reader 0E9E:0035; W (11h) and D (20h) nowhere. So no phase of the game reads one of them but through the control reader, and the change of
    /// meaning belongs to the border between menus and week loop. Every direct operand of the program counts.
    /// </summary>
    // [ORIGINAL] 0E9E:00C1, 0E9E:00D2, 0E9E:00E1, 0E9E:00F2 – left keys; 192D:0314, 192D:12ED, 192D:0BBF, 192D:1131 – Q, A, S, S
    [GameDataFact]
    public void The_original_reads_the_left_keys_in_the_menus_and_the_control_reader_only()
    {
        var exe = File.ReadAllBytes(TestGameData.Dos("T.EXE"));
        int header = BitConverter.ToUInt16(exe, 8) * 16;
        string Compares(byte code)
        {
            byte[] pattern = [0x80, 0x3E, (byte)(0x47 + code), 0x3D]; // cmp byte [3D47 + code], 0
            return string.Join(" ", Enumerable.Range(0, 0x28DC0).Where(i => exe.AsSpan(header + i, 4).SequenceEqual(pattern))
                .Select(i => i / 16 is >= 0x192D and < 0x1C68 ? $"192D:{i - 0x192D0:X4}" : i / 16 is >= 0x0E9E and < 0x0EDE ? $"0E9E:{i - 0xE9E0:X4}" : $"{i:X5}"));
        }
        Assert.Equal("0E9E:00E1 192D:0314 192D:0321", Compares(0x10));
        Assert.Equal("0E9E:00F2 192D:12ED", Compares(0x1E));
        Assert.Equal("192D:0BBF 192D:0BCD 192D:1131 192D:113F", Compares(0x1F));
        Assert.Equal("0E9E:00D2", Compares(0x2C));
        Assert.Equal("0E9E:00C1", Compares(0x2D));
        Assert.Equal("", Compares(0x11));
        Assert.Equal("", Compares(0x20));
    }

    /// <summary>
    /// Every combination of the ten keys of both players, and the three old keys on top of each: direction and fire of player 2 follow W, A, S, D and Space
    /// (up before down, right before left, as 0E9E:0035 has it), player 1 is not touched. With the original's keys Q, A, Z, X steer. Counter-checks, red:
    /// A left at 1Eh, Q or X still steering, W and S exchanged.
    /// </summary>
    [GameDataTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_combination_of_held_keys_steers_both_players(bool original)
    {
        var program = InTheReport(original, out var keyboard);
        P[] right = [P.Right, P.Left, P.Up, P.Down, P.Insert], left = original ? [P.X, P.Z, P.Q, P.A, P.Space] : [P.D, P.A, P.W, P.S, P.Space];
        P[] others = original ? [P.W, P.S, P.D] : [P.Q, P.Z, P.X];
        static ControlBits Bits(int held)
        {
            var bits = (held & 1) != 0 ? ControlBits.Right : (held & 2) != 0 ? ControlBits.Left : 0;
            bits |= (held & 4) != 0 ? ControlBits.Up : (held & 8) != 0 ? ControlBits.Down : 0;
            return bits | (ControlBits)(held & 16);
        }
        for (int set = 0; set < 1024; set++)
            foreach (var more in new[] { [], others })
            {
                int one = set & 31, two = set >> 5;
                Frame(program, keyboard.Update([.. right.Where((_, i) => (one >> i & 1) != 0), .. left.Where((_, i) => (two >> i & 1) != 0), .. more]));
                // the key table is what every reader of the game sees; the reader itself runs on a copy, so the report does not go on
                var state = new Dgroup([.. program.Core.Bytes]);
                ControlReader.ReadBits(state, KeyboardOnlyDevices.Instance);
                Assert.Equal((Bits(one), Bits(two)), ((ControlBits)state.U8(ControlReader.Bits), (ControlBits)state.U8(ControlReader.Bits + 1)));
                if (!InMenu(program) && program.Machine.WeekMachine!.NextStep == WeekSteps.ReportCall) continue;
                program = InTheReport(original, out keyboard);
            }
    }

    /// <summary>Two people in the week report of a new game, where the controls are read and wait for fire; no key held.</summary>
    private static ProgramHost InTheReport(bool original, out HostKeyboard keyboard, params P[] held)
    {
        var program = Program(original);
        keyboard = new HostKeyboard(new HostOptions { OriginalKeys = original });
        ToControls(program, 0, 1);
        ToTheReport(program, keyboard, held);
        return program;
    }

    /// <summary>From the controls menu into the week report, <paramref name="held"/> all the way; no player does anything there.</summary>
    private static void ToTheReport(ProgramHost program, HostKeyboard keyboard, params P[] held)
    {
        for (int i = 0; i < 20; i++) Frame(program, keyboard.Update(held));
        for (int i = 0; i < 10; i++) Frame(program, keyboard.Update([P.Enter, .. held]));
        OnIntoTheReport(program, keyboard, held);
    }

    private static void OnIntoTheReport(ProgramHost program, HostKeyboard keyboard, params P[] held)
    {
        for (int i = 0; InMenu(program); i++)
        {
            Assert.True(i < 300);
            byte makes = program.Core.U8(MakeCount);
            Frame(program, keyboard.Update(held));
            Assert.Equal(makes, program.Core.U8(MakeCount)); // a key held on is no new press, at the border neither
        }
        for (int i = 0; i < 1500; i++)
        {
            for (int p = 0; p < 2; p++) Assert.Equal(0, program.Core.U8(ControlReader.Bits + p));
            Frame(program, keyboard.Update(held));
        }
        Assert.Equal(WeekSteps.ReportCall, program.Machine.WeekMachine!.NextStep);
    }

    private static ControlBits BitsOfPlayer2(ProgramHost program, HostKeyboard keyboard, params P[] held)
    {
        for (int i = 0; i < 3; i++) Frame(program, keyboard.Update(held));
        return (ControlBits)program.Core.U8(ControlReader.Bits + 1);
    }

    /// <summary>
    /// Keys held from the menu into the game do nothing there – neither as the menu's key nor as the game's – until they are pressed anew; then they
    /// steer, and none hangs once it is up. Another key pressed meanwhile steers at once. Counter-checks, red: nothing let go at the border, the keys of the menu
    /// still valid in the game, a key let go for good, the presses counted behind the translation.
    /// </summary>
    [GameDataTheory]
    [InlineData(P.W, ControlBits.Up)]
    [InlineData(P.A, ControlBits.Left)]
    [InlineData(P.S, ControlBits.Down)]
    [InlineData(P.D, ControlBits.Right)]
    [InlineData(P.Q, ControlBits.None)]
    [InlineData(P.Z, ControlBits.None)]
    [InlineData(P.X, ControlBits.None)]
    public void A_key_held_from_the_menu_into_the_game_counts_when_it_is_pressed_anew(P key, ControlBits steers)
    {
        var program = InTheReport(false, out var keyboard, key);
        var (other, otherSteers) = key is P.W or P.S ? (P.A, ControlBits.Left) : (P.S, ControlBits.Down);
        Assert.Equal(otherSteers, BitsOfPlayer2(program, keyboard, key, other));
        Assert.Equal(ControlBits.None, BitsOfPlayer2(program, keyboard, key));
        Assert.Equal(ControlBits.None, BitsOfPlayer2(program, keyboard));
        byte makes = program.Core.U8(MakeCount);
        Assert.Equal(steers, BitsOfPlayer2(program, keyboard, key));
        Assert.Equal((byte)(makes + 1), program.Core.U8(MakeCount)); // "any key" of the end screens: every key counts, also one that does not steer
        Assert.Equal(ControlBits.None, BitsOfPlayer2(program, keyboard));
    }

    /// <summary>
    /// Out of the game with Backspace and all seven keys held: the menu takes none of them (Q would quit, S turn the sound off) until they are pressed anew, then Q, A
    /// and S are the menu's keys again. A, which answers "continue?", held on into the game does not steer. Counter-checks, red: nothing let go at the border,
    /// the keys translated in the menu as well.
    /// </summary>
    [GameDataFact]
    public void Keys_held_from_the_game_into_the_menu_count_when_they_are_pressed_anew()
    {
        var program = InTheReport(false, out var keyboard);
        void Run(int frames, params P[] held)
        {
            for (int i = 0; i < frames; i++) Frame(program, keyboard.Update(held));
        }
        void ToTheMenu(params P[] held)
        {
            for (int i = 0; !InMenu(program); i++)
            {
                Assert.True(i < 2000);
                Run(1, i % 20 < 10 ? [P.Backspace, .. held] : [P.Backspace, P.Insert, P.Space, .. held]); // the report ends when both have fired
            }
            Assert.Equal(ProgramLoop.MainMenu, program.Machine.NextStep);
        }
        short Sound() => program.Core.S16(DgroupLayout.Sound);

        ToTheMenu(LeftHandPlaces);
        Run(300, LeftHandPlaces);
        Assert.Equal((ProgramStatus.Waiting, ProgramLoop.MainMenu), (program.Machine.Status, program.Machine.NextStep));
        Run(5, [P.F7, .. LeftHandPlaces]);
        Run(200, LeftHandPlaces);
        Assert.Equal(1, Sound());
        Run(5);
        Run(100, P.W, P.D);
        Assert.Equal(1, Sound());
        Run(5, P.S);
        Assert.Equal(0, Sound());
        Run(5);
        Run(5, P.S);
        Assert.Equal(1, Sound());
        Run(5);
        Run(5, P.Enter);
        Run(200);

        Run(10, P.Enter);
        Run(200);
        Run(10, P.Enter); // controls
        Run(200);
        Run(1, P.A);      // "continue?" – yes, and straight into the week
        OnIntoTheReport(program, keyboard, P.A);
        Assert.Equal(2, program.Core.U8(MenuLayout.Choice));
        Assert.Equal(ControlBits.None, BitsOfPlayer2(program, keyboard));
        Assert.Equal(ControlBits.Left, BitsOfPlayer2(program, keyboard, P.A));

        ToTheMenu();
        Run(200);
        Run(5, P.Q);
        Run(20);
        Assert.Equal(ProgramStatus.Ended, program.Machine.Status);
    }

    // ------------------------------------------------------------------ controls

    /// <summary>Into the controls menu with these players human (F-keys of the main menu).</summary>
    private static void ToControls(ProgramHost program, params int[] humans)
    {
        while (program.Machine.NextStep < ProgramLoop.MainMenu) Frame(program, []);
        for (int i = 0; i < 100; i++) Frame(program, []);
        foreach (int p in humans) Press(program, (byte)(0x3B + p));
        Press(program, Enter, 150);
    }

    private static void Press(ProgramHost program, byte code, int after = 20)
    {
        for (int i = 0; i < 5; i++) Check(program, [code]);
        for (int i = 0; i < after; i++) Check(program, []);
    }

    /// <summary>One frame; with the deviation every human player has a key control after it.</summary>
    private static void Check(ProgramHost program, IReadOnlyCollection<byte> held)
    {
        Frame(program, held);
        if (!program.KeyboardControlsOnly) return;
        for (int p = 0; p < 4; p++)
            Assert.True(program.Core.U8(DgroupLayout.IsComputer + p) == 1 || program.Core.S8(DgroupLayout.ControlDevice + p) is 3 or 4, $"frame {program.LastFrame}: player {p + 1}");
    }

    /// <summary>
    /// Four people: players 1 and 3 get the right keys, 2 and 4 the left ones; F1–F4 change to and fro, there is no calibration, and the menu shows
    /// what is set. The picture and the whole data segment are those of the original whose players come to the same types by its own way
    /// (preset in its data segment, then the same keys). Counter-checks, red: the type set after the scene has drawn, always the player's own keys
    /// instead of the other ones, players 3 and 4 exchanged.
    /// </summary>
    [GameDataFact]
    public void The_controls_menu_goes_to_and_fro_between_the_keys()
    {
        var saves = new Saves();
        ProgramHost now = Program(original: false, saves), original = Program(original: true, saves);
        ToControls(now, 0, 1, 2, 3);
        Assert.Equal(new sbyte[] { 4, 3, 4, 3 }, Types(now));
        ToControls(original, 0, 1, 2, 3);
        Assert.Equal(new sbyte[] { 4, 3, 0, 1 }, Types(original));
        foreach (var (p, type) in new[] { (0, 2), (1, 3), (2, 2), (3, 3) }) original.Core.Set(DgroupLayout.ControlDevice + p, (sbyte)type);
        foreach (byte key in new byte[] { 0x3B, 0x3C, 0x3D, 0x3D, 0x3E }) // F1, F2, F4 once, F3 twice
        {
            Press(now, key);
            Press(original, key);
        }
        Assert.Equal(new sbyte[] { 3, 4, 4, 4 }, Types(now));
        Assert.Equal("", Differences(original, now));
        Assert.Equal(Picture(original), Picture(now));
        Press(now, Enter, 0);
        for (int i = 0; InMenu(now); i++) { Check(now, []); Assert.True(i < 200); }
        Assert.Equal(0, saves.Calibrations);
        Assert.Equal(new sbyte[] { 3, 4, 4, 4 }, Types(now));
    }

    /// <summary>With the switch the menu counts through all six types and calibrates a joystick, as the original does.</summary>
    [GameDataFact]
    public void The_switch_brings_all_controls_back()
    {
        var saves = new Saves();
        var program = Program(original: true, saves);
        ToControls(program, 0);
        var seen = new List<sbyte>();
        for (int i = 0; i < 6; i++)
        {
            Press(program, 0x3B);
            seen.Add(program.Core.S8(DgroupLayout.ControlDevice));
        }
        Assert.Equal(new sbyte[] { 5, 0, 1, 2, 3, 4 }, seen);
        Press(program, 0x3B);
        Press(program, 0x3B);
        Press(program, Enter, 200);
        Assert.Equal(1, saves.Calibrations);
        Assert.True(InMenu(program));
    }

    /// <summary>
    /// A saved game with other controls: every human gets a key control in the frame of loading – type 5 of player 1 the right keys, though its type was
    /// 4 before, as after F1 –, computer players keep theirs, and a computer player made human in the menu gets one too. The game goes on without a
    /// calibration. With the switch the file's types stay. Counter-checks, red: applied only at the start, computer players changed too, 5
    /// always taken for the next type after 4.
    /// </summary>
    [GameDataTheory]
    [InlineData(5, 0, 2, 1)]
    [InlineData(0, 5, 5, 2)]
    [InlineData(3, 4, 1, 5)]
    public void Saved_games_with_other_controls_get_the_keys(int type1, int type2, int type3, int type4)
    {
        int[] types = [type1, type2, type3, type4];
        void Load(Dgroup state)
        {
            for (int p = 0; p < 4; p++)
            {
                state.Set(DgroupLayout.ControlDevice + p, (sbyte)types[p]);
                state.Set(DgroupLayout.IsComputer + p, (byte)(p == 3 ? 1 : 0));
            }
        }
        foreach (bool original in new[] { false, true })
        {
            var saves = new Saves(Load);
            var program = Program(original, saves);
            while (program.Machine.NextStep < ProgramLoop.MainMenu) Frame(program, []);
            for (int i = 0; i < 100; i++) Frame(program, []);
            Press(program, 0x3B); // player 1 human: type 4
            Press(program, 0x42, 150); // F8
            Press(program, 0x26); // L
            if (original)
            {
                Assert.Equal(types.Select(t => (sbyte)t), Types(program));
                continue;
            }
            sbyte[] expected = [(sbyte)(type1 == 3 ? 3 : 4), (sbyte)(type2 == 4 ? 4 : 3), 4, (sbyte)type4];
            Assert.Equal(expected, Types(program));
            Press(program, Enter, 150); // back to the main menu
            Press(program, 0x3E); // player 4 human
            expected[3] = 3;
            Assert.Equal(expected, Types(program));
            Press(program, 0x3E); // and back
            Press(program, Enter, 150);
            Press(program, Enter, 150); // controls menu
            Press(program, 0x1E, 0); // continue the game
            for (int i = 0; InMenu(program); i++) { Check(program, []); Assert.True(i < 200); }
            Assert.Equal(expected, Types(program));
            Assert.Equal(0, saves.Calibrations);
        }
    }

    // ------------------------------------------------------------------ bug report window

    /// <summary>
    /// The window of F12 works by label, the game by place (#486, #490). On a German keyboard Ctrl and the key labelled V paste, whatever its place, and the
    /// typed characters come as text. The Enter of Ctrl+Enter held on does not close the window; Enter closes it once pressed again, or another key does
    /// while Enter is held. Either way it does not fire until it was released.
    /// Counter-checks, red: the window given the places, the keys not blocked after closing.
    /// </summary>
    [Fact]
    public void The_bug_report_window_reads_labels_and_its_Enter_does_not_fire()
    {
        string folder = Directory.CreateTempSubdirectory("traders-tasten-").FullName;
        try
        {
            var vram = new ModeXMemory();
            var dac = DemoPicture.ColourBars(vram);
            var recorder = new BugReportRecorder(() => new ShownPicture(vram, 0, dac), new RecentLines(10));
            using var loop = new HostLoop(null, new AudioThreadProbe.ManualTime(), () => null, TextWriter.Null) { Recorder = recorder };
            loop.Load();
            var control = new BugReportControl(loop, null, recorder, () => new("0.9.0", "abc", "", "Linux", "Fenster", "Ton", Privacy.Here()),
                new ReportStore([folder]), () => "Text", () => new DateTime(2026, 12, 24));
            var keyboard = new HostKeyboard(new HostOptions());
            IReadOnlyList<byte> game = [];
            void Update(params (P Place, Keys Label)[] held) => control.Update(true, new HeldKeys([.. held.Select(k => k.Place)], [.. held.Select(k => k.Label)]),
                TimeSpan.FromSeconds(0.5), pressed => game = [.. keyboard.Update(pressed)]);

            (P, Keys) f12 = (P.F12, Keys.F12), ctrl = (P.LeftControl, Keys.LeftControl), enter = (P.Enter, Keys.Enter);
            Update();
            Update(enter);
            Assert.Equal([Enter, Fire], game);
            Update(f12);
            Assert.Empty(game);
            Update();
            Update((P.Z, Keys.Y));
            control.Type('y');
            Update((P.Apostrophe, Keys.None));
            control.Type('ä');
            Update();
            Update(ctrl, (P.K, Keys.V)); // a layout with V elsewhere
            Update(ctrl);
            Update(ctrl, (P.V, Keys.K));
            Assert.Equal("yäText", control.Window!.Field.Text);
            Update(ctrl);
            Update(ctrl, enter);
            Assert.NotNull(control.Window.SavedTo);
            for (int i = 0; i < 20; i++) Update(enter);
            Assert.NotNull(control.Window);
            Update();
            Update(enter);
            Assert.Null(control.Window);
            StaysOut();

            Update();
            Update(f12);
            Update();
            Update(ctrl, enter);
            Update(enter);
            Assert.NotNull(control.Window!.SavedTo);
            Update(enter, (P.Escape, Keys.Escape));
            Assert.Null(control.Window);
            StaysOut();

            void StaysOut()
            {
                for (int i = 0; i < 5; i++)
                {
                    Update(enter);
                    Assert.Empty(game);
                }
                Update();
                Update(enter);
                Assert.Equal([Enter, Fire], game);
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
