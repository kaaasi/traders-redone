using Traders.Core;
using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.Robots.Phase;
using Traders.Core.State;
using Traders.RefEmu;
using L = Traders.Core.State.DgroupLayout;

namespace Traders.Tests.Robots.Phase;

/// <summary>
/// The condition of call 18, 1C68:000E–0025 (lane roboter part 1, R10PL-3; finding docs/routines/1C68_000B_roboterphase.md):
/// the original's 1C68:000B is called in the RefEmu on the loaded program with the switch DS:411A, the cycle DS:08EC and the
/// week DS:4B9A set; its purchase 1C68:00A5 is replaced by a far return that notes the call, and 006B by <c>mov al,0; retf</c>,
/// so the call ends right behind the decision whether the purchase runs. The port's <see cref="RobotPhaseStep.ReturnsAtOnce"/>
/// must agree; where the phase returns at once, the port's step must finish in the frame it starts as call 18 of a
/// <see cref="PhaseMachine"/> without a frame, a random draw or a byte changed, and the original leaves the whole data
/// segment (with DS:10D2) unchanged as well. Expected values come only from the RefEmu.
/// </summary>
public class RobotPhaseConditionDifferentialTests
{
    private const ushort Seg = 0x1C68, Purchase = 0x00A5, Decision = 0x006B;

    /// <summary>Weeks: ordinary, negative and the 16-bit edges (8000h only with cycles other than −1: idiv overflows).</summary>
    private static readonly short[] Weeks =
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13, -1, -2, -3, -4, -6, 0x7FFF, 0x7FFE, -0x7FFF, -0x7FFE, -0x7FFD, short.MinValue];

    /// <summary>Cycles as bytes: the menu's 1–4 and bytes that are negative after <c>cbw</c>.</summary>
    private static readonly byte[] Cycles = [1, 2, 3, 4, 5, 0x7F, 0x80, 0xFF, 0xFE, 0xFD, 0xFC];

    private static readonly byte[] Switches = [0, 1, 2, 0x80, 0xFF];

    private static readonly Lazy<OriginalProgram> Program = new(() =>
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        ushort s = p.Segment(Seg);
        p.Machine.AddCodeHook(s, Purchase, _ => _purchaseCalls++);
        p.Machine.Mem.Write8(s, Purchase, 0xCB); // retf
        p.Machine.Mem.Write8(s, Decision, 0xB0); // mov al,0
        p.Machine.Mem.Write8(s, (ushort)(Decision + 1), 0x00);
        p.Machine.Mem.Write8(s, (ushort)(Decision + 2), 0xCB); // retf
        return p;
    });

    private static int _purchaseCalls;

    /// <summary>The original on the given values: true if it called the purchase; its data segment afterwards.</summary>
    private static (bool Purchased, byte[] After, byte[] Before) Original(byte battle, byte cycle, short week)
    {
        var p = Program.Value;
        p.WriteByte(L.RobotBattle, battle);
        p.WriteByte(L.RobotCycle, cycle);
        p.WriteWord(L.Week, unchecked((ushort)week));
        p.WriteDword(L.RandomSeed, 0x1234_5678);
        var before = p.DataSegment()[..L.Size];
        int calls = _purchaseCalls;
        p.CallWithBudget(100_000, Seg, 0x000B);
        return (_purchaseCalls != calls, p.DataSegment()[..L.Size], before);
    }

    // [DIFFERENTIAL] 1C68:000B
    [GameDataFact]
    public void Condition_matches_the_original_on_switch_cycle_and_week_edges()
    {
        int cases = 0, returned = 0;
        lock (Program)
        {
            foreach (byte battle in Switches)
            foreach (byte cycle in Cycles)
            foreach (short week in Weeks)
            {
                if (battle != 0 && week == short.MinValue && cycle == 0xFF) continue; // idiv overflow (INT 0) in both
                var (purchased, after, before) = Original(battle, cycle, week);
                var d = new Dgroup((byte[])before.Clone());
                bool port = RobotPhaseStep.ReturnsAtOnce(d);
                string label = $"411A={battle:X2} 08EC={cycle:X2} 4B9A={unchecked((ushort)week):X4}";
                Assert.True(port == !purchased, $"{label}: original {(purchased ? "calls the purchase" : "returns")}, port {(port ? "returns" : "buys")}");
                cases++;
                if (!port) continue;
                returned++;
                Assert.True(before.AsSpan().SequenceEqual(after), $"{label}: the original changed the data segment");
                AssertPortReturnsInItsFirstFrame(d, label);
                Assert.True(before.AsSpan().SequenceEqual(d.Bytes), $"{label}: the port changed the data segment");
            }
        }
        Assert.Equal(Switches.Length * Cycles.Length * Weeks.Length - (Switches.Length - 1), cases);
        Assert.InRange(returned, cases / 2, cases - 1);
    }

    /// <summary>
    /// R10PL-3: week 8001h with cycle 3 leaves remainder −1 with the sign (the phase returns), 0 without it (the purchase would
    /// run); weeks ≥ 0 with cycles 1–4 cannot tell <c>div</c> from <c>idiv</c>, so this case is the counter-check.
    /// </summary>
    // [DIFFERENTIAL] 1C68:000B
    [GameDataFact]
    public void Signed_remainder_decides_week_8001h_with_cycle_3()
    {
        lock (Program)
        {
            var (purchased, _, before) = Original(1, 3, unchecked((short)0x8001));
            Assert.False(purchased, "the original buys in week 8001h with cycle 3");
            Assert.Equal(0, (ushort)0x8001 % 3); // an unsigned remainder would let the purchase run
            Assert.True(RobotPhaseStep.ReturnsAtOnce(new Dgroup(before)));
            var (buys, _, _) = Original(1, 3, -3); // FFFDh: signed −3 is a multiple, unsigned 65533 is not
            Assert.True(buys, "the original does not buy in week FFFDh with cycle 3");
            Assert.False(RobotPhaseStep.ReturnsAtOnce(new Dgroup(before).With(L.Week, -3)));
        }
    }

    /// <summary>The step as call 18 of a machine: finished in the frame it starts, nothing drawn, no frame counted.</summary>
    private static void AssertPortReturnsInItsFirstFrame(Dgroup d, string label)
    {
        var step = new RobotPhaseStep(KeyboardOnlyDevices.Instance, RobotPhaseOutputs.None, _ => default);
        var random = new OriginalRandom(new RecordedClock([]), d.U32(L.RandomSeed));
        var machine = new PhaseMachine(d, random, new Dictionary<int, IWeekStepHandler> { [WeekSteps.RobotCall] = step },
            nextStep: WeekSteps.RobotCall);
        machine.Advance(new PhaseTick(0));
        var events = machine.DrainEvents();
        Assert.Contains(events, e => e is { Kind: PhaseEventKind.StepFinished, Step: WeekSteps.RobotCall, Frame: 0 });
        Assert.True(step.Frames == 0 && step.Parts.Count == 0 && step.Played == 0 && random.Calls == 0, $"{label}: the port ran a part");
    }
}

file static class DgroupWith
{
    public static Dgroup With(this Dgroup d, int offset, short value)
    {
        var copy = new Dgroup((byte[])d.Bytes.Clone());
        copy.Set(offset, value);
        return copy;
    }
}
