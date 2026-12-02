namespace Traders.Core.Robots.Combat.Hits;

/// <summary>
/// Data segment fields written only by the hit routines (R11 lane treffer; finding docs/routines/0EDE_0BEF_treffer.md,
/// DATENLAYOUT.md "R11 treffer") and the initialised tables they read. Fields shared with other battle lanes are in
/// <see cref="State.DgroupLayout"/> (robot battle state of lane zug).
/// </summary>
public static class HitsLayout
{
    /// <summary>sbyte[16] – step of the straight shot in x (tenths of a pixel) per direction 0..15 (0EDE:0C0D).</summary>
    public const int StepX = 0x06DC;

    /// <summary>sbyte[16] – step of the straight shot in y per direction (0EDE:0C0D).</summary>
    public const int StepY = 0x06EC;

    /// <summary>byte[4] – reach factor of the straight shot per direction mod 4 (0EDE:1039; load image 10, 9, 7, 9).</summary>
    public const int ReachFactor = 0x06BA;

    /// <summary>word[5] – frames between two mine steps per robot type + 1 (0EDE:189C; load image 25, 18, 15, 12, 9).</summary>
    public const int MineTicks = 0x073F;

    /// <summary>sbyte[4] – field column of the cell the straight shot checked last, FFh none (0EDE:0C0D).</summary>
    public const int LastCellX = 0x072F;

    /// <summary>sbyte[4] – field row of the cell the straight shot checked last (0EDE:0C0D).</summary>
    public const int LastCellY = 0x2C12;

    /// <summary>byte[4] – rocket step divider: the rocket moves when it counts down to 0, then 2 again (0EDE:0DC7).</summary>
    public const int RocketStep = 0x0733;

    /// <summary>byte[4] – moves left until the rocket's image changes, then 10 again (0EDE:0DC7).</summary>
    public const int RocketImageTimer = 0x0737;

    /// <summary>byte[4] – rocket image 0/1, shown as object frame 4 + value (0EDE:0DC7).</summary>
    public const int RocketImage = 0x073B;

    /// <summary>word[4] – explosion frame of the shot object 0..4 (0EDE:0C0D/0DC7 clear it, 0FA1 counts it up).</summary>
    public const int ExplosionFrame = 0x45C4;

    /// <summary>word[4] – mine clock, counted down per call of 0EDE:189C and reset from <see cref="MineTicks"/>.</summary>
    public const int MineTimer = 0x0749;

    /// <summary>sbyte[4] – the player's marker 0..6 the mine clock works on (0EDE:189C).</summary>
    public const int MineSlot = 0x0751;

    /// <summary>word[4] – player the mine goes off at (0EDE:1AAC), −1 none (0EDE:189C).</summary>
    public const int MineTarget = 0x2C16;

    /// <summary>far pointer (offset, segment) – the text over the loot panel (0EDE:141A).</summary>
    public const int LootText = 0x3830;

    /// <summary>Field cells per column of the grid (26).</summary>
    public const int Rows = 0x1A;

    /// <summary>Bytes per player of the marker tables (7).</summary>
    public const int Markers = 7;
}
