namespace Traders.Core.Ai.Combat;

/// <summary>
/// Data segment fields of the battle AI 150F (R11 lane kampf-ki; finding docs/routines/150F_0000_kampf_ki.md). All per-player
/// arrays are byte[4] indexed with the sign-extended player number (16-bit wrap as in the original). Names are tentative: they
/// follow what the AI routines do with the fields. Fields that the battle 0EDE writes as well are only read or reset here and
/// keep these local names until the shared battle state (lane zug) names them; the offsets are the same.
/// </summary>
public static class CombatAiLayout
{
    /// <summary>byte[4], player p attacks this player (FFh = none); set by 150F:18F1, cleared by 000B/1774/18F1.</summary>
    public const int AttackTarget = 0x3CE2;

    /// <summary>byte[4], player p answers the threat of this player (FFh = none); set by 150F:1BFE and 1774, cleared by 000B.</summary>
    public const int Threat = 0x3DC7;

    /// <summary>byte[4], goal of the computer player: 0 attack <see cref="AttackTarget"/>, 1 answer <see cref="Threat"/>, 2 none (150F:18A0).</summary>
    public const int Goal = 0x455C;

    /// <summary>byte[4], player the robot of p is aimed at (read only here; 1BFE: "who aims at me").</summary>
    public const int Aim = 0x3D14;

    /// <summary>byte, target chosen for all at the start of the battle (150F:004C), FFh = none.</summary>
    public const int CommonTarget = 0x2DD4;

    /// <summary>byte[4], order slot 4BBA (FFh = none); reset by 000B, cleared by 1774 when p answers the current player.</summary>
    public const int Order4BBA = 0x4BBA;

    /// <summary>byte[4], order slot 3480 (FFh = none); 150F:07C2 runs 09CA while ≠ FFh.</summary>
    public const int Order3480 = 0x3480;

    /// <summary>byte[4], reset to 0 by 000B.</summary>
    public const int Order3CCD = 0x3CCD;

    /// <summary>byte[4], order slot 48E4 (FFh = none); 150F:07C2 runs 0AB4 while ≠ FFh.</summary>
    public const int Order48E4 = 0x48E4;

    /// <summary>byte[4], reset to 0 by 000B.</summary>
    public const int Order4BA4 = 0x4BA4;

    /// <summary>byte[4], order slot 43C6 (FFh = none); 150F:07C2 runs 0844 while ≠ FFh.</summary>
    public const int Order43C6 = 0x43C6;

    /// <summary>byte[4], reset to 1 by 000B, set to 0 by 1774.</summary>
    public const int Order45C0 = 0x45C0;

    /// <summary>byte[4] (starts right after DS:37AA), 150F:07C2 runs 0FD4 while = 1; reset to 0 by 000B.</summary>
    public const int Order37AB = 0x37AB;

    /// <summary>byte[4], order slot 37C8 (FFh = none); 150F:07C2 runs 0964 while ≠ FFh.</summary>
    public const int Order37C8 = 0x37C8;

    /// <summary>byte[4], set to 1 by 1774 when p takes up the threat of the current player.</summary>
    public const int Alerted = 0x0800;

    // ---- part 2 (150F:004C, 06E4 and the dispatcher 07C2 with its callees) ----

    /// <summary>byte[4], control bits of the computer for this battle frame (06E4 clears them): 1, 2 turn, 4 move, 8 board, 10h fire (tentative).</summary>
    public const int Control = 0x37C3;

    /// <summary>byte[4], y of the order slot <see cref="Order43C6"/> (x).</summary>
    public const int Order43CA = 0x43CA;

    /// <summary>byte[4], y of the order slot <see cref="Order3480"/> (x); written by 15F2.</summary>
    public const int Order3484 = 0x3484;

    /// <summary>byte[4], y of the order slot <see cref="Order48E4"/> (x); written by 15AB.</summary>
    public const int Order48E8 = 0x48E8;

    /// <summary>byte[4], 0DEC: the threat is in range and 4BBA[p] ≠ 0 (fire while the counter <see cref="Alerted"/> runs).</summary>
    public const int ThreatFire = 0x2DD0;

    /// <summary>byte[4], 0DEC: 1 when <see cref="ThreatFire"/> is 0 (move while the counter <see cref="Alerted"/> runs).</summary>
    public const int ThreatMove = 0x2DCC;

    /// <summary>word[4], field cell x of the robot (same offset as the shared battle state of lane zug).</summary>
    public const int RobotCellX = 0x4BE2;

    /// <summary>word[4], field cell y of the robot.</summary>
    public const int RobotCellY = 0x4BEA;

    /// <summary>word[4], robot x in tenths of a pixel.</summary>
    public const int RobotX10 = 0x375C;

    /// <summary>word[4], robot y in tenths of a pixel.</summary>
    public const int RobotY10 = 0x3764;

    /// <summary>word[4], facing of the robot 0…0Fh.</summary>
    public const int RobotDirection = 0x43E6;

    /// <summary>word[4], shot state (0 none).</summary>
    public const int ShotState = 0x2EA8;

    /// <summary>word[4], laser cooldown (0 ready).</summary>
    public const int LaserCooldown = 0x3CE8;

    /// <summary>dword[4], frame counter of the robot (compared with 1, 25 and 50 here).</summary>
    public const int Robot3C98 = 0x3C98;

    /// <summary>byte, bit PlayerBits[p] per robot still in the battle.</summary>
    public const int BattleAlive = 0x3488;

    /// <summary>word, counter of the battle loop (06E4: new target choice when divisible by 50).</summary>
    public const int BattleCountdown = 0x3D1A;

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
