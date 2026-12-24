using System.Diagnostics;
using Traders.Assets;
using Traders.Audio.Music;
using Traders.Core.Sound;
using Traders.Core.State;
using Xunit.Abstractions;

namespace Traders.Tests.Audio;

/// <summary>
/// The music tables for the game's thread (#475, spur umbau/audiothread part 1): <see cref="MusicSchedule"/> gets the same int
/// 64h calls and timer calls as <see cref="FxMusicDriver"/> and must give the same playback state, timer hook, instructions and end
/// of the piece, tick by tick. The expected values are the driver's, which <see cref="MusicDriverCostTests"/> and
/// <see cref="MusicDriverDifferentialTests"/> compare with the original in the RefEmu.
/// </summary>
public class MusicScheduleTests(ITestOutputHelper output)
{
    private static FxDriverImage Image() => FxDriverImage.Load(TestGameData.Dos("FXDRIVER.EXE"));

    private static byte[]? Open(string name) =>
        File.Exists(Path.Combine(TestGameData.DosDir, name)) ? File.ReadAllBytes(Path.Combine(TestGameData.DosDir, name)) : null;

    /// <summary>Driver and schedule side by side, called by the core's own sound control (218B:0002, 0094, 0153).</summary>
    private sealed class Pair : IMusicDriverState
    {
        private readonly FxMusicDriver _driver = new(Image(), Open);
        private readonly MusicSchedule _schedule;
        private readonly SoundControl _control;
        private readonly Dgroup _state = new(new byte[0x10000]);
        private static readonly string[] Names = ["TRADINTR", "TRADMENU", "TRAD_END"];
        private int _done;

        public readonly List<string> Differ = [];
        public long Ticks { get; private set; }
        public int Ends { get; private set; }

        public Pair(MusicSchedule schedule)
        {
            _schedule = schedule;
            _driver.Install();
            _control = new SoundControl(this);
            _state.Set(SoundControl.SoundDevice, (ushort)1);
            _state.Set(SoundControl.SoundOn, (ushort)1);
            _state.Set(SoundControl.CurrentPiece, (ushort)0xFFFF);
            for (int i = 0; i < 3; i++) _state.Set((ushort)(SoundControl.PieceNames + 4 * i), (ushort)i);
            _control.Start(_state, 1, _ => 0xB000_0000);
            Run();
        }

        public bool Playing => _driver.TimerActive;

        public byte PlaybackState
        {
            get
            {
                Run();
                return _schedule.PlaybackState;
            }
        }

        /// <summary>218B:0094 – piece and flags (bit 0: slow fade-in, bit 1: repeat).</summary>
        public void Play(int piece, int flags)
        {
            _control.PlayMusic(_state, (ushort)piece, (ushort)flags);
            Run();
        }

        public void Stop()
        {
            _control.StopMusic(_state);
            Run();
        }

        private void Run()
        {
            for (; _done < _control.Commands.Count; _done++)
            {
                var c = _control.Commands[_done];
                string? name = c.Function == SoundCommand.Load ? Names[c.Cx] : null;
                var r = _driver.Call(c.Function, c.Bx, c.Cx, c.Dx, name);
                _schedule.Call(c.Function, c.Bx, name);
                if (c.Function == SoundCommand.State) Compare(r.Bx, _schedule.PlaybackState, $"state after {c}");
            }
        }

        private void Compare(object driver, object schedule, string what)
        {
            if (!driver.Equals(schedule) && !(driver is ushort a && schedule is byte b && a == b) && Differ.Count < 20)
                Differ.Add($"tick {Ticks}: {what}: driver {driver}, table {schedule}");
        }

        public void Tick(string what)
        {
            _driver.Tick(Ticks);
            _schedule.Tick();
            Compare(_driver.TickInstructions, _schedule.TickInstructions, what + " instructions");
            Compare(_driver.TickRestoredVector, _schedule.TickRestoredVector, what + " vector");
            Compare(_driver.TimerActive, _schedule.TimerActive, what + " timer");
            Compare((ushort)(_driver.DataByte(0x50) | _driver.DataByte(0x51) << 8), _schedule.PlaybackState, what + " state");
            if (_driver.TickRestoredVector) Ends++;
            Ticks++;
        }
    }

    private static MusicSchedule Schedule(bool everyFlag = false) => MusicSchedule.Record(Image(), Open, everyFlag
        ? from file in new[] { "TRADINTR", "TRADMENU", "TRAD_END" }
          from flags in Enumerable.Range(0, 4)
          select new MusicSchedule.Piece(file, (flags & 2) != 0, (flags & 1) != 0 ? 3 : 0x7F)
        : MusicSchedule.GamePieces);

    /// <summary>
    /// Every piece with every flag from the boot state: with repeat over two and a half loops, without to its end. Prints length
    /// and recording time of the tables. Counter-check (local): the loop one tick shorter in <c>MusicTimetable.Index</c> → red.
    /// </summary>
    [GameDataFact]
    public void Every_piece_and_flag_gives_the_ticks_of_the_driver()
    {
        var watch = Stopwatch.StartNew();
        var game = Schedule();
        output.WriteLine($"game's tables: {watch.ElapsedMilliseconds} ms (first run)");
        watch.Restart();
        Schedule();
        output.WriteLine($"game's tables: {watch.ElapsedMilliseconds} ms (second run)");
        foreach (var ((piece, sub), t) in game.Tables)
            output.WriteLine($"{piece} sub-tick {sub}: {t.Length} ticks, loop from {t.LoopStart}, " +
                $"left-over notes used in {string.Join(' ', t.Remainders.Select(r => $"t{r.Tick}/v{r.Voice}"))}");
        var schedule = Schedule(everyFlag: true);
        for (int piece = 0; piece < 3; piece++)
            for (int flags = 0; flags < 4; flags++)
            {
                var h = new Pair(schedule);
                h.Play(piece, flags);
                int max = (flags & 2) != 0 ? 10_000 : 20_000;
                while (h.Playing && h.Ticks < max) h.Tick($"piece {piece} flags {flags}");
                Assert.Equal((flags & 2) == 0 ? 1 : 0, h.Ends);
                h.Stop();
                Assert.True(h.Differ.Count == 0, string.Join("\n", h.Differ));
            }
    }

    /// <summary>
    /// The driver takes over sub-tick and notes from the piece before: 1500 starts one after the other with the game's calls,
    /// stopped after a random number of ticks (most early, where the notes left over still count; some past the end of the piece).
    /// Counter-checks (local): the sub-tick of the start always 0 → red; the left-over notes ignored → red.
    /// </summary>
    [GameDataFact]
    public void Stops_and_changes_in_the_middle_of_a_piece_give_the_ticks_of_the_driver()
    {
        var h = new Pair(Schedule());
        var random = new Random(475);
        (int Piece, int Flags)[] calls = [(0, 0), (1, 2), (2, 3)];
        for (int i = 0; i < 1500; i++)
        {
            var (piece, flags) = calls[random.Next(3)];
            h.Play(piece, flags);
            int ticks = random.Next(12) switch { 0 => random.Next(8000), < 5 => random.Next(600), _ => random.Next(12) };
            for (int t = 0; t < ticks && h.Playing; t++) h.Tick($"start {i} piece {piece} t{t}");
            if (random.Next(2) == 0) h.Stop(); // else the next start stops it
        }
        output.WriteLine($"{h.Ticks} ticks, {h.Ends} ends");
        Assert.True(h.Differ.Count == 0, string.Join("\n", h.Differ));
        Assert.True(h.Ends > 5);
    }

    /// <summary>Calls the tables do not know are refused instead of answered wrongly.</summary>
    [GameDataFact]
    public void Calls_the_game_does_not_make_are_refused()
    {
        var s = Schedule();
        s.Call(0x06);
        s.Call(0x05);
        Assert.Throws<InvalidOperationException>(() => s.Call(0x01)); // nothing loaded
        s.Call(0x00, fileName: "TRADMENU.CMF");
        s.Call(0x18, 1);
        s.Call(0x1B, 0x7F);
        Assert.Throws<InvalidOperationException>(() => s.Call(0x01)); // no fade-in
        s.Call(0x1A);
        s.Call(0x01);
        Assert.Throws<InvalidOperationException>(() => s.Call(0x19)); // fade out while it plays
        s.Call(0x03);
        Assert.False(s.TimerActive);
    }
}
