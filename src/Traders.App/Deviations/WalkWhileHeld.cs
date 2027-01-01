using Traders.Core.Input;
using Traders.Core.Robots.Purchase;
using Traders.Core.State;

namespace Traders.App.Deviations;

/// <summary>
/// In the robot shop (1C68:00FC) a human walks only as long as left or right is held (#511). The core is not changed: before each retrace of the shop the
/// host sets the step DS:443E of a human who walks (DS:43B2 = 0Bh) and holds neither key to 0, so the pointer stands from the next pass on and the walking
/// sound 1C68:1824 ends once everybody stands. While a key is held nothing is touched and the shop runs as in the original. Computer players are left alone.
/// The switch <c>--original-laufen</c> turns this off.
/// </summary>
/// <remarks>
/// What counts is the key, not the flag DS:44BE/43F0: the reader 0E9E:0264 clears the flag while a delay DS:3786 runs. A pass reads the keys once in two
/// retraces or more, so a key pressed and let go in between is kept for the next pass (<see cref="Keys"/>): every press moves the pointer.
/// </remarks>
// [APPROX] bewusste Abweichung, Nutzer 26.12.2026 (#511): in the original the pointer walks on without a key until it gets another one (1C68:04A9).
public sealed class WalkWhileHeld
{
    private const byte Walking = 0x0B;

    private readonly HashSet<byte> _seen = [], _atPass = [], _keys = [];
    private RobotShop? _shop;
    private int _passes;

    /// <summary>Keys held in a display frame, also in one in which the original still computes (codes of their places).</summary>
    public void See(IReadOnlyCollection<byte> held) => _seen.UnionWith(held);

    /// <summary>
    /// Before a retrace of the shop: stops the humans who hold no direction and returns the keys for the core, which are those held and the direction of a
    /// human pressed since the last pass and let go again. Valid until the next call.
    /// </summary>
    /// <param name="leftHand">The left keys are W, A, S and D (<see cref="LeftHandKeys"/>).</param>
    public IReadOnlyCollection<byte> Keys(Dgroup d, RobotShop shop, IReadOnlyCollection<byte> held, bool leftHand)
    {
        if (shop != _shop)
        {
            (_shop, _passes) = (shop, shop.Passes);
            _seen.Clear();
            Remember(held);
        }
        _keys.Clear();
        _keys.UnionWith(held);
        for (int p = 0; p < DgroupLayout.PlayerCount; p++)
        {
            if (d.U8(DgroupLayout.IsComputer + p) != 0 || d.U8(DgroupLayout.RobotPhaseMode + p) != Walking) continue;
            var (right, left) = Directions(d.S8(DgroupLayout.ControlDevice + p), leftHand);
            if (held.Contains(right) || held.Contains(left)) continue;
            if (Tapped(right)) _keys.Add(right);
            else if (Tapped(left)) _keys.Add(left);
            else d.Set(DgroupLayout.RobotStep + p, (sbyte)0);
        }
        return _keys;
    }

    /// <summary>After the retrace: a pass that has read the keys begins the time of <see cref="See"/> anew.</summary>
    public void Done(IReadOnlyCollection<byte> held)
    {
        if (_shop is null || _shop.Passes == _passes) return;
        _passes = _shop.Passes;
        _seen.Clear();
        Remember(held);
    }

    private void Remember(IReadOnlyCollection<byte> held)
    {
        _atPass.Clear();
        _atPass.UnionWith(held);
    }

    private bool Tapped(byte code) => _seen.Contains(code) && !_atPass.Contains(code);

    /// <summary>Codes of right and left of a control type; 0, never held, for a type without keys.</summary>
    // [ORIGINAL] 0E9E:0035 – cases at 006F (type 4) and 00C1 (type 3)
    private static (byte Right, byte Left) Directions(sbyte type, bool leftHand) => type switch
    {
        KeyControls.RightKeys => (0x4D, 0x4B),
        KeyControls.LeftKeys => leftHand ? ((byte)0x20, (byte)0x1E) : ((byte)0x2D, (byte)0x2C),
        _ => (0, 0),
    };
}
