namespace Traders.App.Deviations;

/// <summary>
/// The control "left keys" (type 3) is steered with the keys at the places of W, A, S and D: up, left, down, right; fire stays Space (#501). The core is
/// not changed: it reads the codes of the original's keys (0E9E:00C1: Q up, A down, Z left, X right), and in the game the host hands it these codes for the
/// new places. The old places do nothing there. In the menus every key keeps the code of its own place, as the menus read Q, A and S themselves. The switch
/// <c>--original-tasten</c> turns this off.
/// </summary>
/// <remarks>
/// The menus (192D) and the control reader (0E9E) are the only readers of the seven codes in T.EXE, and neither runs while the other does; the program
/// passes from one to the other where the week loop begins and ends. A key held across that border would mean something else on the other
/// side – A chosen in "continue?" would steer to the left, S held at the end of a game would turn the sound off –, so it is let go for the game there and
/// counts again once it is pressed anew (docs/routines/27C6_0043_eingabe_zeitgeber.md, "W, A, S, D").
/// </remarks>
// [APPROX] bewusste Abweichung, Nutzer 25.12.2026 (#501): in the original the left keys are Q, A, Z and X by place (0E9E:00C1).
public sealed class LeftHandKeys
{
    /// <summary>Set-1 codes of the places.</summary>
    private const byte Q = 0x10, W = 0x11, A = 0x1E, S = 0x1F, D = 0x20, Z = 0x2C, X = 0x2D;

    /// <summary>Codes the control reader 0E9E:0035 reads for type 3.</summary>
    // [ORIGINAL] 0E9E:0035 – case at 00C1
    private const byte Up = Q, Down = A, Left = Z, Right = X;

    private readonly HashSet<byte> _letGo = [], _before = [];
    private readonly List<byte> _codes = [];
    private bool _inGame;

    /// <summary>True for a key whose meaning differs between menus and game.</summary>
    private static bool Changes(byte code) => code is Q or W or A or S or D or Z or X;

    /// <summary>What the core gets for a place in the game, 0 for a key that does nothing there.</summary>
    private static byte InGame(byte code) => code switch
    {
        W => Up,
        S => Down,
        A => Left,
        D => Right,
        Q or Z or X => 0,
        _ => code,
    };

    /// <summary>
    /// The codes the core gets in this frame for the keys held (codes of their places). <paramref name="inGame"/>: the week loop runs when the
    /// frame begins. Valid until the next call.
    /// </summary>
    public IReadOnlyCollection<byte> Translate(IReadOnlyCollection<byte> held, bool inGame)
    {
        _letGo.IntersectWith(held);
        if (inGame != _inGame)
        {
            _inGame = inGame;
            foreach (byte code in held)
                if (Changes(code) && _before.Contains(code)) _letGo.Add(code);
        }
        _before.Clear();
        _before.UnionWith(held);
        _codes.Clear();
        foreach (byte code in held)
        {
            if (_letGo.Contains(code)) continue;
            byte given = inGame ? InGame(code) : code;
            if (given != 0) _codes.Add(given);
        }
        return _codes;
    }
}
