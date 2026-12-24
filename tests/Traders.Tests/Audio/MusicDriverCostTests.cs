using Traders.App.Sound;
using Xunit.Abstractions;

namespace Traders.Tests.Audio;

/// <summary>
/// The instructions of the music driver's timer tick CS:1262 (#429 A073, spur rechenzeit-kampf part 1): the resident FXDRIVER in
/// the RefEmu and <see cref="Traders.Audio.Music.FxMusicDriver"/> get the same calls and ticks (<see cref="MusicDriverHarness"/>);
/// for every tick the RefEmu's instructions are the port's <c>TickInstructions</c> plus the harness's stub (pushf, call far, retf
/// and the host's stop trap: 4), the old int 8 handler the driver calls first (the RefEmu's BIOS with int 1Ch:
/// <see cref="GameSound.PreviousHandler"/>) and, in the tick that ends a piece, the RefEmu's int 21h (trap, retf 2: 2). Expected
/// values come only from the emulated driver.
/// </summary>
public class MusicDriverCostTests(ITestOutputHelper output)
{
    private const long Stub = 4, RefEmuDos = 2;

    /// <summary>Ticks the harness while the port's timer is hooked (at most <paramref name="max"/>) and compares every tick's
    /// instructions; returns the ticks run. <paramref name="between"/> may issue calls before a tick (tick number).</summary>
    private int Ticks(MusicDriverHarness h, int max, string step, List<string> differ, Action<int>? between = null)
    {
        int t = 0;
        for (; t < max && h.Port.TimerActive; t++)
        {
            between?.Invoke(t);
            if (!h.Port.TimerActive) break;
            h.Tick();
            long expected = h.TickInstructions - Stub - GameSound.PreviousHandler - (h.Port.TickRestoredVector ? RefEmuDos : 0);
            if (expected != h.Port.TickInstructions && differ.Count < 20)
                differ.Add($"{step} tick {t}: original {expected}, port {h.Port.TickInstructions}");
            _ticks++;
            _sum += expected;
            _max = Math.Max(_max, expected);
            if (h.Port.TickRestoredVector) _ends++;
        }
        return t;
    }

    private long _ticks, _sum, _max, _ends;

    private void Report(List<string> differ)
    {
        output.WriteLine($"{_ticks} ticks, {_ends} of them ending the piece, mean {_sum / (double)Math.Max(1, _ticks):F0}, max {_max}");
        Assert.True(differ.Count == 0, string.Join("\n", differ));
    }

    /// <summary>
    /// The game's three pieces with the game's flags (TRADINTR to its end, TRADMENU over a repeat of the order, TRAD_END with the
    /// slow fade-in), a stop in the middle of a row and the switch to another piece, a fade-out to its end.
    /// Counter-check (local): one instruction more in the volume branch 3D59 (`I(19)` → `I(20)`) → red from tick 0 on.
    /// </summary>
    // [DIFFERENTIAL-FX] 3B82 – instructions of every timer tick (the game's pieces, fade in and out, end)
    // [DIFFERENTIAL-FX] 405C – instructions of the tick that ends the piece
    // [DIFFERENTIAL-FX] 40B4 – instructions of the fade
    [GameDataFact]
    public void Ticks_of_the_games_pieces_cost_the_instructions_of_the_driver()
    {
        var differ = new List<string>();
        var h = new MusicDriverHarness();
        h.Boot();
        h.Play("TRADINTR", 0);
        int intro = Ticks(h, 6000, "TRADINTR", differ);
        Assert.False(h.Port.TimerActive, "the intro does not end");
        output.WriteLine($"TRADINTR ends after {intro} ticks");

        h = new MusicDriverHarness();
        h.Boot();
        h.Play("TRADMENU", 2);
        Ticks(h, 4000, "TRADMENU", differ);
        h.Call(0x03);
        h.Play("TRAD_END", 3);
        Ticks(h, 2500, "TRAD_END", differ);
        h.Call(0x1B, 5);
        h.Call(0x19);
        int fade = Ticks(h, 100, "fade-out", differ);
        Assert.False(h.Port.TimerActive, "the fade-out does not end");
        output.WriteLine($"fade-out ends after {fade} ticks");
        Report(differ);
    }

    /// <summary>
    /// Random modules (instruments, notes, note-offs, volumes, bends both ways and beyond 3FFFh, tempo 1–3, melodic and
    /// percussion mode, orders with and without repeat) with fades in and out at random ticks: every tick's instructions as in
    /// the driver. Reaches the branches the game's pieces do not (drums 6–10, the bend's octave shifts, a voice past the count).
    /// Counter-check (local): one instruction more for the bass drum in NoteOn 2D12 (`I(5)` → `I(6)`) → red (R01 tick 1:
    /// original 11 162, port 11 166).
    /// </summary>
    // [DIFFERENTIAL-FX] 3BED – instructions of every channel step (random modules)
    // [DIFFERENTIAL-FX] 0FB4, 2B5D, 2C11, 2C97, 2CE8, 2D05, 2D12, 2D29, 2D4F, 2D93, 2DBC, 2DC9, 30D9, 3116, 34EB, 3540, 3599, 3B9F, 3BA6, 3BBA, 3BCB, 3BDE, 3C1C, 3C1F, 3C5A, 3CE9, 3D2E, 3DCF, 3E0A, 3E70, 3E7A, 3F9B, 4007, 401C, 4026, 403D, 4054, 4069, 4076, 409E, 40BE, 40E6, 40EE, 4146 – the counted blocks (random modules)
    // [DIFFERENTIAL-FX] 2B45, 2BFA, 2C79, 2CBB, 2D75, 2EFA, 3031, 307D, 3151, 3176, 31D8, 322B, 327E, 3326, 337E, 33C8, 34AD – instructions in the tick
    [GameDataFact]
    public void Ticks_of_random_modules_cost_the_instructions_of_the_driver()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"tr-musikkosten-{Environment.ProcessId}");
        Directory.CreateDirectory(dir);
        try
        {
            File.Copy(TestGameData.Dos("FXDRIVER.EXE"), Path.Combine(dir, "FXDRIVER.EXE"), true);
            var differ = new List<string>();
            for (int seed = 1; seed <= 24; seed++)
            {
                var rng = new Random(seed);
                string name = $"R{seed:D2}";
                File.WriteAllBytes(Path.Combine(dir, name + ".CMF"), Module(rng));
                var h = new MusicDriverHarness(dir);
                h.Boot();
                h.Play(name, rng.Next(4));
                int fadeAt = rng.Next(100, 900);
                int step = rng.Next(1, 9);
                bool fadeIn = rng.Next(2) == 0;
                Ticks(h, 1000, name, differ, t =>
                {
                    if (t != fadeAt) return;
                    h.Call(0x1B, (ushort)step);
                    h.Call(fadeIn ? (ushort)0x1A : (ushort)0x19);
                });
            }
            Report(differ);
            Assert.True(_ends >= 10, $"only {_ends} random pieces end");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>An "A.H." module: orders, patterns, tempo, percussion flag, instruments and pattern events.</summary>
    private static byte[] Module(Random rng)
    {
        var m = new List<byte>();
        void Word(int v) => m.AddRange([(byte)v, (byte)(v >> 8)]);
        m.AddRange("A.H."u8.ToArray());
        m.Add(0);
        int patterns = rng.Next(1, 6), length = rng.Next(2, 12);
        var orders = new byte[0xC6];
        for (int i = 0; i < 0xC6 / 2; i++) orders[2 * i] = i < length ? (byte)rng.Next(patterns) : (byte)0xFF;
        m.AddRange(orders);
        Word(patterns);
        Word(rng.Next(1, 4)); // tempo exponent
        Word(rng.Next(2)); // percussion mode
        int instruments = rng.Next(1, 8);
        Word(instruments);
        for (int i = 0; i < instruments * 0x45; i++) m.Add((byte)rng.Next(256));
        for (int p = 0; p < patterns; p++)
        {
            int events = rng.Next(20, 160), rows = rng.Next(8, 0x40);
            for (int e = 0; e < events; e++)
            {
                m.Add((byte)rng.Next(rows));
                m.Add((byte)rng.Next(0x0B));
                int kind = rng.Next(10);
                m.Add(kind == 0 ? (byte)4 : kind == 1 ? (byte)rng.Next(0x0C) : (byte)rng.Next(0x0C, 0x80));
                m.Add((byte)rng.Next(instruments + 1));
                m.Add((byte)rng.Next(0x80));
                m.Add(rng.Next(4) switch { 0 => (byte)0x20, 1 => (byte)rng.Next(0x40, 0x100), _ => (byte)rng.Next(0x40) });
            }
            m.Add(0xFF);
        }
        return m.ToArray();
    }
}
