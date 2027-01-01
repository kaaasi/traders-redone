using Traders.Core.Ai;
using Traders.Core.State;

namespace Traders.Core.Field;

/// <summary>
/// The first HQ of a player when no allowed place is left (#556, finding docs/routines/0609_0004_anbau.md, section "Kein Platz für
/// den Laden"). 0609:074D allows an HQ only on ground of quality 3 without an HQ beside it. On small fields the first players
/// can take the last such places. In the original the next one can then never build: a computer stands at an old target and fires for
/// ever, and the planting phase ends only when its oil does.
/// <para>
/// Only while no allowed place is left on the whole field, every free field will do, for computers and humans. Ground under an HQ
/// becomes quality 3, as the original itself does after the land was made anew (111D:0264); so harvest, pictures and the
/// computers' plans find the HQ they know. A field without any free place ends the turn of a player without an HQ for the week.
/// </para>
/// <para>
/// Two HQs can now stand side by side, which 074D rules out. An HQ blocks the way up from it and down onto it; of two side by side the
/// way round one leads to the other, and a computer's figure would step to and fro for ever. HQs side by side therefore do not block.
/// </para>
/// A field as the original knows it is played as before: there is an allowed place, or everybody has an HQ.
/// </summary>
// [APPROX] 0609:074D – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#556): in the original a player without an allowed
// place for the HQ can never build, and the planting phase need not end.
public static class HqAnywhere
{
    /// <summary>The rule for the field DS:2EB0/2F00: 0609:074D, or any free field when 074D allows none on the whole field.</summary>
    public static bool CanPlaceHq(Dgroup d) =>
        PlantingAiHelpers.CanPlant(d) || (!AnyAllowed(d) && IsFree(d, d.S8(DgroupLayout.LoopX), d.S8(DgroupLayout.LoopY)));

    /// <summary>0609:074D allows an HQ somewhere on the field.</summary>
    public static bool AnyAllowed(Dgroup d)
    {
        for (short x = 0; x < d.S16(FieldGrid.Columns); x++)
            for (short y = 0; y < d.S16(FieldGrid.Rows); y++)
                if (PlantingAiHelpers.CanPlant(d, x, y)) return true;
        return false;
    }

    /// <summary>A field inside the grid without an owner.</summary>
    public static bool IsFree(Dgroup d, short x, short y) =>
        FieldGrid.Inside(d, x, y) && d.S8(FieldGrid.Owner + Cell(x, y)) == -1;

    /// <summary>The player at turn has no HQ and there is no free field at all to build one on.</summary>
    public static bool NoPlaceLeft(Dgroup d)
    {
        if (d.U8(Planting.Mode + d.S8(FieldGrid.CurrentPlayer)) != 2) return false;
        for (short x = 0; x < d.S16(FieldGrid.Columns); x++)
            for (short y = 0; y < d.S16(FieldGrid.Rows); y++)
                if (IsFree(d, x, y)) return false;
        return true;
    }

    /// <summary>The HQ on field (x, y) blocks the way up from it and down onto it: unless another HQ stands beside it.</summary>
    public static bool Blocks(Dgroup d, short x, short y) => IsHq(d, x, y) && !IsHq(d, (short)(x - 1), y) && !IsHq(d, (short)(x + 1), y);

    /// <summary>
    /// After 135D:000E has chosen for the computer at turn: without an allowed place its target is the free field that the original's rating
    /// of 135D:00AC likes best.
    /// </summary>
    public static void ChooseTarget(Dgroup d)
    {
        if (d.U8(Planting.Mode + d.S8(FieldGrid.CurrentPlayer)) == 2 && !AnyAllowed(d)) PlantingAi.ChooseAnyFreeField(d);
    }

    /// <summary>After the choice: the way of the computer's figure at (x, y) to its target leads straight on where HQs side by side do not block.</summary>
    public static void StraightOn(Dgroup d, short x, short y)
    {
        int p = d.S8(FieldGrid.CurrentPlayer);
        if (d.U8(Planting.Mode + p) is not (2 or 3 or 5)) return;
        short ty = d.S16(PlantingAi.TargetY + 2 * p);
        if (ty > y && IsHq(d, x, (short)(y + 1)) && !Blocks(d, x, (short)(y + 1))) d.Set(FieldCursor.Action + p, (byte)3);
        else if (ty < y && IsHq(d, x, y) && !Blocks(d, x, y)) d.Set(FieldCursor.Action + p, (byte)2);
    }

    private static bool IsHq(Dgroup d, short x, short y) => FieldGrid.Inside(d, x, y) && d.S8(FieldGrid.Kind + Cell(x, y)) == 4;

    private static int Cell(short x, short y) => x * 6 + y;
}
