using Traders.Assets;

namespace Traders.Audio.Music;

/// <summary>
/// Recording of a <see cref="MusicTimetable"/> (#475): the driver itself plays a piece once without output, the table keeps
/// what the game's thread needs of every call of the timer handler. Nothing of the driver's instruction counts is repeated here.
/// </summary>
public sealed partial class FxMusicDriver
{
    /// <summary>A copy for one tick: own data segment, the pattern buffers (only read by the tick) shared, no output.</summary>
    private FxMusicDriver(FxMusicDriver from)
    {
        _openFile = from._openFile;
        from._ds.CopyTo(_ds, 0);
        from._buffers.CopyTo(_buffers, 0);
        TimerActive = from.TimerActive;
    }

    /// <summary>
    /// Plays <paramref name="file"/> as 218B:0094 starts it (load, repeat, fade step, fade in, play) in a driver of its own and
    /// records every tick up to the end of the piece or up to the first state that recurs. Start state: sub-tick
    /// <paramref name="subTick"/> and no note known; where a tick's instructions depend on a note left over from before the
    /// start, the table gets the difference for every such note (<see cref="MusicTimetable.Remainder"/>). Null: no such file.
    /// </summary>
    public static MusicTimetable? Record(FxDriverImage image, Func<string, byte[]?> openFile, string file, bool repeat, int fadeStep,
        int subTick)
    {
        var d = new FxMusicDriver(image, openFile);
        if (openFile(file.Contains('.') ? file : file + ".CMF") is null) return null;
        d.Install();
        d.Call(0x06);
        d.Call(0x05);
        d.Call(0x00, fileName: file);
        d.Call(0x18, (ushort)(repeat ? 1 : 0));
        d.Call(0x1B, (ushort)fadeStep);
        d.Call(0x1A);
        d.SetW(SubTick, subTick);
        d.Call(0x01);
        for (int v = 0; v < MusicTimetable.Voices; v++) d.SetB(Note + v, 0);

        bool[] known = new bool[MusicTimetable.Voices], used = new bool[MusicTimetable.Voices];
        var instructions = new List<int>();
        var after = new List<byte>();
        var remainders = new List<MusicTimetable.Remainder>();
        var seen = new Dictionary<string, int>();
        int loop = -1;
        while (d.TimerActive)
        {
            // the handler itself goes back to position 0, so after the first pass this is true from the second sub-tick on
            if (d.W(OrderPos) == 0 && d.W(Row) == 0)
            {
                // the rest of the run depends only on the driver's variables: the same ones again, the same ticks again
                string state = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(d._ds.AsSpan(0, 0x1600)));
                if (seen.TryGetValue(state, out loop)) break;
                seen[state] = instructions.Count;
                loop = -1;
            }
            bool uses = false;
            for (int v = 0; v < known.Length; v++) uses |= used[v] = !known[v] && d.NoteInRow(v);
            var before = uses ? new FxMusicDriver(d) : d;
            d.Tick(instructions.Count);
            for (int v = 0; v < known.Length; v++)
                if (used[v]) known[v] = Remainders(before, d, v, instructions.Count, remainders);
            instructions.Add((int)d.TickInstructions);
            after.Add(d.B(SubTick));
            for (int v = 0; v < known.Length; v++) after.Add(known[v] ? d.B(Note + v) : MusicTimetable.Unknown);
        }
        return new MusicTimetable(instructions.ToArray(), after.ToArray(), loop, d.Perc, remainders);
    }

    /// <summary>True when the current row may use the note of <paramref name="voice"/>: a note in its channel; voice 8 also for the
    /// drums, which share its pitch.</summary>
    private bool NoteInRow(int voice)
    {
        // the handler takes the pattern itself; past the order it ends the piece or starts over at position 0
        int pattern = W(Orders + 2 * W(OrderPos));
        if (pattern >= 0x40) pattern = W(Orders);
        if (pattern >= BufferCount) return false;
        for (int ch = Perc && voice >= 7 ? 6 : voice; ch < (Perc && voice >= 7 ? 0x0B : voice + 1); ch++)
            if (_buffers[pattern][W(Row) * 0x30 + ch * 4] > 0x0B) return true;
        return false;
    }

    /// <summary>
    /// Repeats the tick after <paramref name="before"/> with every note voice <paramref name="v"/> may have kept from before the start
    /// and adds the differences in instructions to those of <paramref name="tick"/> (note 0). True when the tick set the note anew.
    /// </summary>
    private static bool Remainders(FxMusicDriver before, FxMusicDriver tick, int v, int at, List<MusicTimetable.Remainder> list)
    {
        var differences = new int[0x80];
        bool set = true;
        for (int note = 0; note < differences.Length; note++)
        {
            var d = new FxMusicDriver(before);
            d.SetB(Note + v, note);
            d.Tick(at);
            differences[note] = (int)(d.TickInstructions - tick.TickInstructions);
            set &= d.B(Note + v) == tick.B(Note + v);
        }
        if (differences.Any(x => x != 0)) list.Add(new(at, v, differences));
        return set;
    }
}
