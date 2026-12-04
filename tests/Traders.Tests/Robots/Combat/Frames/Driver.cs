using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;
using M = Traders.Core.Robots.Combat.Moves.CombatMovesLayout;

namespace Traders.Tests.Robots.Combat.Frames;

/// <summary>
/// A human seat that plays a fixed plan of steps (lane kampfbild): each step gives the keys of a frame from the original's data
/// segment at the end of a retrace (or a busy loop of the pause) until it is done, then the next step decides the same frame.
/// Keys of control type 4 (cursor keys, Ins) or 3 (Q A Z X, space). Deterministic; both sides get the same keys.
/// </summary>
internal sealed class Driver(int seat, byte control, params Driver.Step[] steps) : BattleFrameHarness.IPilot
{
    /// <summary>Keys of one frame, or null when the step is done (the next one decides the frame).</summary>
    public delegate byte[]? Step(Driver me, Dgroup d, int frame);

    private const byte InField = 0x10, AtStart = 0x0F;
    private int _index, _count;

    public int Seat => seat;

    public (byte Right, byte Left, byte Up, byte Down, byte Fire) Keys4 { get; } = control == 4
        ? ((byte)0x4D, (byte)0x4B, (byte)0x48, (byte)0x50, (byte)0x52)
        : ((byte)0x2D, (byte)0x2C, (byte)0x10, (byte)0x1E, (byte)0x39);

    /// <summary>Frames the current step has run so far.</summary>
    public int Count => _count;

    /// <summary>Frame in which each step began (diagnostics).</summary>
    public List<string> Began { get; } = [];

    public IEnumerable<byte> Keys(Dgroup d, int frame)
    {
        while (_index < steps.Length)
        {
            if (_count == 0 && Began.Count == _index)
                Began.Add($"{frame}:m{Mode(d):X2} c({d.S16(L.RobotCellX + 2 * seat)},{d.S16(L.RobotCellY + 2 * seat)}) a{d.U8(L.BattleAlive):X}");
            var keys = steps[_index](this, d, frame);
            if (keys is not null)
            {
                _count++;
                return keys;
            }
            _index++;
            _count = 0;
        }
        return [];
    }

    public byte Mode(Dgroup d) => d.U8(L.RobotPhaseMode + seat);

    /// <summary>From the start (mode 0Fh) into the field: fire on two frames of four until mode 10h.</summary>
    public static byte[]? Enter(Driver me, Dgroup d, int frame) =>
        me.Mode(d) == InField ? null : (frame & 3) < 2 ? [me.Keys4.Fire] : [];

    /// <summary>Turn to the direction 0…0Fh (left lowers it, right raises it, the shorter way).</summary>
    public static Step Face(int direction) => (me, d, _) =>
    {
        int dir = d.S16(L.RobotDirection + 2 * me.Seat) & 0x0F, diff = (direction - dir) & 0x0F;
        return diff == 0 ? null : [diff <= 8 ? me.Keys4.Right : me.Keys4.Left];
    };

    /// <summary>Turn towards the robot of <paramref name="target"/> (the step table direction with the largest projection).</summary>
    public static Step Aim(int target) => (me, d, frame) => Toward(
        d.S16(L.RobotX10 + 2 * target) - d.S16(L.RobotX10 + 2 * me.Seat),
        d.S16(L.RobotY10 + 2 * target) - d.S16(L.RobotY10 + 2 * me.Seat))(me, d, frame);

    /// <summary>Turn to the direction of the step table DS:06DC/06EC with the largest projection on (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public static Step Toward(int tx, int ty) => (me, d, frame) =>
    {
        int aim = 0;
        double score = double.MinValue;
        for (int k = 0; k < 16; k++)
        {
            int sx = d.S8(M.StepX + k), sy = d.S8(M.StepY + k);
            double s = (sx * (double)tx + sy * (double)ty) / Math.Sqrt(sx * sx + sy * sy);
            if (s > score)
            {
                score = s;
                aim = k;
            }
        }
        return Face(aim)(me, d, frame);
    };

    /// <summary>Turn to the axis direction 4k whose field action step DS:0F8A/0F8E[k] is (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static Step FaceAxis(int x, int y) => (me, d, frame) =>
    {
        int k = Enumerable.Range(0, 4).Single(i => d.S8(M.FieldAnimStepXTable + i) == x && d.S8(M.FieldAnimStepYTable + i) == y);
        return Face(4 * k)(me, d, frame);
    };

    /// <summary>Drive forward until the robot's cell satisfies <paramref name="there"/>.</summary>
    public static Step DriveUntil(Func<int, int, bool> there) => (me, d, _) =>
        there(d.S16(L.RobotCellX + 2 * me.Seat), d.S16(L.RobotCellY + 2 * me.Seat)) ? null : [me.Keys4.Up];

    /// <summary>Drive forward until the robot's position in tenths of a pixel satisfies <paramref name="there"/>.</summary>
    public static Step DriveTo(Func<int, int, bool> there) => (me, d, _) =>
        there(d.S16(L.RobotX10 + 2 * me.Seat), d.S16(L.RobotY10 + 2 * me.Seat)) ? null : [me.Keys4.Up];

    /// <summary>Hold <paramref name="key"/> (null: no key) for <paramref name="frames"/> frames.</summary>
    public static Step Hold(byte? key, int frames) => (me, _, _) =>
        me.Count >= frames ? null : key is byte k ? [k] : [];

    /// <summary>Hold fire for <paramref name="frames"/> frames, then release it for <paramref name="release"/> frames.</summary>
    public static Step[] Fire(int frames, int release = 3) =>
    [
        (me, _, _) => me.Count >= frames ? null : [me.Keys4.Fire],
        Hold(null, release),
    ];

    /// <summary>At the start (mode 0Fh) leave the battle: up on two frames of four until the seat's bit DS:08C6 is out of DS:3488.</summary>
    public static byte[]? Leave(Driver me, Dgroup d, int frame)
    {
        if ((d.U8(L.BattleAlive) & d.U8(PlayerBits + me.Seat)) == 0) return null;
        return me.Mode(d) == AtStart && (frame & 3) < 2 ? [me.Keys4.Up] : [];
    }

    /// <summary>Wait until <paramref name="until"/> holds.</summary>
    public static Step WaitUntil(Func<Dgroup, bool> until) => (_, d, _) => until(d) ? null : [];

    private const int PlayerBits = 0x08C6;
}
