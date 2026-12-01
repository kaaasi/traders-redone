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
}
