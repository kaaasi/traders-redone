using Traders.Core.State;
using Traders.RefEmu;
using Traders.Tests.Phases;

namespace Traders.Tests.Ai.Combat;

/// <summary>
/// Oracle states of real battles for the battle AI 150F (lane kampf-ki, parts 2 and 3). A game runs in the RefEmu with ROBOT
/// BATTLE switched on (DS:411A = 1 at the start of week 0, cycle DS:08EC and optionally the computer IQ DS:2E8E set there)
/// through <see cref="Game.Battles"/> robot weeks. In each, at the entry of the battle 0EDE:0009 one or two players are made human
/// (DS:0840 = 0, control kind DS:083C = 4 arrow keys; the RefEmu presses no key, so their robots stay where they are; both are
/// restored after the battle; a battle of computers only ends after its first frame in the original, so every battle has a
/// human); captured
/// are the data segment at the entry of 150F:004C and its return, and for every battle frame (at most
/// <see cref="MaxFrames"/>) at the entry of 150F:06E4 and its return. Then, to keep the run short, the rest of call 18 (the
/// remaining battle and 0535:06CE) is left out: the run continues at 1C68:0069 (<c>pop bp; retf</c>) with the stack of the
/// far call of 0009, and the week goes on – later weeks are games without battle results; purchase, lineup and the battle
/// frames captured are the original's. States are kept in memory as differences (AGENTS.md 2.1).
/// </summary>
internal sealed class CombatAiStates
{
    /// <summary>Upper limit of the frames followed per battle.</summary>
    public const int MaxFrames = 1200;

    /// <summary>Changed bytes of the data segment (DGROUP part) from one state to the next.</summary>
    public sealed record Changes((ushort Offset, byte Value)[] Bytes)
    {
        public static Changes Between(byte[] from, byte[] to)
        {
            var list = new List<(ushort, byte)>();
            for (int i = 0; i < from.Length; i++)
                if (from[i] != to[i]) list.Add(((ushort)i, to[i]));
            return new([.. list]);
        }

        public void ApplyTo(byte[] data)
        {
            foreach (var (o, v) in Bytes) data[o] = v;
        }
    }

    /// <summary>One battle: the entry and return of 004C (full) and per frame the changes up to the entry of 06E4 and over it.</summary>
    public sealed record Battle(int Game, int Index, int Week, int[] Humans, byte[] StartEntry, byte[] StartExit,
        IReadOnlyList<(Changes ToEntry, Changes OverCall)> FrameChanges)
    {
        public string Name => $"game {Game} battle {Index} (week {Week}, humans [{string.Join(", ", Humans)}])";

        /// <summary>The frames in order: number, data segment at the entry of 06E4 and at its return (fresh arrays).</summary>
        public IEnumerable<(int Frame, byte[] Entry, byte[] Exit)> Frames()
        {
            var data = (byte[])StartExit.Clone();
            for (int n = 0; n < FrameChanges.Count; n++)
            {
                FrameChanges[n].ToEntry.ApplyTo(data);
                var entry = (byte[])data.Clone();
                FrameChanges[n].OverCall.ApplyTo(data);
                yield return (n, entry, (byte[])data.Clone());
            }
        }
    }

    /// <summary>A game: <paramref name="Battles"/> robot weeks with the cycle, IQ and humans per battle given.</summary>
    public sealed record Game(int Number, byte Cycle, short? Iq, int Battles, Func<int, int[]> Humans);

    /// <summary>Game 1: cycle 1, default IQ, four battles with one or two humans each.</summary>
    public static readonly Game Default = new(1, 1, null, 4, k => k switch { 0 => [3], 1 => [1], 2 => [0, 3], _ => [2] });

    /// <summary>Game 2: cycle 2 (even weeks), IQ 0 (DIM), three battles with one or two humans each.</summary>
    public static readonly Game Dim = new(2, 2, 0, 3, k => k switch { 0 => [1], 1 => [0], _ => [2, 3] });

    private static readonly Lazy<IReadOnlyList<Battle>> States = new(() => [.. Run(Default), .. Run(Dim)]);

    /// <summary>All battles of both games.</summary>
    public static IReadOnlyList<Battle> All => States.Value;

    /// <summary>Bytes the timer and keyboard handlers of the original change at any time (not part of 150F).</summary>
    public static bool InterruptOwned(int offset) =>
        RefEmuWeekOracle.InterruptOwned.Any(r => offset >= r.Offset && offset < r.Offset + r.Length);

    /// <summary>byte[4], control kind of a human (0E9E:0035): 4 = arrow keys.</summary>
    private const int ControlKind = 0x083C;

    private static byte[] Ds(OriginalProgram p) => p.DataSegment()[..DgroupLayout.Size];

    /// <summary>Return address of the far call at a routine entry (offset; the segment must be <paramref name="seg"/>).</summary>
    private static ushort ReturnOffset(OriginalProgram p, ushort seg)
    {
        var cpu = p.Machine.Cpu;
        ushort ip = p.Machine.Mem.Read16(cpu.Ss, cpu.Sp), cs = p.Machine.Mem.Read16(cpu.Ss, (ushort)(cpu.Sp + 2));
        Assert.Equal(p.Segment(seg), cs);
        return ip;
    }

    private static List<Battle> Run(Game game)
    {
        var p = OriginalProgram.StartGame(TestGameData.DosDir);
        Assert.True(p.RunToWeekStart(0, 600), "week 0 not reached");
        p.WriteByte(DgroupLayout.RobotBattle, 1);
        p.WriteByte(DgroupLayout.RobotCycle, game.Cycle);
        if (game.Iq is short iq) p.WriteWord(DgroupLayout.ComputerIq, (ushort)iq);
        var list = new List<Battle>();
        for (int k = 0; k < game.Battles; k++)
        {
            Assert.True(p.RunToRoutine(0x0EDE, 0x0009, 1800, 6_000_000_000), $"game {game.Number}: battle {k} not reached");
            list.Add(Capture(p, game, k));
        }
        return list;
    }

    private static Battle Capture(OriginalProgram p, Game game, int k)
    {
        var cpu = p.Machine.Cpu;
        ushort sp = cpu.Sp, back = ReturnOffset(p, 0x1C68);
        int week = p.Week;
        int[] humans = game.Humans(k);
        var kept = humans.Select(h => (p.ReadByte((ushort)(DgroupLayout.IsComputer + h)), p.ReadByte((ushort)(ControlKind + h)))).ToArray();
        foreach (int h in humans)
        {
            p.WriteByte((ushort)(DgroupLayout.IsComputer + h), 0);
            p.WriteByte((ushort)(ControlKind + h), 4);
        }
        Assert.True(p.RunToRoutine(0x150F, 0x004C, 60, 500_000_000), $"game {game.Number}: 150F:004C not reached (battle {k})");
        byte[] startEntry = Ds(p);
        Assert.True(p.RunToRoutine(0x0EDE, ReturnOffset(p, 0x0EDE), 10, 50_000_000), "return of 004C not reached");
        byte[] startExit = Ds(p);
        var frames = new List<(Changes, Changes)>();
        byte[] last = startExit;
        for (int n = 0; n < MaxFrames; n++)
        {
            if (!RunToFrameOrEnd(p, back)) break;
            byte[] entry = Ds(p);
            Assert.True(p.RunToRoutine(0x0EDE, ReturnOffset(p, 0x0EDE), 10, 50_000_000), $"return of 06E4 not reached (frame {n})");
            byte[] exit = Ds(p);
            frames.Add((Changes.Between(last, entry), Changes.Between(entry, exit)));
            last = exit;
        }
        // leave out the rest of call 18: back in 1C68:000B at its pop bp; retf with the stack of the call of 0009
        if (!p.IsAt(0x1C68, back))
        {
            cpu.Sp = (ushort)(sp + 4);
            cpu.Cs = p.Segment(0x1C68);
            cpu.IP = back;
        }
        cpu.IP = 0x0069;
        // the humans of this battle are computers again for the rest of the week
        for (int i = 0; i < humans.Length; i++)
        {
            p.WriteByte((ushort)(DgroupLayout.IsComputer + humans[i]), kept[i].Item1);
            p.WriteByte((ushort)(ControlKind + humans[i]), kept[i].Item2);
        }
        return new Battle(game.Number, k, week, humans, startEntry, startExit, frames);
    }

    /// <summary>Runs to the next entry of 06E4 (true) or to the return of 0EDE:0009 into 1C68 (false).</summary>
    private static bool RunToFrameOrEnd(OriginalProgram p, ushort back)
    {
        var m = p.Machine;
        if (p.IsAt(0x150F, 0x06E4)) m.Run(1);
        long limit = m.Cpu.InstructionCount + 500_000_000;
        m.RunFor(60, _ => p.IsAt(0x150F, 0x06E4) || p.IsAt(0x1C68, back) || m.Cpu.InstructionCount >= limit);
        if (p.IsAt(0x150F, 0x06E4)) return true;
        Assert.True(p.IsAt(0x1C68, back),
            $"neither 06E4 nor the end of the battle reached, at {(ushort)(m.Cpu.Cs - m.LoadSegment):X4}:{m.Cpu.IP:X4}");
        return false;
    }
}
