using Traders.Core.Menus;
using Traders.Core.State;

namespace Traders.App.Deviations;

/// <summary>
/// Human players control the game with the keyboard only: joystick, mouse and parallel port (control types 0, 1, 2 and 5) are not connected in
/// this port. The controls menu goes to and fro between the two key controls (types 3 and 4), and a human with another type – initial
/// setting of players 3 and 4, saved games, a computer player made human – gets the right keys (players 1 and 3) or the left keys (2 and 4)
/// in the frame it appears, before anything is drawn or read. So there is no calibration either. The types of computer players stay as
/// they are. The core is not changed: it counts the type on and calibrates as the original does. The switch <c>--original-tasten</c> turns this off.
/// </summary>
// [APPROX] bewusste Abweichung, Nutzer 24.12.2026 (#490): the original offers all six types (192D:1ACE).
public static class KeyboardControls
{
    /// <summary>Control types with keys: the left keys (W, A, S, D by place, <see cref="LeftHandKeys"/>) with Space, and the cursor keys with Ins.</summary>
    public const sbyte LeftKeys = 3, RightKeys = 4;

    /// <summary>Drawing routine of the menu event that follows the choice of the next type for one player (192D:1ACE → 1B06).</summary>
    private const int ControlLabel = 0x1B06;

    /// <summary>
    /// After a frame of the core, before the scene draws its <paramref name="events"/>: gives every human player a key control. The type after
    /// <see cref="RightKeys"/> is <see cref="LeftKeys"/> where the player has just asked for the next one.
    /// </summary>
    public static void Apply(Dgroup state, IReadOnlyList<MenuEvent> events)
    {
        for (int p = 0; p < DgroupLayout.PlayerCount; p++)
        {
            if (state.U8(DgroupLayout.IsComputer + p) == 1 || state.S8(DgroupLayout.ControlDevice + p) is LeftKeys or RightKeys) continue;
            bool chosen = false;
            foreach (var e in events) chosen |= e.Kind == MenuEventKind.Draw && e.A == ControlLabel && e.B == p;
            state.Set(DgroupLayout.ControlDevice + p, chosen || p % 2 == 1 ? LeftKeys : RightKeys);
        }
    }
}
