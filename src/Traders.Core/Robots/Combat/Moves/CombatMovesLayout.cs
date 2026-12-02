namespace Traders.Core.Robots.Combat.Moves;

/// <summary>
/// DGROUP fields of the moves 0EDE:016D/0224 that only this lane writes, and the initialised tables they read (finding
/// docs/routines/0EDE_016D_zug.md, DATENLAYOUT.md "Runde 11, Spur zug", Teil 2). Shared battle fields are in DgroupLayout.
/// </summary>
public static class CombatMovesLayout
{
    /// <summary>byte[4], initialised data: range factor of the laser per direction mod 4 (0A37).</summary>
    public const int LaserRangeFactor = 0x06BA;

    /// <summary>word[], initialised data: turn delay in frames per tenth of part 4 (0623/06B0 reload their timer with it).</summary>
    public const int TurnDelays = 0x06BE;

    /// <summary>word[4], initialised data, written: frames left until the next left turn (0623) / right turn (06B0).</summary>
    public const int TurnLeftTimer = 0x06CC, TurnRightTimer = 0x06D4;

    /// <summary>sbyte[16], initialised data: step of the robot in tenths of a pixel per direction, x and y (073E).</summary>
    public const int StepX = 0x06DC, StepY = 0x06EC;

    /// <summary>byte[4], initialised data: move delay factor per direction mod 4 (073E; diagonals are slower).</summary>
    public const int MoveFactor = 0x06FC;

    /// <summary>byte[], initialised data: move delay per tenth of part 5 (073E).</summary>
    public const int MoveSpeed = 0x0700;

    /// <summary>word[4], initialised data, written: frames left until the next step (073E).</summary>
    public const int MoveTimer = 0x0707;

    /// <summary>sbyte[16], initialised data: step of a rocket per direction, x and y (0A37 → ShotDirX/ShotDirY).</summary>
    public const int RocketStepX = 0x070F, RocketStepY = 0x071F;

    /// <summary>sbyte[4], initialised data: step of the field animation per direction / 4, x and y (1E7E:09FD).</summary>
    public const int FieldAnimStepXTable = 0x0F8A, FieldAnimStepYTable = 0x0F8E;

    /// <summary>byte[4]: row of the cell a step of 073E was refused at (column: DgroupLayout.Robot43C6); read by 150F.</summary>
    public const int Robot43CA = 0x43CA;

    /// <summary>dword[8][2]: restore records of the objects (21AF:000D points +10h of each record here); 21AF:0412 clears them.</summary>
    public const int ObjectRestoreRecords = 0x33E4;

    /// <summary>far pointer: text of the "leave" option drawn by 0224 (0A69:0090).</summary>
    public const int LeaveText = 0x382C;

    /// <summary>Frames the fire key must be held for the rocket (1CD1: pose 1) and for the field action (pose 2), see 0548.</summary>
    public const int RocketHold = 0x19, ActionHold = 0x32;
}
