using Traders.Core.State;

namespace Traders.Core.Ai.Combat;

/// <summary>
/// Data segment fields of the battle AI 150F (R11 lane kampf-ki; finding docs/routines/150F_0000_kampf_ki.md). All per-player
/// arrays are byte[4] indexed with the sign-extended player number (16-bit wrap as in the original). Names are tentative: they
/// follow what the AI routines do with the fields. Fields of the shared battle state (lane zug, #333) are used under their names
/// in <see cref="DgroupLayout"/> (RobotIndex, Robot4BBA, Robot43C6, Robot45C0, the robot cell, position, direction, shot and
/// frame fields, BattleAlive, BattleCountdown); only the fields that the AI alone names stay here.
/// </summary>
public static class CombatAiLayout
{
    /// <summary>byte[4], player p attacks this player (FFh = none); set by 150F:18F1, cleared by 000B/1774/18F1.</summary>
    public const int AttackTarget = 0x3CE2;

    /// <summary>byte[4], player p answers the threat of this player (FFh = none); set by 150F:1BFE and 1774, cleared by 000B.</summary>
    public const int Threat = 0x3DC7;

    /// <summary>byte[4], goal of the computer player: 0 attack <see cref="AttackTarget"/>, 1 answer <see cref="Threat"/>, 2 none (150F:18A0).</summary>
    public const int Goal = 0x455C;

    /// <summary>byte, target chosen for all at the start of the battle (150F:004C), FFh = none.</summary>
    public const int CommonTarget = 0x2DD4;

    /// <summary>byte[4], order slot 3480 (FFh = none); 150F:07C2 runs 09CA while ≠ FFh.</summary>
    public const int Order3480 = 0x3480;

    /// <summary>byte[4], reset to 0 by 000B.</summary>
    public const int Order3CCD = 0x3CCD;

    /// <summary>byte[4], order slot 48E4 (FFh = none); 150F:07C2 runs 0AB4 while ≠ FFh.</summary>
    public const int Order48E4 = 0x48E4;

    /// <summary>byte[4], reset to 0 by 000B.</summary>
    public const int Order4BA4 = 0x4BA4;

    /// <summary>byte[4] (starts right after DS:37AA), 150F:07C2 runs 0FD4 while = 1; reset to 0 by 000B.</summary>
    public const int Order37AB = 0x37AB;

    /// <summary>byte[4], order slot 37C8 (FFh = none); 150F:07C2 runs 0964 while ≠ FFh.</summary>
    public const int Order37C8 = 0x37C8;

    /// <summary>byte[4], set to 1 by 1774 when p takes up the threat of the current player.</summary>
    public const int Alerted = 0x0800;

    // ---- part 2 (150F:004C, 06E4 and the dispatcher 07C2 with its callees) ----

    /// <summary>byte[4], y of the order slot <see cref="DgroupLayout.Robot43C6"/> (x).</summary>
    public const int Order43CA = 0x43CA;

    /// <summary>byte[4], y of the order slot <see cref="Order3480"/> (x); written by 15F2.</summary>
    public const int Order3484 = 0x3484;

    /// <summary>byte[4], y of the order slot <see cref="Order48E4"/> (x); written by 15AB.</summary>
    public const int Order48E8 = 0x48E8;

    /// <summary>byte[4], 0DEC: the threat is in range and 4BBA[p] ≠ 0 (fire while the counter <see cref="Alerted"/> runs).</summary>
    public const int ThreatFire = 0x2DD0;

    /// <summary>byte[4], 0DEC: 1 when <see cref="ThreatFire"/> is 0 (move while the counter <see cref="Alerted"/> runs).</summary>
    public const int ThreatMove = 0x2DCC;

    /// <summary>byte[8], direction towards the centre of a plan cell by the position (x mod 3 + 3·(y mod 3), centre left out) of the robot in it (11E9).</summary>
    public const int CellDirection = 0x0804;

    /// <summary>sbyte[8], base direction of the octant (12CF).</summary>
    public const int HeadingBase = 0x080C;

    /// <summary>sbyte[8], direction step of the octant for slopes above 250/1000 and 750/1000 (12CF).</summary>
    public const int HeadingStep = 0x0814;

    /// <summary>word[4] (low byte read), field cells x and y of the player's corner (140E).</summary>
    public const int CornerCellX = 0x081C, CornerCellY = 0x0824;

    /// <summary>byte[4], range of the weapon by direction mod 4 (1644).</summary>
    public const int RangeByDirection = 0x06BA;

    /// <summary>sbyte[16], step x and y of the 16 directions (1644).</summary>
    public const int DirectionStepX = 0x06DC, DirectionStepY = 0x06EC;
}
