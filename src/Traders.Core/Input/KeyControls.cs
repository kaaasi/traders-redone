using Traders.Core.State;

namespace Traders.Core.Input;

/// <summary>
/// The two control types of the port: the left keys (type 3) and the right keys (type 4). The types keep the numbers of the original in the data
/// segment DS:083C, so saved games fit both ways. Joystick 1 and 2, mouse and parallel port (types 0, 1, 2 and 5) are not ported: a human with one of
/// them, or with a number the original does not know, gets keys (<see cref="Require(Dgroup, int)"/>). The type of a computer player means nothing and stays.
/// </summary>
// [APPROX] bewusste Abweichung, Nutzer 24.12.2026 und 31.12.2026 (#490, #536): the original offers all six types (192D:1ACE).
public static class KeyControls
{
    /// <summary>Q, A, Z, X by place with Space (0E9E:00C1); the host puts W, A, S and D in their place.</summary>
    public const sbyte LeftKeys = 3;

    /// <summary>The cursor keys with Ins (0E9E:006F).</summary>
    public const sbyte RightKeys = 4;

    /// <summary>The control type a human player gets instead of one that is not ported: players 1 and 3 the right keys, 2 and 4 the left keys.</summary>
    public static sbyte Default(int player) => player % 2 == 0 ? RightKeys : LeftKeys;

    /// <summary>The other one of the two key controls.</summary>
    public static sbyte Next(sbyte type) => type == LeftKeys ? RightKeys : LeftKeys;

    /// <summary>Gives <paramref name="player"/> the default keys if it is a human without a key control.</summary>
    public static void Require(Dgroup d, int player)
    {
        if (d.U8(DgroupLayout.IsComputer + player) == 1) return;
        if (d.S8(DgroupLayout.ControlDevice + player) is LeftKeys or RightKeys) return;
        d.Set(DgroupLayout.ControlDevice + player, Default(player));
    }

    /// <summary>The same for all four players (start of the menu, loaded game).</summary>
    public static void Require(Dgroup d)
    {
        for (int p = 0; p < DgroupLayout.PlayerCount; p++) Require(d, p);
    }
}
