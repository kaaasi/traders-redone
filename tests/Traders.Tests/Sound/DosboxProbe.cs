using System.Globalization;
using System.Security.Cryptography;
using Traders.App;
using Traders.App.Rendering;
using Traders.App.Sound;
using Traders.App.Timing;
using Traders.Core;
using Traders.Core.Menus;
using Traders.Core.Phases;
using Traders.Core.Sound;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.RefEmu.Hardware;
using Traders.RefEmu.Machine;

namespace Traders.Tests.Sound;

/// <summary>
/// LOCAL PROBE of lane dosbox-vergleich (not committed): replays the key sequences of the DOSBox recordings
/// (tools/dosbox/folgen) on the RefEmu (FXDRIVER resident) and on the port (ProgramHost as HostGame drives it) and writes
/// the OPL writes, sound events and frame changes. Times of the sequences are DOSBox times since START; they are mapped
/// to the run by the music marker (first key-on): t_run = t_dosbox − MarkerDosbox + marker of the run.
/// </summary>
public static class DosboxProbe
{
    public const double MarkerDosbox = 2.05;

    public abstract record Act(double At);
    public sealed record Key(double At, byte Code, double Hold) : Act(At);
    public sealed record Press(double At, byte Code) : Act(At);
    public sealed record Release(double At, byte Code) : Act(At);
    /// <summary>Waits from At on until all pixels have the colours (tolerance 24); then the following acts are relative to it.</summary>
    public sealed record WaitColour(double At, (int X, int Y, int Rgb)[] Pixels, double Max) : Act(At);
    /// <summary>Following acts relative to the last colour match: offset seconds.</summary>
    public sealed record Then(double After, Act Inner) : Act(0);
    public sealed record End(double At) : Act(At);

    private static readonly (int, int, int)[] Balance = [(5, 5, 0xb26130), (100, 100, 0x000000), (300, 100, 0xd3a261), (20, 180, 0xd3a261)];
    private static readonly (int, int, int)[] EndPicture = [(5, 5, 0xb23000), (10, 100, 0xf3a200)];

    public static Act[] Scenario(string name) => name switch
    {
        "h2-menue" => [new Key(30.000, MenuKeys.Enter, 0.102), new WaitColour(120, Balance, 200),
            new Then(0, new Press(0, 0x0E)), new Then(1.501, new Release(0, 0x0E)), new Then(63.871, new End(0))],
        "h2-h6-partie" => [new Key(30.000, MenuKeys.Enter, 0.102), new WaitColour(120, Balance, 200),
            new Then(0, new Press(0, MenuKeys.F10)), new WaitColour(0, EndPicture, 300), new Then(0, new Release(0, MenuKeys.F10)),
            new Then(150.001, new Key(0, MenuKeys.Enter, 0.102)), new Then(153.607, new End(0))],
        "h7-ton-aus" => [new Key(32.000, MenuKeys.F7, 0.102), new Key(34.765, MenuKeys.S, 0.101), new Key(36.029, MenuKeys.Enter, 0.101),
            new Key(38.793, MenuKeys.Enter, 0.102), new WaitColour(130, Balance, 200), new Then(3.205, new End(0))],
        "woche0" => [new Key(30.000, MenuKeys.Enter, 0.102), new End(600)],
        "a059-bildtakt" => [new Key(30.000, MenuKeys.Enter, 0.102), new End(135.204)],
        "roboter" => [.. (Environment.GetEnvironmentVariable("DOSBOX_PROBE_KEYS") ?? "30:3F,33:3B,35:3B,37:3B,39:3B,41:41,43:44,45:1C,48:1C").Split(',')
                .Select(k => (Act)new Key(double.Parse(k.Split(':')[0], CultureInfo.InvariantCulture), byte.Parse(k.Split(':')[1], NumberStyles.HexNumber), 0.102)),
            new End(double.Parse(Environment.GetEnvironmentVariable("DOSBOX_PROBE_LANG") ?? "1500", CultureInfo.InvariantCulture))],
        // computing time (#429): weeks 0 to 2 of the default game with four computers
        "wochen" => [new Key(30.000, MenuKeys.Enter, 0.102), new End(700)],
        // and with ROBOT BATTLE (level 3 over F6, F1, RETURN twice as "roboter" in §7 of DOSBOX-VERGLEICH.md): weeks 0 to 3
        "roboterkauf" => [new Key(30, MenuKeys.F6, 0.102), new Key(33, MenuKeys.F1, 0.102), new Key(36, MenuKeys.Enter, 0.102),
            new Key(39, MenuKeys.Enter, 0.102), new End(900)],
        // the same game longer (2500 s): the robot phase with a battle in weeks 1 to 9 ("roboter" of §7, #429 A066)
        "roboterwochen" => [new Key(30, MenuKeys.F6, 0.102), new Key(33, MenuKeys.F1, 0.102), new Key(36, MenuKeys.Enter, 0.102),
            new Key(39, MenuKeys.Enter, 0.102), new End(2500)],
        "lang" => [new Key(30.000, MenuKeys.Enter, 0.102), new End(double.Parse(Environment.GetEnvironmentVariable("DOSBOX_PROBE_LANG") ?? "1500", CultureInfo.InvariantCulture))],
        _ => throw new ArgumentException(name),
    };

    public sealed class Output(string dir, string name)
    {
        public readonly List<(double T, byte Reg, byte Val)> Opl = [];
        public readonly List<(double T, string What)> Events = [];
        public readonly List<(long Frame, double T, int Rows, int First, int Last, string Label, string Hash)> Changes = [];
        public string Label = "start";

        /// <summary>Called for every picture change with its frame, the pixels (palette indices) and the colour registers shown.</summary>
        public Action<long, byte[], byte[]>? PictureChanged;
        public double Marker = double.NaN;
        public int Clock;
        public int Passes;
        public readonly Dictionary<int, int> PassesAtKey = [];
        public long FrameAtMarker;

        public void Save()
        {
            Directory.CreateDirectory(dir);
            var ci = CultureInfo.InvariantCulture;
            using (var o = File.CreateText(Path.Combine(dir, name + "-opl.txt")))
            {
                o.WriteLine($"# {name}: OPL writes, seconds since the run's start, register, value; marker {Marker.ToString("F5", ci)}");
                foreach (var (t, r, v) in Opl) o.WriteLine($"{t.ToString("F5", ci)} {r:X2} {v:X2}");
            }
            using (var e = File.CreateText(Path.Combine(dir, name + "-events.txt")))
            {
                e.WriteLine($"# {name}: seconds since the run's start; marker {Marker.ToString("F5", ci)} (frame {FrameAtMarker})");
                foreach (var (t, w) in Events.OrderBy(x => x.T)) e.WriteLine($"{t.ToString("F4", ci)} {w}");
            }
            using var c = File.CreateText(Path.Combine(dir, name + "-bildwechsel.csv"));
            c.WriteLine("bild,zeit_s,abstand_bilder,geaenderte_zeilen,erste_zeile,letzte_zeile,abschnitt,bild_hash");
            long last = 0;
            foreach (var (f, t, rows, first, lastRow, label, hash) in Changes)
            {
                c.WriteLine($"{f},{t.ToString("F4", ci)},{f - last},{rows},{first},{lastRow},{label},{hash}");
                last = f;
            }
        }
    }

    private static bool Matches(Func<int, int, int> rgb, (int X, int Y, int Rgb)[] px) => px.All(p =>
    {
        int a = rgb(p.X, p.Y);
        return Math.Abs((a >> 16 & 255) - (p.Rgb >> 16 & 255)) <= 24 && Math.Abs((a >> 8 & 255) - (p.Rgb >> 8 & 255)) <= 24 &&
               Math.Abs((a & 255) - (p.Rgb & 255)) <= 24;
    });

    /// <summary>Runs the acts; <paramref name="step"/> advances one frame with the held keys and returns the run's time.</summary>
    private static void Drive(Act[] acts, Output o, Func<HashSet<byte>, double> step, Func<Func<int, int, int>> picture,
        Func<bool> ended, Dictionary<int, int>? gates = null)
    {
        try { DriveInner(acts, o, step, picture, ended, gates); }
        catch (InvalidOperationException e) { o.Events.Add((9999, "ABORT " + e.Message)); }
    }

    private static void DriveInner(Act[] acts, Output o, Func<HashSet<byte>, double> step, Func<Func<int, int, int>> picture,
        Func<bool> ended, Dictionary<int, int>? gates)
    {
        var held = new HashSet<byte>();
        var pending = new List<(double T, Action A)>();
        double now = 0, anchor = double.NaN, shift = 0, delay = 0;
        (double Now, double At) lastGated = (double.NaN, 0);
        int lastGate = -1;
        bool done = false;
        // until the music marker
        while (double.IsNaN(o.Marker) && now < 30) now = step(held);
        if (double.IsNaN(o.Marker)) throw new InvalidOperationException("no music marker");
        shift = o.Marker - MarkerDosbox;
        o.Events.Add((now, $"marker {o.Marker:F4}, shift {shift:F4}"));
        int i = 0;
        while (!done && !ended())
        {
            // schedule acts that need no condition
            while (i < acts.Length)
            {
                var act = acts[i];
                if (act is WaitColour w)
                {
                    double from = (w.At == 0 && !double.IsNaN(anchor) ? anchor : w.At + shift);
                    if (now < from) break;
                    var pic = picture();
                    if (Matches(pic, w.Pixels)) { anchor = now; o.Events.Add((now, $"colour reached ({i})")); i++; continue; }
                    if (now > from + w.Max) throw new InvalidOperationException($"colour {i} not reached");
                    break;
                }
                double at = act is Then th ? anchor + th.After : act.At + shift;
                var inner = act is Then t2 ? t2.Inner : act;
                int idx = i;
                if (act is not Then) at += delay;
                if (gates is not null && gates.TryGetValue(i, out int gate))
                {
                    double earliest = double.IsNaN(lastGated.Now) ? 0
                        : lastGated.Now + (gate == lastGate ? act.At - lastGated.At : 0.2);
                    if (now < earliest || (o.Passes < gate && now < at + 10)) break;
                    if (o.Passes < gate) o.Events.Add((now, $"gate {gate} not reached, passes {o.Passes}"));
                    lastGated = (now, act.At);
                    lastGate = gate;
                    delay += now - at;
                    at = now;
                }
                switch (inner)
                {
                    case Key k:
                        pending.Add((at, () => { held.Add(k.Code); o.PassesAtKey[idx] = o.Passes; o.Events.Add((now, $"key {k.Code:X2} down ({idx}) passes {o.Passes}")); }));
                        pending.Add((at + k.Hold, () => { held.Remove(k.Code); o.Events.Add((now, $"key {k.Code:X2} up")); }));
                        break;
                    case Press p: pending.Add((at, () => { held.Add(p.Code); o.Events.Add((now, $"key {p.Code:X2} down ({idx})")); })); break;
                    case Release r: pending.Add((at, () => { held.Remove(r.Code); o.Events.Add((now, $"key {r.Code:X2} up ({idx})")); })); break;
                    case End: pending.Add((at, () => { done = true; o.Events.Add((now, "end")); })); break;
                }
                i++;
            }
            foreach (var p in pending.Where(p => p.T <= now).ToList()) { p.A(); pending.Remove(p); }
            if (done) break;
            now = step(held);
            if (now > 5000) throw new InvalidOperationException("time out");
        }
    }

    private static (int Rows, int First, int Last) Diff(byte[] a, byte[] b, int width)
    {
        int rows = 0, first = -1, last = -1;
        for (int y = 0; y < a.Length / width; y++)
            if (!a.AsSpan(y * width, width).SequenceEqual(b.AsSpan(y * width, width)))
            {
                rows++;
                if (first < 0) first = y;
                last = y;
            }
        return (rows, first, last);
    }

    /// <summary>The original in the RefEmu with the resident FXDRIVER (code request answered by OriginalProgram.Start).</summary>
    public static Output RefEmu(string dosDir, string outDir, string name, Action<OriginalProgram, Output>? hooks = null)
    {
        var o = new Output(outDir, "refemu-" + name);
        var p = OriginalProgram.Start(dosDir, runFxDriver: true);
        var m = p.Machine;
        hooks?.Invoke(p, o);
        var trace = new OplTrace(m);
        ushort entry = m.Mem.Read16(0, 0x64 * 4), driver = m.Mem.Read16(0, 0x64 * 4 + 2);
        m.AddCodeHook(driver, entry, mm =>
        {
            var c = mm.Cpu;
            if (c.Ax is 0x10 or 0x12) return;
            string file = c.Ax == SoundCommand.Load ? " " + mm.Mem.ReadAsciiz(c.Bx, c.Cx) : "";
            o.Events.Add((mm.Seconds, $"int64 fn {c.Ax:X2} bx {c.Bx:X4}{file}"));
        });
        static ushort Arg(PcMachine mm, int i) => mm.Mem.Read16(mm.Cpu.Ss, (ushort)(mm.Cpu.Sp + 4 + 2 * i));
        m.AddCodeHook(p.Segment(0x218B), 0x0094, mm => o.Events.Add((mm.Seconds, $"music {Arg(mm, 0)} {Arg(mm, 1)}")));
        m.AddCodeHook(p.Segment(0x218B), 0x0153, mm => o.Events.Add((mm.Seconds, "music stop")));
        m.AddCodeHook(p.Segment(0x21A7), 0x0054, mm => o.Events.Add((mm.Seconds, $"effect {Arg(mm, 0):X2} {Arg(mm, 1):X2}")));
        m.AddCodeHook(p.Segment(0x192D), 0x0007, mm => o.Events.Add((mm.Seconds, "main menu")));
        m.AddCodeHook(p.Segment(0x0825), 0x000A, mm => o.Events.Add((mm.Seconds, $"balance {Arg(mm, 0)} week {mm.Mem.Read16(p.Dgroup, DgroupLayout.Week)}")));
        m.AddCodeHook(p.Segment(0x21FD), 0x01CE, mm => { if (o.Clock == 0) { o.Clock = (int)(mm.Cpu.Ax | (uint)mm.Cpu.Dx << 16); o.Events.Add((mm.Seconds, $"clock {o.Clock:X8}")); } });
        foreach (ushort site in new ushort[] { 0x0345, 0x0571, 0x1AAD }) m.AddCodeHook(p.Segment(0x192D), site, _ => o.Passes++);
        m.AddCodeHook(p.Segment(0x20B3), 0x0005, mm => o.Events.Add((mm.Seconds, "end check")));
        foreach (var st in WeekLoop.Steps)
        {
            int n = st.Number;
            m.AddCodeHook(p.Segment(0x1777), (ushort)st.Site, mm => { if (n == 1) o.Events.Add((mm.Seconds, $"options 411A={mm.Mem.Read8(p.Dgroup, 0x411A)} 0900={mm.Mem.Read16(p.Dgroup, 0x0900)} 08EC={mm.Mem.Read8(p.Dgroup, 0x08EC)} 08EA={mm.Mem.Read16(p.Dgroup, 0x08EA)}")); o.Label = $"w{mm.Mem.Read16(p.Dgroup, DgroupLayout.Week)}c{n}"; o.Events.Add((mm.Seconds, "label " + o.Label)); });
        }
        m.AddCodeHook(p.Segment(0x20B3), 0x008E, mm => { o.Label = "ende"; o.Events.Add((mm.Seconds, "label ende")); });
        m.AddCodeHook(p.Segment(0x192D), 0x0007, mm => { o.Label = "menu"; });
        foreach (ushort mo in new ushort[] { 0x040E, 0x0A05, 0x0376, 0x05DD })
            m.AddCodeHook(p.Segment(0x192D), mo, mm => o.Events.Add((mm.Seconds, $"menu fn {mo:X4} 08EA={mm.Mem.Read16(p.Dgroup, 0x08EA)} 411A={mm.Mem.Read8(p.Dgroup, 0x411A)}")));
        m.AddCodeHook(p.Segment(0x0EDE), 0x0009, mm => { o.Label += "k"; o.Events.Add((mm.Seconds, "combat " + o.Label)); });
        m.AddCodeHook(p.Segment(0x1777), 0x018C, mm => o.Events.Add((mm.Seconds, "teardown 018C")));
        int seen = 0;
        byte[]? prev = null;
        var held = new HashSet<byte>();
        long frame = m.FrameNumber;
        double Step(HashSet<byte> want)
        {
            foreach (var k in want.Except(held).ToList()) { m.ScheduleScancode(m.Seconds, k); held.Add(k); }
            foreach (var k in held.Except(want).ToList()) { m.ScheduleScancode(m.Seconds, (byte)(k | 0x80)); held.Remove(k); }
            long next = frame + 1;
            m.RunFor(1.0, mm => mm.FrameNumber >= next || mm.Exited);
            frame = m.FrameNumber;
            var w = trace.Writes;
            for (; seen < w.Count; seen++)
            {
                o.Opl.Add((w[seen].Seconds, w[seen].Register, w[seen].Value));
                if (double.IsNaN(o.Marker) && w[seen].Register is >= 0xB0 and <= 0xB8 && (w[seen].Value & 0x20) != 0)
                {
                    o.Marker = w[seen].Seconds;
                    o.FrameAtMarker = frame;
                }
            }
            var (wd, h, px) = m.Vga.RenderFrame();
            var dac = m.Vga.Dac;
            var pic = new byte[px.Length + 768];
            px.CopyTo(pic, 0);
            dac.CopyTo(pic, px.Length);
            // palette changes count as changes (bildwechsel.py compares RGB): compare rendered RGB rows
            var rgbRows = Rgb(px, dac, wd);
            // a picture of another size is the machine caught between two writes to the VGA's mode registers (roboterwochen, frame
            // 47930 after a load: 640 × 200 for one frame); the next one is compared with the last of its own size, or its change
            // would be lost (#489)
            if (prev is not null && prev.Length != rgbRows.Length && prev.Length == ScreenBytes) return m.Seconds;
            if (prev is not null && prev.Length == rgbRows.Length && !prev.AsSpan().SequenceEqual(rgbRows))
            {
                var (rows, first, last) = Diff(prev, rgbRows, wd * 3);
                o.Changes.Add((frame, m.Seconds, rows, first, last, o.Label, Hash6(rgbRows)));
                o.PictureChanged?.Invoke(frame, px, dac);
            }
            prev = rgbRows;
            _last = (wd, px, (byte[])dac.Clone());
            return m.Seconds;
        }
        Drive(Scenario(name), o, Step, () =>
        {
            var (wd, px, dac) = _last;
            return (x, y) =>
            {
                int c = px[y * wd + x];
                return Palette6(dac[3 * c]) << 16 | Palette6(dac[3 * c + 1]) << 8 | Palette6(dac[3 * c + 2]);
            };
        }, () => m.Exited);
        if (m.Exited) o.Events.Add((m.Seconds, $"program exit {m.ExitCode}"));
        return o;
    }

    private static (int W, byte[] Px, byte[] Dac) _last;

    /// <summary>Bytes of a picture of the game (320 × 200, three components a pixel).</summary>
    private const int ScreenBytes = 320 * 200 * 3;

    private static string Hash6(byte[] rgb6) => Convert.ToHexString(SHA1.HashData(rgb6))[..12];

    private static int Palette6(byte v) => (v & 0x3F) << 2 | (v & 0x3F) >> 4;

    private static byte[] Rgb(byte[] px, byte[] dac, int width)
    {
        var rgb = new byte[px.Length * 3];
        for (int i = 0; i < px.Length; i++)
        {
            rgb[3 * i] = (byte)(dac[3 * px[i]] & 0x3F);
            rgb[3 * i + 1] = (byte)(dac[3 * px[i] + 1] & 0x3F);
            rgb[3 * i + 2] = (byte)(dac[3 * px[i] + 2] & 0x3F);
        }
        return rgb;
    }

    /// <summary>The port as HostGame runs it (robot phase in the core, back to the menu after the end), 70 Hz updates.</summary>
    public static Output Port(string dosDir, string outDir, string name, int clockValue = 0x1234, Dictionary<int, int>? gates = null,
        Action<ProgramHost, Output>? hooks = null)
    {
        var o = new Output(outDir, "port-" + name);
        o.Clock = clockValue;
        var host = HostArguments.Parse([]).CreateProgram(dosDir, new RecordedClock([clockValue]), new NoSaveFile());
        hooks?.Invoke(host, o);
        var sound = (HostSound)host.SoundHost;
        var clock = new HostClock();
        var timer = new TimerTicks();
        long tick = 0;
        double now = 0;
        sound.Written += w =>
        {
            double t = w.Tick / HostClock.TimerHz;
            o.Opl.Add((t, (byte)w.Register, (byte)w.Value));
            if (double.IsNaN(o.Marker) && w.Register is >= 0xB0 and <= 0xB8 && (w.Value & 0x20) != 0)
            {
                o.Marker = t;
                o.FrameAtMarker = clock.Frames;
            }
        };
        int commands = 0;
        byte[]? prev = null;
        var px = new uint[FramePresenter.Width * FramePresenter.Height];
        int week = -1;
        string? status = null;
        double Step(HashSet<byte> held)
        {
            var (ticks, frames) = clock.Advance(TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 70));
            now = clock.Clocks / (double)HostClock.PitHz;
            if (!host.TicksSound) for (int i = 0; i < ticks; i++) sound.Tick(++tick, timer.Tick());
            if (frames > 0) host.Frame(HostGame.TargetFrame(clock), held);
            for (; commands < sound.Executed.Count; commands++)
            {
                var c = sound.Executed[commands];
                if (c is { Kind: SoundCommandKind.Driver, Function: 0x10 or 0x12 }) continue;
                o.Events.Add((now, $"tick {tick} {c}"));
            }
            o.Passes = host.Menu.Menu?.RandomCalls.Count(c => c.Argument == 1) ?? 0;
            int wk = host.Core.U16(DgroupLayout.Week);
            if (wk != week) { week = wk; o.Events.Add((now, $"week {wk}")); }
            o.Label = host.Machine.WeekMachine is { } wm ? $"w{wm.Week}c{wm.NextStep}" : $"p{host.Machine.NextStep}";
            string st = $"{host.Machine.Status} step {host.Machine.NextStep} {o.Label}";
            if (st != status) { status = st; o.Events.Add((now, st)); }
            FramePresenter.Present(host.ShownVram, host.ShownDisplayStart, host.ShownDac, px);
            var rgb = new byte[px.Length * 3];
            for (int i = 0; i < px.Length; i++) { rgb[3 * i] = (byte)px[i]; rgb[3 * i + 1] = (byte)(px[i] >> 8); rgb[3 * i + 2] = (byte)(px[i] >> 16); }
            if (prev is not null && !prev.AsSpan().SequenceEqual(rgb))
            {
                var (rows, first, last) = Diff(prev, rgb, FramePresenter.Width * 3);
                var dacR = host.ShownDac;
                var rgb6 = new byte[px.Length * 3];
                var indices = new byte[px.Length];
                for (int y = 0; y < FramePresenter.Height; y++)
                    for (int x = 0; x < FramePresenter.Width; x++)
                    {
                        int ci6 = host.ShownVram.Pixel(host.ShownDisplayStart, x, y), j = 3 * (y * FramePresenter.Width + x);
                        indices[j / 3] = (byte)ci6;
                        rgb6[j] = (byte)(dacR[3 * ci6] & 0x3F); rgb6[j + 1] = (byte)(dacR[3 * ci6 + 1] & 0x3F); rgb6[j + 2] = (byte)(dacR[3 * ci6 + 2] & 0x3F);
                    }
                o.Changes.Add((clock.Frames - 1, now, rows, first, last, o.Label, Hash6(rgb6)));
                o.PictureChanged?.Invoke(clock.Frames - 1, indices, dacR);
            }
            prev = rgb;
            return now;
        }
        Drive(Scenario(name), o, Step, () => (x, y) =>
        {
            uint c = px[y * FramePresenter.Width + x];
            return (int)((c & 255) << 16 | (c >> 8 & 255) << 8 | (c >> 16 & 255));
        }, () => host.Machine.Status == ProgramStatus.Ended || (name == "woche0" && (host.GameOver || week >= 1)), gates);
        if (name == "woche0")
            o.Events.Add((now, $"RESULT clock {clockValue:X8} gameover {host.GameOver} week {week} wealth " +
                string.Join(" ", Enumerable.Range(0, 4).Select(i => (int)host.Core.U32(0x2F06 + 4 * i)))));
        o.Events.Add((now, $"status {host.Machine.Status}"));
        return o;
    }

    private sealed class NoSaveFile : IMenuHost
    {
        public bool LoadGame(Dgroup state) => false;

        public bool SaveGame(Dgroup state) => false;

        public bool CalibrationFailed(int stick, int step) => false;
    }
}

public sealed class DosboxProbeFactAttribute : TheoryAttribute
{
    public DosboxProbeFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOSBOX_PROBE_OUT"))) Skip = "DOSBOX_PROBE_OUT not set";
        else Skip = TestGameData.SkipReason;
    }
}

public class DosboxProbeRuns
{
    private static string Out => Environment.GetEnvironmentVariable("DOSBOX_PROBE_OUT")!;

    /// <summary>RefEmu first; the port then gets the RefEmu's clock value and presses the menu keys after as many menu passes.</summary>
    [DosboxProbeFact]
    [InlineData("h2-menue")]
    [InlineData("h2-h6-partie")]
    [InlineData("h7-ton-aus")]
    [InlineData("a059-bildtakt")]
    [InlineData("lang")]
    [InlineData("roboter")]
    public void Both(string name)
    {
        if (Environment.GetEnvironmentVariable("DOSBOX_PROBE_ONLY") is { Length: > 0 } only && !only.Split(',').Contains(name)) return;
        var r = DosboxProbe.RefEmu(TestGameData.DosDir, Out, name);
        r.Save();
        var gates = r.PassesAtKey.Where(k => DosboxProbe.Scenario(name)[k.Key] is DosboxProbe.Key).ToDictionary();
        DosboxProbe.Port(TestGameData.DosDir, Out, name, r.Clock, gates).Save();
    }
}

public class DosboxProbeLibrary
{
    /// <summary>Week 0 of many partien (DOSBOX_PROBE_WEEK0 = count): does the end check end a partie in week 0?</summary>
    [DosboxProbeFact]
    [InlineData("woche0")]
    public void Week0(string name)
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("DOSBOX_PROBE_WEEK0"), out int n)) return;
        int from = int.TryParse(Environment.GetEnvironmentVariable("DOSBOX_PROBE_WEEK0_FROM"), out int f) ? f : 0;
        using var w = File.CreateText(Path.Combine(Environment.GetEnvironmentVariable("DOSBOX_PROBE_OUT")!, $"woche0-{from}.txt"));
        for (int i = from; i < from + n; i++)
        {
            int clock = unchecked((int)(0x2847C48B + 7919u * (uint)i));
            var o = DosboxProbe.Port(TestGameData.DosDir, Path.GetTempPath(), name, clock);
            w.WriteLine(o.Events.Last(e => e.What.StartsWith("RESULT")).What);
            w.Flush();
        }
    }

    /// <summary>Port runs of h2-h6-partie with other clock values (DOSBOX_PROBE_CLOCKS, hex, comma separated): sound library.</summary>
    [DosboxProbeFact]
    [InlineData("h2-h6-partie")]
    public void PortClocks(string name)
    {
        var list = Environment.GetEnvironmentVariable("DOSBOX_PROBE_CLOCKS");
        if (string.IsNullOrEmpty(list)) return;
        foreach (var c in list.Split(','))
        {
            int clock = int.Parse(c, NumberStyles.HexNumber);
            var dir = Path.Combine(Environment.GetEnvironmentVariable("DOSBOX_PROBE_OUT")!, "lib-" + c);
            DosboxProbe.Port(TestGameData.DosDir, dir, name, clock).Save();
        }
    }
}
