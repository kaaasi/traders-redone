using System.Collections.Concurrent;
using System.Reflection;
using Traders.App;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Audio.Effects;
using Traders.Audio.Music;
using Traders.Audio.Opl;
using Traders.Core;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.Tests.Phases;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// The sound control split into the game's side (<see cref="GameSound"/>) and the player (<see cref="SoundPlayer"/>), connected only by
/// the queue of instructions (#475 part 2, docs/analyse/AUDIOTHREAD.md §4): against the sound control before the split
/// (<see cref="HostSoundBeforeSplit"/>) over whole games, and the rules of the two sides on their own.
/// </summary>
public class HostSoundSplitTests(ITestOutputHelper output)
{
    /// <summary>One program with what its sound did: per tick the playback state and the interrupt's length, and the OPL writes.</summary>
    private sealed record Run(ProgramHost Host, List<(byte State, long Interrupt)> Ticks, List<OplWrite> Writes, Action<long, bool> Tick);

    private static HostArguments Arguments(bool computingTime) =>
        HostArguments.Parse(computingTime ? [] : [HostArguments.WithoutComputingTime]);

    private static Run New(bool computingTime)
    {
        var host = Arguments(computingTime).CreateProgram(TestGameData.DosDir, new RecordedClock([0x1234]), new NoSaveFile());
        var sound = Assert.IsType<HostSound>(host.SoundHost);
        var ticks = new List<(byte, long)>();
        var writes = new List<OplWrite>();
        sound.Written += writes.Add;
        if (host.Time is { } time)
        {
            var tick = time.TimerTick!;
            time.TimerTick = () =>
            {
                byte state = sound.PlaybackState;
                long n = tick();
                ticks.Add((state, n));
                return n;
            };
        }
        return new(host, ticks, writes, (t, chained) =>
        {
            ticks.Add((sound.PlaybackState, 0));
            sound.Tick(t, chained);
        });
    }

    /// <summary>The same program on the sound control before the split, wired as <see cref="ProgramHost.UseComputingTime"/> did.</summary>
    private static Run Old(bool computingTime)
    {
        var arguments = Arguments(computingTime);
        Dgroup? core = null;
        var sound = HostSoundBeforeSplit.ForDirectory(TestGameData.DosDir, (_, offset) =>
        {
            int end = Array.IndexOf(core!.Bytes, (byte)0, offset);
            return System.Text.Encoding.ASCII.GetString(core.Bytes, offset, end - offset);
        });
        var host = new ProgramHost(TestGameData.DosDir, new RecordedClock([0x1234]), new NoSaveFile(), arguments.SkipRobotPhase,
            arguments.ReturnToMenu, sound, !arguments.SkipRobotPhase);
        core = host.Core;
        var ticks = new List<(byte, long)>();
        var writes = new List<OplWrite>();
        sound.Written += writes.Add;
        if (computingTime)
        {
            var time = host.UseComputingTime();
            var timer = new TimerTicks();
            long tick = 0;
            time.TimerTick = () =>
            {
                byte state = sound.PlaybackState;
                sound.Tick(++tick, timer.Tick());
                ticks.Add((state, sound.LastInterrupt));
                return sound.LastInterrupt;
            };
            sound.Defer = true;
            host.Logic.SoundIssued = () => sound.EffectPoints.Enqueue(host.Driver.Instructions);
            time.RunSound = until =>
            {
                sound.RunDeferred(until);
                if (until == long.MaxValue) sound.EffectPoints.Clear();
            };
        }
        return new(host, ticks, writes, (t, chained) =>
        {
            ticks.Add((sound.PlaybackState, 0));
            sound.Tick(t, chained);
        });
    }

    /// <summary>
    /// A whole game twice, on the split sound and on the one before: intro, menu, four computers, two weeks (call 18 as the program plays it), the end
    /// (target 0 from week 1 on) with its music, back to the menu. In every display frame the whole data segment (with the random state
    /// DS:10D2), the retraces and the display frame are the same, in every timer tick the playback state and – with the computing
    /// time – the interrupt's length, and the OPL writes are the same with the same ticks. Without the computing time the host ticks
    /// before each frame, as <see cref="HostGame"/>, and no interrupt is counted.
    /// Counter-checks (local), all red: the end of a piece without <see cref="GameSound.DosSetTimerVector"/>; the music's instructions left
    /// out; the playback state without function 12h; an instruction with the wrong tick; the silent machine without its reset.
    /// </summary>
    [GameDataTheory]
    [InlineData(true, 30)]
    [InlineData(false, 30)]
    [InlineData(true, 250)] // the intro (211 s) ends by itself in the menu
    [InlineData(false, 250)]
    public void A_game_runs_and_sounds_as_before_the_split(bool computingTime, int start)
    {
        Run now = New(computingTime), old = Old(computingTime);
        var clock = new HostClock();
        var timer = new TimerTicks();
        long tick = 0, frame = 0;
        int week = 0, compared = 0, written = 0;
        long menuAgain = -1;
        var held = new List<byte>();
        for (; menuAgain < 0 || frame < menuAgain + 20 * 70; frame++)
        {
            Assert.True(frame < 70 * 3600, $"not back in the menu after an hour: week {week}, step {now.Host.Machine.NextStep}");
            clock.Advance(TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 70 + 1));
            if (!computingTime)
                for (; tick < clock.Ticks;)
                {
                    bool chained = timer.Tick();
                    tick++;
                    now.Tick(tick, chained);
                    old.Tick(tick, chained);
                }
            // F6, F1, ENTER, ENTER as SoundLatencyProbe; in the end screens ENTER every 5 s
            double t = frame / 70.0;
            held.Clear();
            foreach (var (at, code) in new (double, byte)[] { (start, 0x40), (start + 2, 0x3B), (start + 4, 0x1C), (start + 6, 0x1C) })
                if (t >= at && t < at + 0.1) held.Add(code);
            if (now.Host.GameOver && menuAgain < 0 && t % 5 < 0.1) held.Add(0x1C);
            now.Host.Frame(frame, held);
            old.Host.Frame(frame, held);

            if (!now.Host.Core.Bytes.AsSpan().SequenceEqual(old.Host.Core.Bytes)) Assert.Fail($"frame {frame}: the data segments differ");
            Assert.True((now.Host.LastFrame, now.Host.Time?.VideoFrame) == (old.Host.LastFrame, old.Host.Time?.VideoFrame),
                $"frame {frame}: retrace {now.Host.LastFrame}, before {old.Host.LastFrame}");
            Assert.True(now.Ticks.Count == old.Ticks.Count, $"frame {frame}: {now.Ticks.Count} ticks, before {old.Ticks.Count}");
            for (; compared < now.Ticks.Count; compared++)
                Assert.True(now.Ticks[compared] == old.Ticks[compared],
                    $"tick {compared + 1}: (state, instructions) {now.Ticks[compared]}, before {old.Ticks[compared]}");
            for (; written < Math.Min(now.Writes.Count, old.Writes.Count); written++)
                Assert.True(now.Writes[written] == old.Writes[written],
                    $"OPL write {written}: {now.Writes[written]}, before {old.Writes[written]}");
            Assert.Equal(old.Writes.Count, now.Writes.Count);

            if (now.Host.Machine.WeekMachine is { } w && w.Week != week)
            {
                week = w.Week;
                foreach (var h in new[] { now.Host, old.Host }) h.Core.Set(DgroupLayout.Target, 0u);
            }
            if (menuAgain < 0 && now.Host.MenuReturn!.Returns == 1) menuAgain = frame;
        }
        var commands = ((HostSound)now.Host.SoundHost).Executed;
        var names = new Dictionary<ushort, string>();
        for (int i = 0; i < 3; i++)
            names[now.Host.Core.U16((ushort)(SoundControl.PieceNames + 4 * i))] = MusicSchedule.GamePieces[i].File;
        string loads = string.Join(' ', commands.Where(c => c is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Load }).Select(c => names[c.Cx]));
        int effects = commands.Count(c => c.Kind == SoundCommandKind.Effect);
        output.WriteLine($"{frame} frames, {compared} ticks, {commands.Count} commands ({loads}; {effects} effects), {written} OPL writes, " +
            $"{now.Ticks.Count(x => x.State != 0)} ticks with music, weeks {week}");
        Assert.Equal("TRADINTR TRAD_END TRADMENU", loads);
        // the first effect stops the intro, unless it has ended by itself
        var intro = commands.TakeWhile(c => c.Kind != SoundCommandKind.Effect);
        Assert.Equal(start < 211, intro.Any(c => c is { Kind: SoundCommandKind.Driver, Function: SoundCommand.Stop }));
        Assert.True(effects > 50, $"only {effects} effects");
        Assert.Contains(now.Ticks, x => x.State == 0);
        Assert.Contains(now.Ticks, x => x.State != 0);
        Assert.Equal(computingTime, now.Ticks.Any(x => x.Interrupt != 0));
    }

    /// <summary>
    /// What a game never shows, against the sound control before the split: effects while music plays (both write in one tick, the
    /// effects first) and effects still held back when a command of the music driver comes. 4000 random steps of effects, stops, resets,
    /// pieces and ticks. Counter-checks (local): the player's music before its effects → red; the held commands not executed before
    /// the driver's → red.
    /// </summary>
    [GameDataFact]
    public void Random_commands_with_music_and_effects_at_once_sound_as_before_the_split()
    {
        static string? Name(ushort segment, ushort piece) => MusicSchedule.GamePieces[piece].File + ".CMF";
        var now = HostSound.ForDirectory(TestGameData.DosDir, Name);
        var old = HostSoundBeforeSplit.ForDirectory(TestGameData.DosDir, Name);
        now.Game.CountInterrupts();
        now.Game.Defer = old.Defer = true;
        List<OplWrite> heard = [], before = [];
        now.Written += heard.Add;
        old.Written += before.Add;
        void Both(params SoundCommand[] commands)
        {
            now.Execute(commands);
            old.Execute(commands);
        }
        void Stop()
        {
            Both(SoundCommand.Driver(SoundCommand.State));
            Assert.Equal(old.PlaybackState, now.PlaybackState);
            if (old.PlaybackState != 0) Both(SoundCommand.Driver(SoundCommand.Stop));
        }
        var random = new Random(476);
        long tick = 0, point = 0;
        int both = 0;
        Both(new SoundCommand(SoundCommandKind.EffectsReset),
            new SoundCommand(SoundCommandKind.TickCallback, Bx: SoundControl.EffectsSegment, Cx: SoundControl.EffectsTick));
        for (int step = 0; step < 4000; step++)
        {
            switch (random.Next(40))
            {
                case 0:
                    int piece = random.Next(3);
                    var p = MusicSchedule.GamePieces[piece];
                    Stop();
                    Both(SoundCommand.Driver(SoundCommand.Load, 0, (ushort)piece), SoundCommand.Driver(SoundCommand.Repeat, (ushort)(p.Repeat ? 1 : 0)),
                        SoundCommand.Driver(SoundCommand.FadeStep, (ushort)p.FadeStep), SoundCommand.Driver(SoundCommand.FadeIn),
                        SoundCommand.Driver(SoundCommand.Play));
                    break;
                case 1: if (random.Next(4) == 0) Stop(); break;
                case 2: Both(new SoundCommand(random.Next(2) == 0 ? SoundCommandKind.EffectsStop : SoundCommandKind.EffectsReset)); break;
                case < 9:
                    point += random.Next(1, 100);
                    now.EffectPoints.Enqueue(point);
                    old.EffectPoints.Enqueue(point);
                    Both(new SoundCommand(SoundCommandKind.Effect, Bx: (ushort)random.Next(1, 0x20)));
                    break;
            }
            long until = random.Next(3) == 0 ? long.MaxValue : point - random.Next(60);
            now.RunDeferred(until);
            old.RunDeferred(until);
            for (int n = random.Next(1, 8); n > 0; n--)
            {
                tick++;
                int first = heard.Count;
                bool music = now.Music!.TimerActive;
                now.Tick(tick, tick % 4 == 0);
                old.Tick(tick, tick % 4 == 0);
                Assert.True(old.LastInterrupt == now.Game.LastInterrupt, $"tick {tick}: {now.Game.LastInterrupt} instructions, before {old.LastInterrupt}");
                if (music && tick % 4 == 0 && heard.Count > first) both++;
            }
            Assert.True(heard.SequenceEqual(before), $"step {step}, tick {tick}: the OPL writes differ");
            heard.Clear();
            before.Clear();
        }
        output.WriteLine($"{tick} ticks, {both} with writes while music plays");
        Assert.True(both > 1000);
    }

    /// <summary>Everything <paramref name="root"/> holds, directly or through other objects (fields, elements, targets of delegates).</summary>
    private static HashSet<Type> Holds(object root)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var types = new HashSet<Type>();
        var open = new Stack<object>([root]);
        while (open.TryPop(out var o))
        {
            var type = o.GetType();
            if (type.IsPrimitive || o is string or Type or MemberInfo or Assembly or Module or Pointer || !seen.Add(o)) continue;
            types.Add(type);
            if (o is Array a)
            {
                if (type.GetElementType() is { IsPrimitive: false })
                    foreach (var x in a)
                        if (x is not null) open.Push(x);
                continue;
            }
            if (o is Delegate { Target: { } target }) open.Push(target);
            if (o is Delegate) continue;
            for (var t = type; t is not null; t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!f.FieldType.IsPointer && !f.FieldType.IsByRefLike && f.GetValue(o) is { } x) open.Push(x);
        }
        return types;
    }

    /// <summary>
    /// The game's side holds no music driver and nothing of the player, also not through what it was given (files, tables, queue);
    /// its effect machine keeps no writes. Counter-checks (local): a field with a driver in <see cref="GameSound"/> → red; the writes
    /// not cleared after a tick or after a command → red.
    /// </summary>
    [GameDataFact]
    public void The_games_side_holds_no_driver_and_no_writes()
    {
        var sound = HostSound.ForDirectory(TestGameData.DosDir, static (_, _) => "TRADMENU.CMF");
        var game = sound.Game;
        game.CountInterrupts();
        void Both(params SoundCommand[] commands)
        {
            sound.Execute(commands);
            Assert.Equal(0, game.HeldWrites);
        }
        Both(new SoundCommand(SoundCommandKind.EffectsReset));
        Both(new SoundCommand(SoundCommandKind.TickCallback, Bx: SoundControl.EffectsSegment, Cx: SoundControl.EffectsTick));
        Both(new SoundCommand(SoundCommandKind.Effect, Bx: 1));
        Both(SoundCommand.Driver(SoundCommand.Load), SoundCommand.Driver(SoundCommand.Repeat, 1), SoundCommand.Driver(SoundCommand.FadeStep, 0x7F),
            SoundCommand.Driver(SoundCommand.FadeIn), SoundCommand.Driver(SoundCommand.Play));
        int written = 0;
        sound.Written += _ => written++;
        for (long t = 1; t <= 100; t++)
        {
            sound.Tick(t, t % 4 == 0);
            Assert.Equal(0, game.HeldWrites);
        }
        Assert.True(written > 50, $"only {written} OPL writes heard");
        Assert.True(game.LastInterrupt > 1000, $"last interrupt {game.LastInterrupt}");

        var held = Holds(game);
        Assert.Contains(typeof(MusicSchedule), held); // the walk reaches the tables and the silent machine
        Assert.Contains(typeof(EffectMachine), held);
        Assert.DoesNotContain(typeof(FxMusicDriver), held);
        Assert.DoesNotContain(typeof(SoundPlayer), held);
        Assert.Contains(typeof(FxMusicDriver), Holds(sound.Player)); // counter-check of the walk itself
    }

    /// <summary>
    /// A missing module counts like a start without FXDRIVER.EXE: no int 64h vector, so the core starts no driver (DS:10A3 stays 0) and
    /// gives no music command; the effects play. Counter-check (local): the vector reported although a module is missing → red.
    /// </summary>
    [GameDataTheory]
    [InlineData("FXDRIVER.EXE")]
    [InlineData("TRADINTR.CMF")]
    [InlineData("TRADMENU.CMF")]
    [InlineData("TRAD_END.CMF")]
    public void Without_a_music_file_there_is_no_driver(string missing)
    {
        byte[]? Open(string name) => name == missing ? null : File.ReadAllBytes(TestGameData.Dos(name));
        var exe = File.ReadAllBytes(TestGameData.Dos("T.EXE"));
        var host = new HostSound(exe, Open("FXDRIVER.EXE"), Open, (_, _) => throw new InvalidOperationException("no piece to load"));
        host.Game.CountInterrupts();
        var state = ProgramSteps.InitialState(exe);
        state.Set(SoundControl.SoundDevice, (ushort)1);
        state.Set(SoundControl.SoundOn, (ushort)1);
        var sound = new ProgramSound(state, host);
        Assert.Equal(0u, host.DriverVector);
        Assert.Null(host.Music);
        Assert.Equal(0, sound.StartDriver());
        sound.Music(0, 0);
        Assert.Equal(0, sound.MusicState());
        Assert.Empty(sound.Commands);
        int writes = 0;
        host.Written += _ => writes++;
        sound.SelectEffects();
        sound.Effect(0, 1);
        sound.Flush();
        int reset = writes;
        for (long t = 1; t <= 100; t++) host.Tick(t, t % 4 == 0);
        Assert.True(writes > reset, "the effect is not heard");
        Assert.True(host.Game.LastInterrupt > GameSound.Handler);
    }

    /// <summary>
    /// The files are read once, when the sound is made: a piece starts, plays and is loaded again without another access.
    /// </summary>
    [GameDataFact]
    public void The_music_files_are_only_read_at_the_start()
    {
        var read = new List<string>();
        bool started = false;
        var sound = new HostSound(File.ReadAllBytes(TestGameData.Dos("T.EXE")), File.ReadAllBytes(TestGameData.Dos("FXDRIVER.EXE")), name =>
        {
            Assert.False(started, $"{name} opened after the start");
            read.Add(name);
            return File.ReadAllBytes(TestGameData.Dos(name));
        }, (_, piece) => MusicSchedule.GamePieces[piece].File + ".CMF");
        started = true;
        Assert.Equal(["TRADINTR.CMF", "TRADMENU.CMF", "TRAD_END.CMF"], read.Order(StringComparer.Ordinal));
        for (ushort piece = 0; piece < 3; piece++)
        {
            var p = MusicSchedule.GamePieces[piece];
            sound.Execute([SoundCommand.Driver(SoundCommand.Load, 0, piece), SoundCommand.Driver(SoundCommand.Repeat, (ushort)(p.Repeat ? 1 : 0)),
                SoundCommand.Driver(SoundCommand.FadeStep, (ushort)p.FadeStep), SoundCommand.Driver(SoundCommand.FadeIn),
                SoundCommand.Driver(SoundCommand.Play), SoundCommand.Driver(SoundCommand.State)]);
            Assert.Equal(1, sound.PlaybackState);
            Assert.True(sound.Music!.TimerActive);
            for (long t = 1; t <= 40; t++) sound.Tick(t, t % 4 == 0);
            sound.Execute([SoundCommand.Driver(SoundCommand.Stop), SoundCommand.Driver(SoundCommand.State)]);
            Assert.Equal(0, sound.PlaybackState);
        }
    }

    /// <summary>
    /// The queue carries the tick after which the command was executed and, for function 00h, the name read at that moment; a command
    /// held back (computing time) goes into it only when it is executed. The interrupts cannot be counted from the middle on.
    /// </summary>
    [GameDataFact]
    public void The_instructions_carry_the_tick_and_the_file_name()
    {
        var exe = File.ReadAllBytes(TestGameData.Dos("T.EXE"));
        var queue = new ConcurrentQueue<SoundInstruction>();
        string name = "TRADINTR.CMF";
        var game = new GameSound(EffectImage.FromExe(exe), MusicFiles.Read(File.ReadAllBytes(TestGameData.Dos("FXDRIVER.EXE")),
            n => File.ReadAllBytes(TestGameData.Dos(n))), (_, _) => name, queue);
        SoundCommand load = SoundCommand.Driver(SoundCommand.Load, 0x2C3B, 0x10AB), effect = new(SoundCommandKind.Effect, Bx: 7);
        game.Execute([load]);
        name = "TRADMENU.CMF"; // the data segment may change before the player gets to the instruction
        game.Tick(1, false);
        game.Defer = true;
        game.EffectPoints.Enqueue(100);
        game.Execute([effect]);
        Assert.Equal([new SoundInstruction(0, load, "TRADINTR.CMF")], queue);
        game.Tick(2, false);
        game.RunDeferred(99);
        Assert.Single(queue);
        game.RunDeferred(100);
        game.Tick(3, false);
        Assert.Equal([new SoundInstruction(0, load, "TRADINTR.CMF"), new SoundInstruction(2, effect, null)], queue);
        Assert.Throws<InvalidOperationException>(game.CountInterrupts);
        Assert.Equal(0, game.LastInterrupt);
    }

    private sealed class NoSaveFile : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;

        public bool SaveGame(Dgroup state) => false;

        public bool CalibrationFailed(int stick, int step) => false;
    }
}
