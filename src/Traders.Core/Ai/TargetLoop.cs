using Traders.Core.Field;
using Traders.Core.State;

namespace Traders.Core.Ai;

/// <summary>
/// Ends the endless walk of a computer's figure on the field (#554, finding docs/routines/135D_000E_computerzug.md, section
/// "Endloses Pendeln"). 135D:000E chooses the target anew at every step, among equally good fields the nearest. An HQ blocks the
/// way up from it and down onto it, so 135D:04F5 steps aside; from there another field can be the nearest, and if an HQ blocks
/// that way too, the figure steps back – for ever, as the choice depends on nothing but the field and the figure's place.
/// <para>
/// The loop is proved, not guessed from a time: a figure that comes to a place where it has been since anything last changed
/// will repeat its walk. Once that holds for every figure still playing (a human could still change the field) and moves cost no
/// time (else the time ends the walk), nothing can ever happen again. Only then the figure keeps the target the original has
/// just chosen for it until it has acted or the field has changed. A walk to a fixed target always arrives: beside
/// an HQ that blocks there is never a second one, so after one step aside the way up or down is free. (HQs side by side, possible since
/// #556, do not block: <see cref="HqAnywhere"/>.)
/// </para>
/// Every phase that ends in the original therefore runs unchanged: state, random numbers, output and computing time.
/// </summary>
// [APPROX] 135D:04F5 – korrigierter Fehler des Originals, Nutzer 01.01.2027 (#554): in the original the figure walks to and
// fro between two targets for ever, and the phase never ends.
public sealed class TargetLoop
{
    private const int Cells = 9 * 6;
    private const int Players = DgroupLayout.PlayerCount;

    private readonly byte[] _field = new byte[2 * Cells];  // owners and kinds the places below were seen with
    private readonly ulong[] _seen = new ulong[Players];   // places at which the figure chose, one bit per field
    private readonly bool[] _loops = new bool[Players];    // the figure has come to a place again
    private readonly (short X, short Y)?[] _held = new (short, short)?[Players];

    /// <summary>A new field round starts: nothing seen yet.</summary>
    public void Reset()
    {
        for (int p = 0; p < Players; p++) Forget(p);
    }

    /// <summary>
    /// After 135D:000E has chosen target and action of the computer at turn for its figure at (x, y): remembers the place and, in
    /// a proved loop, replaces the action by the one towards the held target.
    /// </summary>
    public void Chosen(Dgroup d, short x, short y)
    {
        int p = d.S8(DgroupLayout.ActivePlayer);
        if (SeeField(d)) Reset();
        bool walks = d.U8(Planting.Mode + p) is 2 or 3 or 5 && d.S8(FieldCursor.Action + p) is >= 0 and <= 3;
        bool free = d.U8(FieldCursor.NoTime) == 1 || d.U8(FieldCursor.TimeLimit) == 0;
        if (!walks || !free || !FieldGrid.Inside(d, x, y))
        {
            Forget(p); // the figure acts (its stock, candidates or mode change) or its time runs out
            return;
        }
        ulong place = 1UL << (x * 6 + y);
        if ((_seen[p] & place) != 0) _loops[p] = true;
        _seen[p] |= place;
        if (_held[p] is null && !AllLoop(d)) return;
        var target = _held[p] ??= PlantingAi.Target(d, p);
        PlantingAi.WalkTo(d, p, target.X, target.Y);
    }

    /// <summary>Every figure still playing belongs to a computer and repeats its walk.</summary>
    private bool AllLoop(Dgroup d)
    {
        for (int p = 0; p < Players; p++)
            if (d.U8(Planting.Mode + p) != 6 && (d.U8(DgroupLayout.IsComputer + p) != 1 || !_loops[p])) return false;
        return true;
    }

    /// <summary>Takes over the field's owners and kinds; true if one of them has changed.</summary>
    private bool SeeField(Dgroup d)
    {
        var owners = d.Bytes.AsSpan(FieldGrid.Owner, Cells);
        var kinds = d.Bytes.AsSpan(FieldGrid.Kind, Cells);
        if (owners.SequenceEqual(_field.AsSpan(0, Cells)) && kinds.SequenceEqual(_field.AsSpan(Cells))) return false;
        owners.CopyTo(_field);
        kinds.CopyTo(_field.AsSpan(Cells));
        return true;
    }

    private void Forget(int p)
    {
        _seen[p] = 0;
        _loops[p] = false;
        _held[p] = null;
    }
}
