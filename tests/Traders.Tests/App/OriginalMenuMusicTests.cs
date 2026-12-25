using Traders.Core.Sound;
using Traders.RefEmu;
using Xunit.Abstractions;

namespace Traders.Tests.App;

/// <summary>
/// The music of the main menu in the original (#502), run with the resident FXDRIVER: what the first click does to it, and why the two cannot
/// sound together on one card.
/// </summary>
public class OriginalMenuMusicTests(ITestOutputHelper output)
{
    /// <summary>
    /// The intro still plays in the main menu. The first key that clicks (F1, player 1 human) ends it: 21A7:0054 sees DS:10A5 set, asks the driver
    /// (12h) and stops it (03h) before it queues the effect; DS:10A5 is 0 from then on, the driver's timer is not called again, and
    /// nothing in the menu starts a piece. The second click finds DS:10A5 clear and does not ask the driver any more. Music and click
    /// write the same operators and the same drum register of the one OPL2, so on one card the click would tear holes into the music.
    /// </summary>
    // [DIFFERENTIAL] 21A7:0054
    [GameDataFact]
    public void The_first_click_ends_the_music_and_both_need_the_same_registers()
    {
        var p = OriginalProgram.Start(TestGameData.DosDir, runFxDriver: true);
        var m = p.Machine;
        ushort entry = m.Mem.Read16(0, 0x64 * 4), driver = m.Mem.Read16(0, 0x64 * 4 + 2), effects = p.Segment(SoundControl.EffectsSegment);
        var calls = new List<string>();
        int ticks = 0;
        var music = new HashSet<int>();
        var clicks = new HashSet<int>();
        var previous = m.AdLib.RegisterWritten;
        m.AdLib.RegisterWritten = (register, value) =>
        {
            previous?.Invoke(register, value);
            if (m.Cpu.Cs == driver) music.Add(register);
            else if (m.Cpu.Cs == effects) clicks.Add(register);
        };
        m.AddCodeHook(driver, entry, mm => calls.Add($"int 64h {mm.Cpu.Ax:X2}"));
        m.AddCodeHook(driver, 0x1262, _ => ticks++);
        m.AddCodeHook(effects, 0x0750, mm => calls.Add($"effect {p.StackArgument(0):X2}"));

        m.RunFor(OriginalProgram.MainMenuTime + 2);
        Assert.Equal(1, p.ReadWord(SoundControl.MusicPlaying));
        calls.Clear();
        clicks.Clear();
        ticks = 0;
        music.Clear();
        m.RunFor(20);
        Assert.Empty(calls);
        Assert.InRange(ticks, 363, 366); // the music plays on in the untouched menu

        p.Press(0x3B);
        m.RunFor(1);
        Assert.Equal(["int 64h 12", "int 64h 03", "effect 02"], calls);
        Assert.Equal(0, p.ReadWord(SoundControl.MusicPlaying));
        ticks = 0;
        calls.Clear();
        m.RunFor(3);
        Assert.Equal(0, ticks);
        Assert.Empty(calls);
        p.Press(0x3C);
        m.RunFor(1);
        Assert.Equal(["effect 02"], calls);
        output.WriteLine($"registers of the music {Hex(music)}; of the click {Hex(clicks)}");
        // the click sets the levels of operators the music plays on, and BDh, which holds the music's drums
        int[] shared = [.. clicks.Intersect(music).Order()];
        Assert.Contains(0xBD, shared);
        Assert.True(shared.Count(r => r is >= 0x40 and <= 0x55) >= 8, Hex(shared));
    }

    private static string Hex(IEnumerable<int> registers) => string.Join(" ", registers.Order().Select(r => $"{r:X2}"));
}
