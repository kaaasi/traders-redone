namespace Traders.Core.Robots.Lineup;

/// <summary>
/// Data segment addresses of the lineup, segment 0535 (R10 lane aufstellung, part 2; finding
/// docs/routines/0535_000A_aufstellung.md, docs/analyse/DATENLAYOUT.md section "R10 aufstellung"). Addresses of the lineup AI
/// are in <see cref="Ai.RobotLineupLayout"/>, the battle field in <see cref="Field.BattleFieldLayout"/>, the robot fields
/// 18..25 in <see cref="State.DgroupLayout"/>. Meanings beyond the access pattern are tentative.
/// </summary>
public static class LineupLayout
{
    // ---- initialised data (T.EXE) ----

    /// <summary>byte[3], icon of the menu options 0..2 (argument of 0A96:02D6 in 0535:0995).</summary>
    public const int OptionIcon = 0x0090;

    /// <summary>word[4], base palette colours 4..7 for weather 3 (0535:0B8D).</summary>
    public const int WeatherColours3 = 0x0093;

    /// <summary>word[4], base palette colours 4..7 for weather 5 (0535:0B8D).</summary>
    public const int WeatherColours5 = 0x009B;

    /// <summary>word, frame of the pointer animation 0..5 (0535:0D04).</summary>
    public const int AnimationFrame = 0x00A3;

    /// <summary>word, passes until the next animation frame (0535:0D04, reloaded with 4).</summary>
    public const int AnimationTimer = 0x00A5;

    /// <summary>Passes per animation frame (0535:0D04).</summary>
    public const short AnimationPasses = 4;

    /// <summary>word[4], x of the player's panel (0535:07CA and the panel routines).</summary>
    public const int PanelX = 0x0868;

    /// <summary>word[4], y of the player's panel.</summary>
    public const int PanelY = 0x0870;

    /// <summary>byte[4], colour of the player's panel.</summary>
    public const int PanelColour = 0x0864;

    /// <summary>Data segment offset of the palette argument of 21FD:026C in 0535:000A.</summary>
    public const short Palette = 0x0E4C;

    // ---- BSS ----

    /// <summary>word[4], blink counter of the option frame (0535:0AE1; set to 1 by 0535:08ED).</summary>
    public const int Blink = 0x157A;

    /// <summary>Blink period of 0535:012B in mode 0Dh (argument of 0535:0AE1).</summary>
    public const short BlinkPeriod = 0x1A;

    /// <summary>byte[4], selected menu option: 0 markers (Robot3016), 1 parts (Robot40EC), 2 blocks (Robot33DC), 3 done.</summary>
    public const int Option = Ai.RobotLineupLayout.Wanted;

    /// <summary>Menu option "done" (0535:02C1).</summary>
    public const byte OptionDone = 3;

    /// <summary>byte, players still placing (0535:000A sets 4, 0535:02C1 counts down; 0535:012B runs while ≠ 0).</summary>
    public const int Placing = 0x3CE6;

    /// <summary>byte[4][7] stride 7, field x of the player's markers (0535:063A; FFh = none, 0535:08ED).</summary>
    public const int MarkerX = 0x43FE;

    /// <summary>byte[4][7] stride 7, field y of the player's markers (0535:063A).</summary>
    public const int MarkerY = 0x441A;

    /// <summary>Entries per player in <see cref="MarkerX"/>/<see cref="MarkerY"/> (0535:063A writes beyond on more markers).</summary>
    public const int MarkerSlots = 7;

    /// <summary>Mode DS:43B2 while the player chooses an option of the menu.</summary>
    public const byte ModeMenu = 0x0D;

    /// <summary>Mode DS:43B2 while the player places (<see cref="Ai.RobotLineupLayout.ModePlacing"/>).</summary>
    public const byte ModePlacing = Ai.RobotLineupLayout.ModePlacing;

    /// <summary>Mode DS:43B2 when the player is done (0535:02C1).</summary>
    public const byte ModeDone = 6;

    /// <summary>Move delay after a menu step (0535:027A).</summary>
    public const int MenuMoveDelay = 0x0F;

    /// <summary>Move delay of a human after a pointer step (0535:0360).</summary>
    public const int PointerMoveDelay = 6;

    /// <summary>Fire delay after an option is taken or the home cell is hit (0535:02C1, 041F).</summary>
    public const int LongFireDelay = 0x2710;

    /// <summary>Fire delay after a press on any other cell (0535:041F).</summary>
    public const int ShortFireDelay = 7;

    /// <summary>Data segment page argument DS:082E of 23CD:071C and 23CD:06E9 (page to draw on).</summary>
    public const int DrawPage = 0x082E;
}
