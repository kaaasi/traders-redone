using Traders.Core;
using Traders.Core.Field;
using Traders.Core.Input;
using Traders.Core.Robots.Field;
using Traders.Core.Robots.Lineup;
using Traders.Core.State;
using Traders.RefEmu;
using A = Traders.Core.Ai.RobotLineupLayout;
using L = Traders.Core.State.DgroupLayout;
using N = Traders.Core.Robots.Lineup.Lineup;
using P = Traders.Core.Field.Planting;
using X = Traders.Core.Robots.Lineup.LineupLayout;

namespace Traders.Tests.Robots.Lineup;

/// <summary>
/// Differential tests of the lineup 0535 and the panel helpers 0EDE:1EA8/1F3F (finding docs/routines/0535_000A_aufstellung.md)
/// against the original in the RefEmu (<see cref="LineupHarness"/>): the same generated state on both sides, then the routine –
/// compared are the whole data segment (outside the output's bytes), DS:10D2 and the sequence of recorded calls with their
/// arguments. Expected values come only from the RefEmu.
/// </summary>
public class LineupDifferentialTests
{
    private const ushort Seg = LineupHarness.Seg;

    internal const byte Right = 0x4D, Left = 0x4B, Up = 0x48, Down = 0x50, Ins = 0x52;

    /// <summary>A generated state (LoadOnly image plus random values in everything the lineup reads).</summary>
    internal static void Arrange(LineupHarness h, Random r, bool keepGame = false)
    {
        var p = h.Program;
        if (!keepGame) h.Load(h.Initial);
        void B(int o, int v) => p.WriteByte((ushort)o, unchecked((byte)v));
        void W(int o, int v) => p.WriteWord((ushort)o, unchecked((ushort)v));
        void D(int o, int v) => p.WriteDword((ushort)o, unchecked((uint)v));
        int Count() => r.Next(5) switch { 0 => 0, 1 => r.Next(1, 3), 2 => r.Next(0, 60), 3 => r.Next(8) == 0 ? r.Next(65536) : r.Next(1, 300), _ => r.Next(1, 30) };
        B(L.ActivePlayer, r.Next(4));
        for (int i = 0; i < 4; i++)
        {
            B(A.Mode + i, r.Next(6) switch { 0 => 6, 1 or 2 => X.ModeMenu, 5 => r.Next(256), _ => X.ModePlacing });
            B(X.Option + i, r.Next(8) == 0 ? r.Next(256) : r.Next(4));
            int minX = p.ReadByte((ushort)(A.QuadrantMinX + i)), maxX = p.ReadByte((ushort)(A.QuadrantMaxX + i));
            int minY = p.ReadByte((ushort)(A.QuadrantMinY + i)), maxY = p.ReadByte((ushort)(A.QuadrantMaxY + i));
            W(A.PointerX + 2 * i, r.Next(6) == 0 ? r.Next(-3, 30) : r.Next(4) == 0 ? (r.Next(2) == 0 ? minX : maxX) : r.Next(minX, maxX + 1));
            W(A.PointerY + 2 * i, r.Next(6) == 0 ? r.Next(-3, 30) : r.Next(4) == 0 ? (r.Next(2) == 0 ? minY : maxY) : r.Next(minY, maxY + 1));
            W(L.Robot3016 + 2 * i, Count());
            W(L.Robot40EC + 2 * i, Count());
            W(L.Robot33DC + 2 * i, Count());
            W(L.Robot376C + 4 * i, r.Next(65536));
            W(L.Robot376E + 4 * i, r.Next(4) == 0 ? r.Next(65536) : r.Next(0, 10));
            B(L.Robot377C + i, r.Next(3) == 0 ? 0 : r.Next(8) == 0 ? r.Next(256) : 1);
            W(X.Blink + 2 * i, r.Next(6) == 0 ? r.Next(-2, 65536) : r.Next(1, 30));
            D(ControlReader.MoveDelay + 4 * i, r.Next(3) == 0 ? r.Next(-2, 20) : 0);
            D(ControlReader.FireDelay + 4 * i, r.Next(3) == 0 ? r.Next(-2, 20) : r.Next(10) == 0 ? 10000 : 0);
            B(L.IsComputer + i, r.Next(8) == 0 ? r.Next(256) : r.Next(2));
            B(ControlReader.ControlType + i, r.Next(2) == 0 ? 3 : 4);
            B(ControlReader.Bits + i, r.Next(32));
            if (r.Next(8) == 0)
            {
                W(X.PanelX + 2 * i, r.Next(-20, 320));
                W(X.PanelY + 2 * i, r.Next(-20, 200));
                B(X.PanelColour + i, r.Next(256));
            }
            for (int s = 0; s < 7; s++)
            {
                B(X.MarkerX + 7 * i + s, r.Next(256));
                B(X.MarkerY + 7 * i + s, r.Next(256));
            }
        }
        int[] values = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 31];
        int dense = r.Next(1, 6);
        for (int c = 0; c < BattleFieldLayout.Size * BattleFieldLayout.Size; c++)
            B(BattleFieldLayout.Grid + c, r.Next(dense) == 0 ? values[r.Next(values.Length)] * 8 + r.Next(8) : 0);
        W(X.AnimationFrame, r.Next(8) == 0 ? r.Next(-3, 9) : r.Next(0, 6));
        W(X.AnimationTimer, r.Next(8) == 0 ? r.Next(-2, 65536) : r.Next(1, 5));
        B(L.Weather, r.Next(3) == 0 ? new[] { 3, 5 }[r.Next(2)] : r.Next(8));
        B(X.Placing, r.Next(1, 5));
        p.WriteDword(OriginalProgram.RandomStateOffset, (uint)r.Next() * 2654435761u);
    }

    /// <summary>Runs the port on a copy of the RefEmu's state, then the original; compares everything.</summary>
    private static void AssertSame(LineupHarness h, string label, ushort seg, ushort off, Action<Dgroup, LineupRecorder> port,
        params ushort[] args)
    {
        var d = new Dgroup(h.Program.DataSegment());
        var rec = new LineupRecorder();
        port(d, rec);
        h.Reset();
        h.Program.CallWithBudget(20_000_000, seg, off, args);
        LineupHarness.Compare(label, h.Program.DataSegment(), d);
        Assert.Equal(h.Program.ReadDword(OriginalProgram.RandomStateOffset), d.U32(L.RandomSeed));
        h.AssertSameCalls(label, rec);
    }

    private static void Drain(IEnumerable<FieldWait> frames)
    {
        foreach (var _ in frames) { }
    }

    private static void Cases(ushort seed, int count, Action<LineupHarness, Random, int> body)
    {
        var h = new LineupHarness();
        var r = new Random(seed);
        for (int n = 0; n < count; n++)
        {
            Arrange(h, r);
            body(h, r, n);
        }
    }

    // [DIFFERENTIAL] 0535:0CB3
    // [DIFFERENTIAL] 0535:0D04
    // [DIFFERENTIAL] 0535:05E8
    [GameDataFact]
    public void Pointer_object_animation_and_refund_match_the_original() => Cases(0x0CB3, 300, (h, r, n) =>
    {
        AssertSame(h, $"0CB3 case {n}", Seg, 0x0CB3, (d, _) => N.PlacePointer(d));
        AssertSame(h, $"0D04 case {n}", Seg, 0x0D04, (d, _) => N.Animate(d));
        byte v = (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(14));
        AssertSame(h, $"05E8 case {n} v {v}", Seg, 0x05E8, (d, _) => N.Refund(d, v), v);
    });

    // [DIFFERENTIAL] 0535:0360
    [GameDataFact]
    public void Pointer_step_matches_the_original() => Cases(0x0360, 400, (h, r, n) =>
    {
        short dx = (short)(r.Next(5) == 0 ? r.Next(-30, 30) : r.Next(-1, 2)), dy = (short)(r.Next(5) == 0 ? r.Next(-30, 30) : r.Next(-1, 2));
        AssertSame(h, $"0360 case {n} ({dx}, {dy})", Seg, 0x0360, (d, _) => N.MovePointer(d, dx, dy), (ushort)dx, (ushort)dy);
    });

    // [DIFFERENTIAL] 0535:027A
    // [DIFFERENTIAL] 0535:031E
    // [DIFFERENTIAL] 0535:0995
    // [DIFFERENTIAL] 0535:0A07
    // [DIFFERENTIAL] 0535:095C
    [GameDataFact]
    public void Menu_step_and_option_panel_match_the_original() => Cases(0x027A, 300, (h, r, n) =>
    {
        short step = (short)(r.Next(4) == 0 ? r.Next(-130, 130) : r.Next(2) == 0 ? -1 : 1);
        AssertSame(h, $"027A case {n} step {step}", Seg, 0x027A, (d, o) => N.StepOption(d, o, step), (ushort)step);
        byte option = (byte)(r.Next(4) == 0 ? r.Next(256) : r.Next(4));
        AssertSame(h, $"031E case {n} option {option}", Seg, 0x031E, (d, o) => N.ShowOption(d, o, option), option);
        short wide = (short)(r.Next(3) == 0 ? r.Next(-5, 300) : r.Next(4));
        short off = (short)r.Next(65536), seg = (short)r.Next(65536);
        AssertSame(h, $"0995 case {n} option {wide}", Seg, 0x0995, (d, o) => N.OptionText(d, o, wide, off, seg),
            (ushort)wide, (ushort)off, (ushort)seg);
        AssertSame(h, $"0A07 case {n} option {option}", Seg, 0x0A07, (d, o) => N.Values(d, o, option), option);
        AssertSame(h, $"095C case {n}", Seg, 0x095C, (d, o) => N.ClearPanel(d, o));
    });

    // [DIFFERENTIAL] 0535:02C1
    // [DIFFERENTIAL] 0535:0AE1
    // [DIFFERENTIAL] 0535:0B3F
    [GameDataFact]
    public void Taking_an_option_and_the_blink_match_the_original() => Cases(0x02C1, 300, (h, r, n) =>
    {
        if (r.Next(2) == 0) h.Program.WriteByte((ushort)(X.Option + h.Program.ReadByte(L.ActivePlayer)), X.OptionDone);
        AssertSame(h, $"02C1 case {n}", Seg, 0x02C1, (d, o) => N.TakeOption(d, o));
        short period = (short)(r.Next(4) == 0 ? r.Next(-40, 65536) : 0x1A);
        if (r.Next(3) == 0) h.Program.WriteWord((ushort)(X.Blink + 2 * h.Program.ReadByte(L.ActivePlayer)), (ushort)(period / 2 + 1));
        AssertSame(h, $"0AE1 case {n} period {period}", Seg, 0x0AE1, (d, o) => N.BlinkStep(d, o, period), (ushort)period);
        byte lit = (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(2));
        AssertSame(h, $"0B3F case {n} lit {lit}", Seg, 0x0B3F, (d, o) => N.OptionFrame(d, o, lit), lit);
    });

    // [DIFFERENTIAL] 0535:041F
    [GameDataFact]
    public void Pressing_on_a_cell_matches_the_original()
    {
        var seen = new HashSet<string>();
        Cases(0x041F, 1500, (h, r, n) =>
        {
            int p = h.Program.ReadByte(L.ActivePlayer);
            int x = h.Program.ReadByte((ushort)(A.PointerX + 2 * p)), y = h.Program.ReadByte((ushort)(A.PointerY + 2 * p));
            int v = r.Next(4) == 0 ? r.Next(32) : new[] { 0, 1, 2, 3, 4, 5, 6, 7, 9, 11, 12, 13 }[r.Next(12)];
            h.Program.WriteByte((ushort)(BattleFieldLayout.Grid + 26 * x + y), (byte)(v * 8 + r.Next(8)));
            if (r.Next(3) != 0) h.Program.WriteByte((ushort)(X.Option + p), (byte)r.Next(3));
            AssertSame(h, $"041F case {n} v {v}", Seg, 0x041F, (d, o) => N.Press(d, o));
            seen.Add($"{h.Program.ReadByte((ushort)(X.Option + p))}/{v}");
        });
        foreach (var key in new[] { "0/0", "0/4", "0/7", "1/0", "1/7", "1/11", "1/12", "2/3", "2/9", "0/1", "2/13" })
            Assert.Contains(key, seen);
    }

    // [DIFFERENTIAL] 0535:063A
    [GameDataFact]
    public void Collecting_the_markers_matches_the_original() => Cases(0x063A, 200, (h, r, n) =>
    {
        if (r.Next(2) == 0)
            for (int c = 0; c < 676; c++)
                if (r.Next(4) == 0) h.Program.WriteByte((ushort)(BattleFieldLayout.Grid + c), (byte)(0x20 + r.Next(8)));
        AssertSame(h, $"063A case {n}", Seg, 0x063A, (d, _) => N.CollectMarkers(d));
    });

    // [DIFFERENTIAL] 0535:0B8D
    // [DIFFERENTIAL] 0535:0BFD
    // [DIFFERENTIAL] 0535:0C88
    // [DIFFERENTIAL] 21AF:0472
    [GameDataFact]
    public void Palette_objects_and_pointers_match_the_original() => Cases(0x0B8D, 120, (h, r, n) =>
    {
        AssertSame(h, $"0B8D case {n}", Seg, 0x0B8D, (d, o) => N.WeatherColours(d, o));
        AssertSame(h, $"0BFD case {n}", Seg, 0x0BFD, (d, o) => N.PointerObjects(d, o));
        AssertSame(h, $"0C88 case {n}", Seg, 0x0C88, (d, o) => N.ShowPointers(d, o));
        AssertSame(h, $"21AF:0472 case {n}", 0x21AF, 0x0472, (d, _) => N.HideObjects(d));
    });

    // [DIFFERENTIAL] 0535:07CA
    // [DIFFERENTIAL] 0535:078A
    // [DIFFERENTIAL] 0535:08ED
    // [DIFFERENTIAL] 0EDE:1EA8
    // [DIFFERENTIAL] 0EDE:1F3F
    [GameDataFact]
    public void Panels_and_panel_values_match_the_original() => Cases(0x07CA, 150, (h, r, n) =>
    {
        short x = (short)r.Next(-30, 330), y = (short)r.Next(-30, 220);
        AssertSame(h, $"07CA case {n}", Seg, 0x07CA, (d, o) => N.Panel(d, o, x, y), (ushort)x, (ushort)y);
        AssertSame(h, $"078A case {n}", Seg, 0x078A, (d, o) => Drain(N.StrengthPanels(d, o)));
        AssertSame(h, $"08ED case {n}", Seg, 0x08ED, (d, o) => Drain(N.PanelValues(d, o)));
        byte which = (byte)(r.Next(3) == 0 ? r.Next(256) : r.Next(2));
        AssertSame(h, $"1EA8 case {n} which {which}", 0x0EDE, 0x1EA8, (d, o) => N.PanelValue(d, o, which), which);
        AssertSame(h, $"1F3F case {n}", 0x0EDE, 0x1F3F, (d, o) => N.PanelMark(d, o));
    });

    // [DIFFERENTIAL] 0535:00B4
    [GameDataFact]
    public void Players_set_up_matches_the_original() => Cases(0x00B4, 120, (h, r, n) =>
        AssertSame(h, $"00B4 case {n}", Seg, 0x00B4, (d, o) => Drain(N.Players(d, o))));

    /// <summary>
    /// A human's keys for control read <paramref name="n"/>: random keys for the first <paramref name="wander"/> reads, then
    /// back to the start cell, fire (menu), right up to option 3 and fire (done); every other read nothing is held, so the delays
    /// of 0E9E:0264/0312 are reset.
    /// </summary>
    internal static byte[] HumanKeys(Random r, int n, int wander, Dgroup d, int[] humans)
    {
        if ((n & 1) == 1) return [];
        var keys = new List<byte>();
        foreach (int p in humans)
        {
            // control type 3: X, Z, Q, A, space; otherwise (4) the arrows and Ins
            bool letters = d.U8(ControlReader.ControlType + p) == 3;
            byte right = letters ? (byte)0x2D : Right, left = letters ? (byte)0x2C : Left, up = letters ? (byte)0x10 : Up,
                down = letters ? (byte)0x1E : Down, fire = letters ? (byte)0x39 : Ins;
            if (n < wander)
            {
                if (r.Next(3) == 0) continue;
                byte[] pool = [right, left, up, down, fire, fire];
                keys.Add(pool[r.Next(pool.Length)]);
                if (r.Next(5) == 0) keys.Add(pool[r.Next(pool.Length)]);
                continue;
            }
            byte mode = d.U8(A.Mode + p);
            if (mode == X.ModeMenu)
                keys.Add(d.U8(X.Option + p) < X.OptionDone ? right : fire);
            else if (mode == X.ModePlacing)
            {
                int px = d.S16(A.PointerX + 2 * p), py = d.S16(A.PointerY + 2 * p);
                int sx = d.U8(A.StartX + p), sy = d.U8(A.StartY + p);
                if (px < sx) keys.Add(right);
                else if (px > sx) keys.Add(left);
                else if (py < sy) keys.Add(down);
                else if (py > sy) keys.Add(up);
                else keys.Add(fire);
            }
        }
        return [.. keys.Distinct()];
    }

    /// <summary>
    /// Prepares a playable start for the loop: the robot (grid value 8..15) on every start cell, control type 4 for all players.
    /// </summary>
    internal static void Playable(LineupHarness h, Random r)
    {
        for (int i = 0; i < 4; i++)
        {
            int sx = h.Program.ReadByte((ushort)(A.StartX + i)), sy = h.Program.ReadByte((ushort)(A.StartY + i));
            h.Program.WriteByte((ushort)(BattleFieldLayout.Grid + 26 * sx + sy), (byte)(8 + r.Next(8)));
            h.Program.WriteByte((ushort)(ControlReader.ControlType + i), 4);
        }
    }

    /// <summary>
    /// Up to two human players (none in a third of the cases), the first with control type 4, the second with 3, so that their
    /// keys do not mix; the others are computers. IsComputer is written accordingly.
    /// </summary>
    internal static int[] PickHumans(OriginalProgram p, Random r)
    {
        int count = r.Next(3);
        var humans = Enumerable.Range(0, 4).OrderBy(_ => r.Next()).Take(count).ToArray();
        for (int i = 0; i < 4; i++) p.WriteByte((ushort)(L.IsComputer + i), (byte)(humans.Contains(i) ? 0 : 1));
        for (int k = 0; k < humans.Length; k++) p.WriteByte((ushort)(ControlReader.ControlType + humans[k]), (byte)(k == 0 ? 4 : 3));
        return humans;
    }

    /// <summary>
    /// The lineup loop 0535:012B pass by pass from generated states after 00B4/0C88 (the port's 00B4 sets them up on a copy,
    /// then both sides start the loop from the same state): computers and humans (keys from <see cref="HumanKeys"/>, recorded
    /// on the port's side and replayed in the original) until everybody is done. The data segment is compared at the loop test
    /// 0535:0269 before every pass.
    /// </summary>
    // [DIFFERENTIAL] 0535:012B
    [GameDataFact]
    public void Loop_matches_the_original_pass_by_pass()
    {
        var h = new LineupHarness();
        var r = new Random(0x012B);
        var snapshots = new List<byte[]>();
        h.Program.Machine.AddCodeHook(h.Program.Segment(Seg), 0x0269, _ => snapshots.Add(h.Program.DataSegment()));
        long passes = 0;
        int finished = 0, discarded = 0;
        for (int n = 0; n < 40; n++)
        {
            Arrange(h, r);
            Playable(h, r);
            int[] humans = PickHumans(h.Program, r);
            for (int i = 0; i < 4; i++)
            {
                h.Program.WriteDword((ushort)(ControlReader.MoveDelay + 4 * i), 0);
                h.Program.WriteDword((ushort)(ControlReader.FireDelay + 4 * i), 0);
                h.Program.WriteByte((ushort)(ControlReader.Bits + i), 0);
            }
            // 00B4 and 0C88 as in 000A (the port's: they are compared in their own tests), four players placing
            var setup = new Dgroup(h.Program.DataSegment());
            var none = new LineupRecorder();
            Drain(N.Players(setup, none));
            N.ShowPointers(setup, none);
            setup.Set(X.Placing, (byte)4);
            h.Load(setup.Bytes);

            var d = new Dgroup(h.Program.DataSegment());
            var keyRandom = new Random(r.Next());
            int wander = r.Next(0, 400);
            var rec = new LineupRecorder { Keys = (k, ds) => HumanKeys(keyRandom, k, wander, ds, humans) };
            var states = new List<byte[]> { (byte[])d.Bytes.Clone() };
            while (N.Running(d) && states.Count < 30_000)
            {
                N.Pass(d, rec);
                states.Add((byte[])d.Bytes.Clone());
            }
            if (N.Running(d))
            {
                discarded++; // the computers' plan never brings them back to the menu (generated blocks): case left out
                continue;
            }
            rec.Emit(new FieldEvent(FieldEventKind.LastFrame));

            snapshots.Clear();
            h.Reset();
            h.Keys = k => k < rec.Pressed.Count ? rec.Pressed[k] : [];
            h.Program.CallWithBudget(2_000_000_000, Seg, 0x012B);
            h.Keys = null;
            Assert.Equal(states.Count, snapshots.Count);
            for (int i = 0; i < states.Count; i++)
                LineupHarness.Compare($"012B case {n} pass {i}", snapshots[i], new Dgroup(states[i]));
            LineupHarness.Compare($"012B case {n} end", h.Program.DataSegment(), d);
            h.AssertSameCalls($"012B case {n}", rec);
            passes += states.Count - 1;
            finished++;
        }
        Assert.True(finished >= 20 && passes > 5000, $"finished {finished}, discarded {discarded}, passes {passes}");
    }

    /// <summary>
    /// The whole lineup 0535:000A from generated states (robot on the start cells, computers and humans as in the loop test):
    /// sounds, objects, players, palette, the loop, objects off and the markers collected. A case whose computers do not finish
    /// within 60 000 frames of the port is left out (feasibility check, counted).
    /// </summary>
    // [DIFFERENTIAL] 0535:000A
    [GameDataFact]
    public void Whole_lineup_matches_the_original()
    {
        var h = new LineupHarness();
        var r = new Random(0x000A);
        int finished = 0, discarded = 0;
        for (int n = 0; n < 30; n++)
        {
            Arrange(h, r);
            Playable(h, r);
            int[] humans = PickHumans(h.Program, r);
            for (int i = 0; i < 4; i++)
            {
                h.Program.WriteDword((ushort)(ControlReader.MoveDelay + 4 * i), 0);
                h.Program.WriteDword((ushort)(ControlReader.FireDelay + 4 * i), 0);
            }
            var d = new Dgroup(h.Program.DataSegment());
            var keyRandom = new Random(r.Next());
            int wander = r.Next(0, 300);
            var rec = new LineupRecorder { Keys = (k, ds) => HumanKeys(keyRandom, k, wander, ds, humans) };
            int frames = 0;
            bool done = true;
            foreach (var _ in N.Run(d, rec))
                if (++frames > 60_000)
                {
                    done = false;
                    break;
                }
            if (!done)
            {
                discarded++;
                continue;
            }
            h.Reset();
            h.Keys = k => k < rec.Pressed.Count ? rec.Pressed[k] : [];
            h.Program.CallWithBudget(2_000_000_000, Seg, 0x000A);
            h.Keys = null;
            LineupHarness.Compare($"000A case {n}", h.Program.DataSegment(), d);
            Assert.Equal(h.Program.ReadDword(OriginalProgram.RandomStateOffset), d.U32(L.RandomSeed));
            h.AssertSameCalls($"000A case {n}", rec);
            finished++;
        }
        Assert.True(finished >= 20, $"finished {finished}, discarded {discarded}");
    }
}
