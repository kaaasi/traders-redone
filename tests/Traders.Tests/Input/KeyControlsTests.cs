using Traders.Core;
using Traders.Core.Input;
using Traders.Core.Menus;
using Traders.Core.State;
using Traders.Tests.Menus;

namespace Traders.Tests.Input;

/// <summary>
/// The two key controls and what becomes of the other control types (#536), a deliberate deviation without a counterpart in the original.
/// Counter-checks, red: computer players changed too, the default keys exchanged, a type above 5 or below 0 left as it is.
/// </summary>
public class KeyControlsTests
{
    [Fact]
    public void Humans_without_keys_get_them_and_everybody_else_keeps_the_type()
    {
        for (int type = sbyte.MinValue; type <= sbyte.MaxValue; type++)
            foreach (byte computer in new byte[] { 0, 1, 2 }) // 0E9E:0035 takes everything but 1 for a human
            {
                var d = new Dgroup(new byte[DgroupLayout.Size]);
                for (int p = 0; p < 4; p++)
                {
                    d.Set(DgroupLayout.ControlDevice + p, (sbyte)type);
                    d.Set(DgroupLayout.IsComputer + p, computer);
                }
                var one = new Dgroup((byte[])d.Bytes.Clone());
                KeyControls.Require(one, 2);
                KeyControls.Require(d);
                bool stays = computer == 1 || type is 3 or 4;
                for (int p = 0; p < 4; p++)
                {
                    int keys = p is 0 or 2 ? 4 : 3;
                    Assert.Equal(stays ? type : keys, d.S8(DgroupLayout.ControlDevice + p));
                    Assert.Equal(stays || p != 2 ? type : keys, one.S8(DgroupLayout.ControlDevice + p));
                }
            }
        Assert.Equal((4, 3), (KeyControls.Next(3), KeyControls.Next(4)));
    }

    /// <summary>Outside the menu nothing changes the type; a human with one that is not ported does nothing, whatever is held.</summary>
    [Fact]
    public void The_reader_gives_no_bits_for_a_type_that_is_not_ported()
    {
        var d = new Dgroup(new byte[DgroupLayout.Size]);
        for (int k = 0; k < 0x80; k++) d.Set(ControlReader.KeyTable + k, (byte)1);
        foreach (sbyte type in new sbyte[] { 0, 1, 2, 5, 6, -1, sbyte.MinValue })
        {
            d.Set(ControlReader.ControlType, type);
            d.Set(ControlReader.Bits, (byte)0xAA);
            ControlReader.ReadActions(d);
            Assert.Equal((0, -1), (d.U8(ControlReader.Bits), d.S8(ControlReader.Action)));
        }
    }

    /// <summary>Start values: humans that enter the main menu with a type that is not ported have keys from its first frame on. Counter-check, red: no change there.</summary>
    [Fact]
    public void The_main_menu_begins_with_keys_for_every_human()
    {
        var d = new Dgroup(new byte[DgroupLayout.Size]);
        foreach (var (p, type) in new[] { (0, 5), (1, 2), (2, 0), (3, 1) }) d.Set(DgroupLayout.ControlDevice + p, (sbyte)type);
        d.Set(DgroupLayout.IsComputer + 3, (byte)1);
        new MenuRunner(d, new OriginalRandom(new RecordedClock([]), 1), new ScriptedMenuHost()).Start();
        Assert.Equal(new sbyte[] { 4, 3, 4, 1 }, Enumerable.Range(0, 4).Select(p => d.S8(DgroupLayout.ControlDevice + p)));
    }
}
