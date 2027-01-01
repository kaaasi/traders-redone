using Traders.Core.Input;
using Traders.Core.State;
using C = Traders.Core.Input.ControlReader;

namespace Traders.Tests.Input;

/// <summary>
/// Differential tests of the control reader 0E9E (finding docs/routines/0E9E_000E_steuerung.md): the same data segment goes into the
/// original (RefEmu, LoadOnly, direct calls) and the port; the whole data segment and the random state must be equal afterwards. The
/// control types joystick, mouse and parallel port are not ported (<see cref="KeyControls"/>).
/// </summary>
public class ControlReaderDifferentialTests
{
    private const ushort Seg = 0x0E9E;

    private static readonly byte[] RelevantKeys = [0x2C, 0x2D, 0x10, 0x1E, 0x39, 0x48, 0x4B, 0x4D, 0x50, 0x52, 0x7E, 0x0E, 0x1C];
    private static readonly uint[] Delays = [0, 0, 1, 2, 5, 100_000, 0x10000, 0xFFFF_FFFF, 0x8000_0000, 0x7FFF_FFFF];

    /// <summary>Random but valid case: every field the routines read, players with both key controls and with types the original does not know.</summary>
    private static void Arrange(ControlHarness h, Random r, bool playerIndexInRange = false)
    {
        h.Reset();
        byte[] types = [3, 4, 3, 4, 3, 4, 6, 0xFF, 0x80];
        for (int i = 0; i < 4; i++)
        {
            h.WriteByte(C.IsComputer + i, (byte)(r.Next(5) switch { 0 or 1 => 0, 2 or 3 => 1, _ => 2 }));
            h.WriteByte(C.ControlType + i, types[r.Next(types.Length)]);
            h.WriteByte(C.Bits + i, (byte)r.Next(256));
            h.WriteDword(C.MoveDelay + 4 * i, Delays[r.Next(Delays.Length)]);
            h.WriteDword(C.FireDelay + 4 * i, Delays[r.Next(Delays.Length)]);
            foreach (int f in new[] { C.FlagRight, C.FlagLeft, C.FlagUp, C.FlagDown, C.FlagFire, C.Action })
                h.WriteByte(f + i, (byte)r.Next(256));
        }
        for (int k = 0; k < 0x80; k++) h.WriteByte(C.KeyTable + k, 0);
        foreach (byte k in RelevantKeys)
            if (r.Next(3) == 0) h.WriteByte(C.KeyTable + k, r.Next(4) == 0 ? (byte)0x80 : (byte)1);
        h.WriteWord(C.PlayerIndex, playerIndexInRange ? (ushort)r.Next(4) : (ushort)r.Next(65536));
    }

    // [DIFFERENTIAL] 0E9E:0035
    [GameDataFact]
    public void Read_bits_matches_the_original_for_both_key_controls()
    {
        var h = new ControlHarness();
        var r = new Random(0x0035);
        for (int n = 0; n < 400; n++)
        {
            Arrange(h, r);
            h.Compare($"0035 case {n}", Seg, 0x0035, C.ReadBits);
        }
    }

    // [DIFFERENTIAL] 0E9E:000E
    // [DIFFERENTIAL] 0E9E:0264
    // [DIFFERENTIAL] 0E9E:0312
    [GameDataFact]
    public void Read_all_matches_the_original_with_delays_and_flags()
    {
        var h = new ControlHarness();
        var r = new Random(0x000E);
        for (int n = 0; n < 300; n++)
        {
            Arrange(h, r);
            h.Compare($"000E case {n}", Seg, 0x000E, C.ReadAll);
        }
    }

    // [DIFFERENTIAL] 0E9E:037A
    [GameDataFact]
    public void Read_actions_matches_the_original()
    {
        var h = new ControlHarness();
        var r = new Random(0x037A);
        for (int n = 0; n < 300; n++)
        {
            Arrange(h, r);
            h.Compare($"037A case {n}", Seg, 0x037A, C.ReadActions);
        }
    }

    [GameDataFact]
    public void Single_flag_routines_match_the_original_for_each_player()
    {
        var h = new ControlHarness();
        var r = new Random(0x0264);
        for (int n = 0; n < 200; n++)
        {
            Arrange(h, r, playerIndexInRange: true);
            h.Compare($"0264 case {n}", Seg, 0x0264, C.UpdateMoveFlags);
            Arrange(h, r, playerIndexInRange: true);
            h.Compare($"0312 case {n}", Seg, 0x0312, C.UpdateFireFlag);
        }
    }

    /// <summary>Repeated calls with held and released keys: delays count across calls exactly as in the original.</summary>
    [GameDataFact]
    public void Repeated_reads_keep_delays_in_step_with_the_original()
    {
        var h = new ControlHarness();
        var r = new Random(0x37A2);
        h.Reset();
        Arrange(h, r);
        for (int i = 0; i < 4; i++) h.WriteByte(C.IsComputer + i, (byte)(i == 3 ? 1 : 0));
        h.WriteByte(C.ControlType + 0, 4);
        h.WriteByte(C.ControlType + 1, 3);
        h.WriteByte(C.ControlType + 2, 4);
        h.WriteDword(C.MoveDelay + 4, 3);
        h.WriteDword(C.MoveDelay + 12, 4);
        for (int frame = 0; frame < 40; frame++)
        {
            for (int k = 0; k < 0x80; k++) h.WriteByte(C.KeyTable + k, 0);
            foreach (byte k in RelevantKeys)
                if (r.Next(2) == 0) h.WriteByte(C.KeyTable + k, 1);
            h.Compare($"frame {frame}", Seg, 0x037A, C.ReadActions);
        }
    }

    [GameDataFact]
    public void Result_reports_the_state_the_original_leaves()
    {
        var h = new ControlHarness();
        h.Reset();
        for (int i = 0; i < 4; i++) h.WriteByte(C.IsComputer + i, (byte)(i == 1 ? 0 : 1));
        h.WriteByte(C.ControlType + 1, 4);
        h.WriteByte(C.KeyTable + 0x48, 1);
        h.WriteByte(C.KeyTable + 0x4D, 1);
        h.Compare("result", Seg, 0x037A, C.ReadActions);
        var ds = new Dgroup(h.Program.DataSegment());
        Assert.Equal(new PlayerControl(1, ControlBits.Up | ControlBits.Right, true, false, true, false, false, ControlAction.Up),
            C.Result(ds, 1));
        Assert.Equal(ControlAction.None, C.Result(ds, 0).Action);
    }
}
