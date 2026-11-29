namespace Traders.Core.Robots.Field;

/// <summary>
/// Data segment addresses of the battle field, segment 1E7E (finding docs/routines/1E7E_0004_kampffeld.md,
/// docs/analyse/DATENLAYOUT.md section "R10 feld"). Meanings beyond the access pattern are tentative.
/// </summary>
public static class BattleFieldLayout
{
    /// <summary>
    /// byte[26][26], the battle field: cell (x, y) at <c>Grid + 26·x + y</c>, x and y 0…25. The same buffer holds the
    /// production result (9·26 bytes) outside the robot phase; the field ends right before DS:4B98.
    /// </summary>
    public const int Grid = 0x48F4;

    /// <summary>Number of cells along each side of the field.</summary>
    public const int Size = 26;

    /// <summary>Stride of the first index (x) in the grid.</summary>
    public const int Stride = 26;

    /// <summary>byte[4], field x of the player's robot (read by 1E7E:08F1).</summary>
    public const int RobotX = 0x084C;

    /// <summary>byte[4], field y of the player's robot (read by 1E7E:08F1).</summary>
    public const int RobotY = 0x0850;

    /// <summary>sbyte[4], label of the player's robot: index into <see cref="LabelText"/>, -1 = no label (1E7E:08F1).</summary>
    public const int RobotLabel = 0x2F01;

    /// <summary>far pointer[], label texts (offset word, segment word), indexed by <see cref="RobotLabel"/>.</summary>
    public const int LabelText = 0x0F72;

    /// <summary>byte[4], colour of the player's robot label.</summary>
    public const int LabelColour = 0x0F82;

    /// <summary>byte[], grid value of a robot cell for each robot frame (1E7E:08F1).</summary>
    public const int FrameCellValue = 0x0F86;

    /// <summary>byte[4], robot frame last drawn for the player (written by 1E7E:08F1).</summary>
    public const int RobotFrame = 0x4BB6;

    /// <summary>byte[4], field x of the player's start cell (marker of 1E7E:09C4).</summary>
    public const int StartX = 0x0844;

    /// <summary>byte[4], field y of the player's start cell (marker of 1E7E:09C4).</summary>
    public const int StartY = 0x0848;

    /// <summary>byte[8][8], terrain plan of 1E7E:0132: plan[8·i + j] = 1 solid, 0 hole; 3×3 field cells per plan cell.</summary>
    public const int Plan = 0x4478;

    /// <summary>Number of cells along each side of the plan.</summary>
    public const int PlanSize = 8;

    /// <summary>byte, number of holes of the plan (0 or random(30h), 1E7E:0132).</summary>
    public const int HoleCount = 0x3066;

    /// <summary>byte[2][16], wall pieces of a plan hole by neighbour mask (1E7E:0132, index 16·random(1) + mask).</summary>
    public const int HolePieces = 0x0F32;

    /// <summary>(byte mask, byte kind)[8], edge kinds of a wall cell by neighbour mask (1E7E:049C).</summary>
    public const int EdgeKinds = 0x0F52;

    /// <summary>byte[8], tile source x of an edge kind 0…7 (1E7E:06A7).</summary>
    public const int EdgeTileX = 0x0F62;

    /// <summary>byte[8], tile source y of an edge kind 0…7 (1E7E:06A7).</summary>
    public const int EdgeTileY = 0x0F6A;
}
