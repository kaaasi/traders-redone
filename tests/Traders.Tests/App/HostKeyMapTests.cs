using Microsoft.Xna.Framework.Input;
using Traders.App.Input;
using Traders.RefEmu.Hardware;
using P = Traders.App.Input.KeyPosition;

namespace Traders.Tests.App;

/// <summary>Host key map and edge detection (no original routine involved; set-1 codes as in the RefEmu input scripts).</summary>
public class HostKeyMapTests
{
    [Fact]
    public void Keys_used_by_the_original_map_to_its_scancodes()
    {
        Assert.Equal([Scancodes.Enter], HostKeyMap.Bytes(P.Enter, true));
        Assert.Equal([Scancodes.Escape], HostKeyMap.Bytes(P.Escape, true));
        Assert.Equal([Scancodes.Space], HostKeyMap.Bytes(P.Space, true));
        Assert.Equal([(byte)(Scancodes.Space | 0x80)], HostKeyMap.Bytes(P.Space, false));
        for (int n = 1; n <= 10; n++) Assert.Equal([Scancodes.F(n)], HostKeyMap.Bytes(P.F1 + (n - 1), true));
        for (int d = 0; d <= 9; d++) Assert.Equal([Scancodes.Digit(d)], HostKeyMap.Bytes(d == 0 ? P.Digit0 : P.Digit1 + (d - 1), true));
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ") Assert.Equal([Scancodes.Letter(c)], HostKeyMap.Bytes(P.A + (c - 'A'), true));
    }

    [Fact]
    public void Cursor_block_is_extended_and_shares_the_keypad_codes()
    {
        Assert.Equal([0xE0, Scancodes.Up], HostKeyMap.Bytes(P.Up, true));
        Assert.Equal([0xE0, (byte)(Scancodes.Up | 0x80)], HostKeyMap.Bytes(P.Up, false));
        Assert.Equal([Scancodes.Up], HostKeyMap.Bytes(P.Keypad8, true));
        Assert.Equal([0xE0, 0x52], HostKeyMap.Bytes(P.Insert, true));
        Assert.Equal([0x52], HostKeyMap.Bytes(P.Keypad0, true));
        Assert.Equal([0xE0, 0x1C], HostKeyMap.Bytes(P.KeypadEnter, true));
        Assert.Equal([0xE0, 0x1D], HostKeyMap.Bytes(P.RightControl, true));
        Assert.Empty(HostKeyMap.Bytes(P.LeftWindows, true));
        Assert.Empty(HostKeyMap.Bytes(P.F12, true));
    }

    /// <summary>
    /// On a US keyboard every key the host knew by label until #490 still sends the same bytes by its place. New are only the keypad's Enter and
    /// decimal point as keys of their own (MonoGame gave them the labels of others) and the second place number of code 2Bh.
    /// </summary>
    [Fact]
    public void On_a_US_keyboard_every_key_sends_what_it_sent_by_label()
    {
        foreach (var (label, code) in UsKeyboard.Before490)
        {
            var place = UsKeyboard.Places[label];
            Assert.True(HostKeyMap.TryGetScancode(place, out byte make, out bool extended), $"{label}: not mapped");
            Assert.True(code == ((extended ? 0xE000 : 0) | make), $"{label}: {(extended ? "E0 " : "")}{make:X2} instead of {code:X4}");
        }
        Assert.Equal([P.IsoHash, P.KeypadEnter, P.KeypadDecimal], HostKeyMap.MappedKeys.Except(UsKeyboard.Before490.Keys.Select(k => UsKeyboard.Places[k])).Order());
    }

    /// <summary>
    /// SDL's numbers of the places and the codes a PC keyboard sends there, by the labels of a German keyboard: Y and Z have changed places, and the keys
    /// with umlauts, the sharp s, the accents and &lt; send codes too. The numbers are written out (USB HID usage table, keyboard page), so that a
    /// wrong one in <see cref="KeyPosition"/> shows. Counter-checks, red: 2Ch and 15h exchanged, 56h left out, two places exchanged in the enum.
    /// </summary>
    [Theory]
    [InlineData("Q", 20, 0x10)]
    [InlineData("A", 4, 0x1E)]
    [InlineData("Y", 29, 0x2C)] // player 2 left, next to X
    [InlineData("X", 27, 0x2D)]
    [InlineData("Leertaste", 44, 0x39)]
    [InlineData("Z", 28, 0x15)]
    [InlineData("Ü", 47, 0x1A)]
    [InlineData("+", 48, 0x1B)]
    [InlineData("Ö", 51, 0x27)]
    [InlineData("Ä", 52, 0x28)]
    [InlineData("^", 53, 0x29)]
    [InlineData("#", 49, 0x2B)]
    [InlineData("# (ISO-Nummer)", 50, 0x2B)]
    [InlineData("ß", 45, 0x0C)]
    [InlineData("´", 46, 0x0D)]
    [InlineData("-", 56, 0x35)]
    [InlineData("<", 100, 0x56)]
    [InlineData("P", 19, 0x19)]
    [InlineData("Eingabe", 40, 0x1C)]
    [InlineData("Rücktaste", 42, 0x0E)]
    [InlineData("Esc", 41, 0x01)]
    [InlineData("F1", 58, 0x3B)]
    [InlineData("F10", 67, 0x44)]
    [InlineData("Einfg", 73, 0xE052)]
    [InlineData("Pfeil rechts", 79, 0xE04D)]
    [InlineData("Pfeil links", 80, 0xE04B)]
    [InlineData("Pfeil runter", 81, 0xE050)]
    [InlineData("Pfeil hoch", 82, 0xE048)]
    [InlineData("Num", 83, 0x45)]
    [InlineData("Ziffernblock -", 86, 0x4A)]
    [InlineData("Ziffernblock +", 87, 0x4E)]
    [InlineData("Ziffernblock Eingabe", 88, 0xE01C)]
    [InlineData("Ziffernblock 7", 95, 0x47)]
    [InlineData("Ziffernblock 0", 98, 0x52)]
    [InlineData("Ziffernblock ,", 99, 0x53)]
    [InlineData("Alt Gr", 230, 0xE038)]
    public void Keys_of_a_German_keyboard_send_the_codes_of_their_places(string label, int sdl, int code)
    {
        Assert.True(HostKeyMap.TryGetScancode((P)sdl, out byte make, out bool extended), label);
        Assert.Equal(code, (extended ? 0xE000 : 0) | make);
    }

    [Fact]
    public void Every_mapped_key_has_a_make_code_below_80h_and_a_unique_code_extended_pair()
    {
        var seen = new HashSet<(byte, bool)>();
        foreach (var k in HostKeyMap.MappedKeys.Except([P.IsoHash, P.KeypadDecimal])) // second numbers of 2Bh and 53h
        {
            Assert.True(HostKeyMap.TryGetScancode(k, out byte code, out bool ext));
            Assert.InRange(code, 0x01, 0x7F);
            Assert.True(seen.Add((code, ext)), $"{k}: {code:X2} twice");
        }
    }

    [Fact]
    public void Edges_send_breaks_before_makes_and_nothing_for_held_keys()
    {
        var e = new KeyboardEdges();
        var b = new List<byte>();
        e.Update([P.Up, P.A, P.LeftWindows], b);
        Assert.Equal([0x1E, 0xE0, 0x48], b); // ordered by the number of the place: A (4) before Up (82)
        b.Clear();
        e.Update([P.A, P.Up], b);
        Assert.Empty(b);
        e.Update([P.Up, P.Space], b);
        Assert.Equal([0x9E, 0x39], b);
        b.Clear();
        e.ReleaseAll(b);
        Assert.Equal([0x39 | 0x80, 0xE0, 0xC8], b);   // Space (44) before Up (82)
        Assert.Empty(e.Held);
    }

    [Fact]
    public void Table_follows_held_keys_and_the_prefix_clears_key_60h()
    {
        var e = new KeyboardEdges();
        var t = new KeyStateTable();
        var b = new List<byte>();
        t.Receive(0x60);
        e.Update([P.Up, P.LeftShift], b);
        t.Receive(b.ToArray());
        Assert.True(t.IsDown(0x48) && t.IsDown(0x2A) && !t.IsDown(0x60));
        Assert.Equal(3, t.MakeCount);
        b.Clear();
        e.Update([P.LeftShift], b);
        t.Receive(b.ToArray());
        Assert.False(t.IsDown(0x48));
        Assert.Equal(0x2A, t.LastMake); // Left Shift (225) came after Up (82)
    }

    [Fact]
    public void Copy_into_a_data_segment_uses_the_original_offsets()
    {
        var t = new KeyStateTable();
        t.Receive([0x1C, 0x39, 0x9C]);
        var ds = new byte[0x10000];
        t.CopyTo(ds);
        Assert.Equal(0, ds[0x3D47 + 0x1C]);
        Assert.Equal(1, ds[0x3D47 + 0x39]);
        Assert.Equal(0x39, ds[0x1158]);
        Assert.Equal(2, ds[0x115D]);
        Assert.Throws<ArgumentException>(() => t.Load(new byte[10], 0, 0));
    }
}
