using Traders.Core.Input;
using Traders.Core.Phases;
using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Input;
using C = Traders.Core.Input.ControlReader;

namespace Traders.Tests.Timing;

/// <summary>
/// Computing time of the core's game logic (#429, finding docs/routines/0D73_00D3_rechenzeit.md): for random data segments the
/// instructions a routine of the core charges (<see cref="LogicCost"/>) equal those the original executes from its entry to its
/// return (RefEmu, hardware interrupts not counted, the test's call subtracted).
/// </summary>
public class LogicCostTests
{
    /// <summary>Instructions of a far call of the RefEmu from its entry to its return (calibrated on 21FD:0245 without pause, 6).</summary>
    internal static long Count(OriginalProgram p, ushort segment, ushort offset, ushort[] args)
    {
        long Raw(ushort s, ushort o, ushort[] a)
        {
            var m = p.Machine;
            long i = m.Cpu.InstructionCount, q = m.InterruptInstructions;
            p.Call(s, o, a);
            return m.Cpu.InstructionCount - i - (m.InterruptInstructions - q);
        }
        if (!Overheads.TryGetValue(p, out long overhead))
        {
            byte pause = p.ReadByte(0x3D60);
            p.WriteByte(0x3D60, 0);
            Overheads[p] = overhead = Raw(0x21FD, 0x0245, []) - 6;
            p.WriteByte(0x3D60, pause);
        }
        return Raw(segment, offset, args) - overhead;
    }

    private static readonly Dictionary<OriginalProgram, long> Overheads = new(ReferenceEqualityComparer.Instance);

    private static readonly uint[] Delays = [0, 0, 1, 2, 5, 0x10000, 0x10001, 0xFFFF_FFFF, 0x8000_0000, 0x7FFF_FFFF];

    /// <summary>Random controls: computers and humans on the keyboard (types 3 and 4; 6 and FFh read nothing).</summary>
    private static void ArrangeControls(ControlHarness h, Random r)
    {
        h.Reset();
        byte[] types = [3, 4, 3, 4, 6, 0xFF];
        for (int i = 0; i < 4; i++)
        {
            h.WriteByte(C.IsComputer + i, (byte)(r.Next(5) switch { 0 or 1 => 0, 2 or 3 => 1, _ => 2 }));
            h.WriteByte(C.ControlType + i, types[r.Next(types.Length)]);
            h.WriteByte(C.Bits + i, (byte)r.Next(256));
            h.WriteDword(C.MoveDelay + 4 * i, Delays[r.Next(Delays.Length)]);
            h.WriteDword(C.FireDelay + 4 * i, Delays[r.Next(Delays.Length)]);
        }
        for (int k = 0; k < 0x80; k++) h.WriteByte(C.KeyTable + k, 0);
        foreach (byte k in new byte[] { 0x2C, 0x2D, 0x10, 0x1E, 0x39, 0x48, 0x4B, 0x4D, 0x50, 0x52 })
            if (r.Next(3) == 0) h.WriteByte(C.KeyTable + k, 1);
        h.WriteWord(C.PlayerIndex, (ushort)r.Next(4));
    }

    private static void Same(string label, long original, long port) =>
        Assert.True(original == port, $"{label}: original {original} instructions, port {port}");

    // [DIFFERENTIAL] 0E9E:000E – instruction count (and 0035 on the keyboard, 0264, 0312)
    // [DIFFERENTIAL] 0E9E:037A – instruction count
    [GameDataFact]
    public void Control_reading_costs_the_instructions_of_the_original()
    {
        var h = new ControlHarness();
        var p = h.Program;
        p.Machine.Out8(0x21, 0xFF);
        var r = new Random(0x0E9E);
        for (int n = 0; n < 500; n++)
        {
            ArrangeControls(h, r);
            (ushort Offset, Action<Dgroup, LogicCost> Port) routine = ((n + 1) % 5) switch
            {
                0 => ((ushort)0x000E, (d, c) => C.ReadAll(d, KeyboardOnlyDevices.Instance, c)),
                4 => ((ushort)0x037A, (d, c) => C.ReadActions(d, KeyboardOnlyDevices.Instance, c)),
                1 => ((ushort)0x0035, (d, c) => C.ReadBits(d, KeyboardOnlyDevices.Instance, c)),
                2 => ((ushort)0x0264, (d, c) => C.UpdateMoveFlags(d, c)),
                _ => ((ushort)0x0312, (d, c) => C.UpdateFireFlag(d, c)),
            };
            var ds = new Dgroup(p.DataSegment());
            var cost = new LogicCost();
            routine.Port(ds, cost);
            Same($"0E9E:{routine.Offset:X4} case {n}", Count(p, 0x0E9E, routine.Offset, []), cost.Instructions);
        }
    }

    // [DIFFERENTIAL] 135D:000E – instruction count with a positive move delay
    [GameDataFact]
    public void Waiting_computer_turn_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var r = new Random(0x135D);
        int counted = 0;
        for (int i = 0; i < 400; i++)
        {
            int player = r.Next(4);
            p.WriteByte(Traders.Core.Field.FieldGrid.CurrentPlayer, (byte)player);
            uint delay = Delays[r.Next(Delays.Length)];
            p.WriteDword((ushort)(Traders.Core.Field.FieldCursor.MoveDelay + 4 * player), delay);
            var d = new Dgroup(p.DataSegment());
            if (Traders.Core.Ai.PlantingAi.WaitingTurnCost(d) is not { } port) continue;
            counted++;
            Same($"135D:000E delay {delay:X8}", Count(p, 0x135D, 0x000E, [1, 2]), port);
        }
        Assert.True(counted > 100, $"only {counted} waiting turns");
    }

    // [DIFFERENTIAL] 21FD:01BA – instruction count (with LXMUL 0000:4F4E, LXRSH 0000:5058, LUMOD 0000:4FA0)
    [GameDataFact]
    public void Random_costs_the_instructions_of_the_original()
    {
        var p = OriginalProgram.LoadOnly(TestGameData.DosDir);
        p.Machine.Out8(0x21, 0xFF);
        var r = new Random(0x01BA);
        short[] ns = [200, 1, 2, 3, 7, 100, 1000, 30000, -2, short.MaxValue, short.MinValue];
        for (int i = 0; i < 6000; i++)
        {
            uint seed = (i % 7) switch { 0 => (uint)r.Next(0x10000), 1 => (uint)r.Next(0x1000000), _ => (uint)r.Next() * 2654435761u + (uint)r.Next(2) };
            short n = ns[r.Next(ns.Length)];
            p.WriteDword(OriginalProgram.RandomStateOffset, seed);
            Same($"21FD:01BA({n}) seed {seed:X8}", Count(p, 0x21FD, 0x01BA, [(ushort)n]), Traders.Core.OriginalRandom.Cost(seed, n));
        }
    }

    // [DIFFERENTIAL] 16D6:06F6 – instruction count (and 074B, 08D6, 0823 with 1C68:0B02)
    // [DIFFERENTIAL] 1C68:0A28 – instruction count (and 0AB0)
    // [DIFFERENTIAL] 1C68:0641 – instruction count
    [GameDataFact]
    public void Purchase_logic_costs_the_instructions_of_the_original()
    {
        var h = new Traders.Tests.Ai.RobotPurchaseHarness();
        var p = h.P;
        p.Machine.Out8(0x21, 0xFF);
        var r = new Random(0x16D6);
        for (int n = 0; n < 900; n++)
        {
            var d = Traders.Tests.Ai.RobotPurchaseDifferentialTests.Arrange(h, r);
            h.Load(d);
            var ds = new Dgroup((byte[])d.Bytes.Clone());
            var cost = new LogicCost();
            switch (n % 3)
            {
                case 0:
                    Traders.Core.Ai.RobotPurchase.Control(ds, cost);
                    Same($"16D6:06F6 case {n}", Count(p, 0x16D6, 0x06F6, []), cost.Instructions);
                    break;
                case 1:
                {
                    short item = (short)r.Next(0, 33);
                    long port = Traders.Core.Robots.Shared.RobotHelpers.ItemPriceCost(ds, item);
                    Same($"1C68:0A28({item}) case {n}", Count(p, 0x1C68, 0x0A28, [(ushort)item]), port);
                    break;
                }
                default:
                    Traders.Core.Robots.Purchase.RobotPurchaseRules.MovePointer(ds, cost);
                    Same($"1C68:0641 case {n}", Count(p, 0x1C68, 0x0641, []), cost.Instructions);
                    break;
            }
        }
    }
}
