using Traders.Core.State;
using L = Traders.Core.State.DgroupLayout;
using M = Traders.Core.Robots.Combat.Moves.CombatMovesLayout;

namespace Traders.Tests.Robots.Combat.Frames;

/// <summary>
/// A human seat that hunts (lane kampfbild): at the start (mode 0Fh) it presses fire until it is in the field (mode 10h), then it
/// turns towards the nearest robot of a seat in <see cref="Prey"/> in the field (direction of the step table DS:06DC/06EC with
/// the largest projection), drives towards it while farther than <see cref="Range"/> (tenths of a pixel) and, aimed and near,
/// fires the laser (fire held two frames, then released: 0EDE:0548 with fewer than 19h held passes) when no shot of its own is
/// out (DS:2EA8) and the cooldown DS:3CE8 is over. With <paramref name="flee"/> it then turns away from the prey and drives for
/// that many frames, so that the prey's answer flies to the end of its range (DS:4BBA = 0 for 150F:0C7E). Keys only from the original's data segment at the end of a retrace, so both
/// sides get the same; deterministic. Keys of control type 4 (cursor keys, Ins) or 3 (Q A Z X, space).
/// </summary>
internal sealed class Hunter(int seat, byte control, int[] prey, int range = 250, int from = 0, int flee = 0)
    : BattleFrameHarness.IPilot
{
    private const int Mode = L.RobotPhaseMode, InField = 0x10, AtStart = 0x0F;
    private const int ShotState = 0x2EA8, Cooldown = 0x3CE8;

    private readonly (byte Right, byte Left, byte Up, byte Down, byte Fire) _keys = control == 4
        ? ((byte)0x4D, (byte)0x4B, (byte)0x48, (byte)0x50, (byte)0x52)
        : ((byte)0x2D, (byte)0x2C, (byte)0x10, (byte)0x1E, (byte)0x39);

    private int _fireFrames; // > 0: fire held for that many more frames; < 0: released for that many more

    public int Range => range;

    public int[] Prey => prey;

    public IEnumerable<byte> Keys(Dgroup d, int battleFrame)
    {
        if (battleFrame < from) yield break;
        byte mode = d.U8(Mode + seat);
        if (mode == AtStart)
        {
            if ((battleFrame & 3) < 2) yield return _keys.Fire;
            yield break;
        }
        if (mode != InField) yield break;
        if (_fireFrames > 0)
        {
            _fireFrames--;
            if (_fireFrames == 0) _fireFrames = -3;
            yield return _keys.Fire;
            yield break;
        }
        if (_fireFrames < 0)
        {
            _fireFrames++;
            yield break;
        }
        int x = d.S16(L.RobotX10 + 2 * seat), y = d.S16(L.RobotY10 + 2 * seat);
        int target = -1;
        long best = long.MaxValue;
        foreach (int q in prey)
        {
            if (d.U8(Mode + q) != InField) continue;
            long dx = d.S16(L.RobotX10 + 2 * q) - x, dy = d.S16(L.RobotY10 + 2 * q) - y, dist = dx * dx + dy * dy;
            if (dist < best)
            {
                best = dist;
                target = q;
            }
        }
        if (target < 0) yield break;
        int tx = d.S16(L.RobotX10 + 2 * target) - x, ty = d.S16(L.RobotY10 + 2 * target) - y;
        if (_fleeing > 0)
        {
            // after a shot: away from the prey, so that its answer flies to the end of its range
            _fleeing--;
            foreach (byte k in Steer(d, -tx, -ty, 0)) yield return k;
            yield break;
        }
        foreach (byte k in Steer(d, tx, ty, (long)range * range)) yield return k;
    }

    private int _fleeing;

    /// <summary>Turn towards (tx, ty), drive while farther than the square root of <paramref name="near"/>, else fire.</summary>
    private IEnumerable<byte> Steer(Dgroup d, int tx, int ty, long near)
    {
        long best = (long)tx * tx + (long)ty * ty;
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
        int dir = d.S16(L.RobotDirection + 2 * seat) & 0x0F;
        int diff = (aim - dir) & 0x0F;
        if (diff != 0)
        {
            yield return diff <= 8 ? _keys.Right : _keys.Left;
            yield break;
        }
        if (best > near)
        {
            yield return _keys.Up;
            yield break;
        }
        if (near == 0) yield break; // fleeing: never fire
        if (d.S16(ShotState + 2 * seat) == 0 && d.S16(Cooldown + 2 * seat) <= 0)
        {
            _fireFrames = 2;
            _fleeing = flee;
            yield return _keys.Fire;
            _fireFrames--;
        }
    }
}
