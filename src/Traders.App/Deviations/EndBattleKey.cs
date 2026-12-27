using System.Numerics;
using Traders.App.BugReport;
using Traders.Core.State;
using Traders.Core.Trade;

namespace Traders.App.Deviations;

/// <summary>
/// When only one robot is still on its way in the battle (0EDE:0009) and nothing flies, a hint stands at the bottom of the window and K ends the battle
/// (#517). The core is not changed: from the press on the host hands it Esc until the loop of the battle has read it, so the battle ends where Esc ends it
/// in the original, and the loot collected so far is credited by 0EDE:1C2D as after every battle. Esc itself keeps working at any time as in the original.
/// The switch <c>--original-kampf</c> turns this off.
/// </summary>
/// <remarks>
/// A robot that is back at its start and has not left with "up" is still in the battle (its bit in DS:3488), so there is no hint. DS:3488 keeps the bits of
/// an ended battle until the head of the next one has faded out and set up the robots; what keeps the hint away there is the mode DS:43B2, which the
/// line-up has set anew (docs/routines/0EDE_0009_kampf.md, "Abweichung im Host").
/// </remarks>
// [APPROX] bewusste Abweichung, Nutzer 27.12.2026 (#517): the original has no hint, and only Esc ends the battle early.
public sealed class EndBattleKey
{
    /// <summary>Set-1 code of K, at the same place on German and US keyboards.</summary>
    public const byte Key = 0x25;

    public const string Hint = "Last robot: K ends the battle";

    private const byte Escape = 0x01, InField = 0x10;

    private readonly HashSet<byte> _keys = [];
    private bool _down, _pressed, _left;

    /// <summary>True while the hint stands and a press of K counts.</summary>
    public bool Offered { get; private set; }

    /// <summary>
    /// Keys held in a display frame, also in one in which the original still computes (codes of their places). A press counts only if the hint stood
    /// before it; a key held since before the hint is none.
    /// </summary>
    public void See(IReadOnlyCollection<byte> held)
    {
        bool down = held.Contains(Key);
        if (down && !_down && Offered) (_pressed, Offered) = (true, false);
        _down = down;
    }

    /// <summary>The keys for the core in a retrace: those held, and Esc from the press on until the loop has ended. Valid until the next call.</summary>
    public IReadOnlyCollection<byte> Keys(IReadOnlyCollection<byte> held)
    {
        if (!_pressed) return held;
        _keys.Clear();
        _keys.UnionWith(held);
        _keys.Add(Escape);
        return _keys;
    }

    /// <summary>The loop of the battle has ended, however it did (its last page flip 21FD:0665 follows): the core gets no Esc any more.</summary>
    public void LoopEnded() => (_pressed, _left) = (false, true);

    /// <summary>After a retrace: whether the hint stands from now on. <paramref name="battle"/>: call 18 is in its part "battle".</summary>
    public void Done(Dgroup d, bool battle)
    {
        if (!battle) _pressed = _left = false;
        Offered = battle && !_pressed && !_left && OnlyOneLeft(d);
    }

    /// <summary>One robot in the battle, and that one in the field; no flag of the battle set, no rocket and no shot under way.</summary>
    // [ORIGINAL] 0EDE:0009 – the loop condition DS:3488, 37C7, 2C3E; modes DS:43B2 and shot states DS:2EA8 as 0EDE:00F1 reads them
    public static bool OnlyOneLeft(Dgroup d)
    {
        byte alive = d.U8(DgroupLayout.BattleAlive);
        if (BitOperations.PopCount(alive) != 1 || d.U8(DgroupLayout.BattleFlags) != 0 || d.U8(DgroupLayout.RocketsInFlight) != 0) return false;
        bool inField = false;
        for (int p = 0; p < DgroupLayout.PlayerCount; p++)
        {
            if (d.S16(DgroupLayout.ShotState + 2 * p) != 0) return false;
            if (d.U8(TradeLayout.PlayerBits + p) == alive) inField = d.U8(DgroupLayout.RobotPhaseMode + p) == InField;
        }
        return inField;
    }

    private const int Pad = 3;

    /// <summary>The hint as a picture: the pixel font of the bug report on a dark plate.</summary>
    public static Canvas Draw()
    {
        var canvas = new Canvas(Hint.Length * PixelFont.CellWidth - 1 + 2 * Pad, PixelFont.GlyphHeight + 2 * Pad);
        canvas.Fill(0, 0, canvas.Width, canvas.Height, Canvas.Rgb(10, 12, 18));
        canvas.Text(Pad, Pad + 1, Hint, Canvas.Rgb(255, 214, 110));
        return canvas;
    }

    /// <summary>Where the picture of <see cref="Draw"/> stands in a window: at the bottom in the middle, whole window pixels per pixel.</summary>
    public static (int X, int Y, int Scale) Place(int windowWidth, int windowHeight)
    {
        int scale = ReportWindow.Scale(windowWidth, windowHeight);
        int width = (Hint.Length * PixelFont.CellWidth - 1 + 2 * Pad) * scale, height = (PixelFont.GlyphHeight + 2 * Pad) * scale;
        return ((windowWidth - width) / 2, windowHeight - height, scale);
    }
}
