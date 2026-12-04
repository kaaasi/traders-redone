using Traders.App;
using Traders.Core.Menus;
using Traders.Core.State;
using Traders.Tests.Menus;
using Traders.RefEmu;
using Traders.RefEmu.Hardware;

namespace Traders.Tests.App;

/// <summary>
/// Joystick calibration of the host (#403, R12P5-4): the original without a joystick cannot calibrate – 27C6:00E6 waits for a
/// button (port 201h reads FFh, no button) or Esc, and Esc fails the calibration (AX = 1), so the joystick is not chosen. The
/// host has no joystick (F3 = A), hence <see cref="SaveFileHost.CalibrationFailed"/> must report a failure at every step.
/// </summary>
public class HostCalibrationDifferentialTests
{
    // [DIFFERENTIAL] 27C6:00E6
    [GameDataTheory]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void Calibration_without_a_joystick_fails_in_the_original_and_in_the_host(int stick, int step)
    {
        var p = OriginalProgram.BootToMainMenu(TestGameData.DosDir);
        p.Press(Scancodes.Escape, delay: 0.5);
        var (ax, _) = p.Call(0x27C6, 0x00E6, (ushort)stick, (ushort)step);
        Assert.Equal(1, ax);

        Assert.Equal(ax != 0, new SaveFileHost(TestGameData.DosDir).CalibrationFailed(stick, step));
    }

    // [DIFFERENTIAL] 27C6:00E6
    [GameDataFact]
    public void Calibration_without_a_joystick_does_not_end_in_the_original_without_a_button_or_escape()
    {
        var p = OriginalProgram.BootToMainMenu(TestGameData.DosDir);
        var e = Assert.Throws<Traders.RefEmu.Cpu.EmulationException>(() => p.CallWithBudget(2_000_000, 0x27C6, 0x00E6, 1, 0));
        Assert.StartsWith(OriginalProgram.BudgetMessage, e.Message);
    }

    /// <summary>
    /// [DIFFERENTIAL] 192D:197F, 192D:1B90 – a human player picks joystick 1 (F1 on device 5), the calibration fails, the controls
    /// menu comes back, the player picks device 2 and leaves. Original: 27C6:00E6 answers "failed" once (as shown by the probe
    /// above); port: the host's own answer. Data segment, frames, random() and calibration calls must agree, and the joystick
    /// is not chosen at the end.
    /// </summary>
    [GameDataFact]
    public void Host_without_a_joystick_returns_to_the_controls_menu_like_the_original()
    {
        var h = new MenuHarness();
        var input = h.WithTexts(h.Initial());
        input.Set(DgroupLayout.RandomSeed, 0x12345678u);
        for (int i = 0; i < 4; i++) input.Set(DgroupLayout.ControlDevice + i, (sbyte)3);
        input.Set(DgroupLayout.ControlDevice + 0, (sbyte)5);
        input.Set(DgroupLayout.IsComputer + 0, (byte)0); // player 1 is human
        // main menu RETURN, controls: F1 (joystick 1), RETURN (calibration fails), F1 F1 (device 2), RETURN
        var keys = KeyScript.Sequence(60, 180, 3, MenuKeys.Enter, MenuKeys.F1, MenuKeys.Enter, MenuKeys.F1, MenuKeys.F1,
            MenuKeys.Enter);

        h.CalibrationFailures.Clear();
        h.CalibrationFailures.Enqueue(true);
        var original = h.RunOriginal(new Dgroup((byte[])input.Bytes.Clone()), 0x0007, keys.At);

        var port = MenuHarness.RunPort(input, keys.At, new SaveFileHost(TestGameData.DosDir));

        Assert.True((original.Ax & 0xFF) == port.Runner.Menu.Result, "AL");
        Assert.Equal(original.Frames, port.Runner.LastFrame);
        MenuHarness.AssertSameDs(original.DataSegment, port.State, "no joystick");
        Assert.Equal(original.Draws, port.Runner.Menu.RandomCalls);
        var calibrations = port.Runner.Menu.Events.Where(e => e.Kind == MenuEventKind.Calibration).Select(e => (e.A, e.B, e.C)).ToList();
        Assert.Equal([(1, 0, 1)], calibrations);
        Assert.Equal(1, original.Calls.Count(c => c.Seg == 0x27C6));
        Assert.Equal(2, port.State.S8(DgroupLayout.ControlDevice + 0)); // joystick not chosen
    }
}
