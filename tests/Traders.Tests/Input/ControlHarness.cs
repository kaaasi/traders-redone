using Traders.Core.State;
using Traders.RefEmu;

namespace Traders.Tests.Input;

/// <summary>Runs a routine of 0E9E on the RefEmu and its port on a copy of the same data segment and compares everything.</summary>
internal sealed class ControlHarness
{
    private readonly OriginalProgram _p = OriginalProgram.LoadOnly(TestGameData.DosDir);
    private readonly byte[] _initial;

    public ControlHarness() => _initial = _p.DataSegment();

    public OriginalProgram Program => _p;

    /// <summary>Restores the data segment of the loaded image (between cases).</summary>
    public void Reset()
    {
        _p.Machine.Mem.WriteBlock(Traders.RefEmu.Cpu.Memory.Linear(_p.Dgroup, 0), _initial);
        _p.Machine.Cpu.Ds = _p.Dgroup;
        _p.Machine.Cpu.Ss = 0x9000;
        _p.Machine.Cpu.Sp = 0xFFF0;
    }

    /// <summary>
    /// Calls <paramref name="segment"/>:<paramref name="offset"/> on the RefEmu and <paramref name="port"/> on a Dgroup copy taken
    /// before the call; asserts the whole data segment and the random state are equal.
    /// </summary>
    public void Compare(string label, ushort segment, ushort offset, Action<Dgroup> port)
    {
        var portDs = new Dgroup(_p.DataSegment());
        port(portDs);

        _p.Call(segment, offset);
        AssertSameData(label, _p.DataSegment(), portDs.Bytes);
        Assert.Equal(_p.ReadDword(OriginalProgram.RandomStateOffset), portDs.U32(DgroupLayout.RandomSeed));
    }

    public static void AssertSameData(string label, byte[] original, byte[] port)
    {
        for (int i = 0; i < DgroupLayout.Size; i++)
            if (original[i] != port[i])
                Assert.Fail($"{label}: DS:{i:X4} original {original[i]:X2}, port {port[i]:X2}");
    }

    public void WriteByte(int offset, byte v) => _p.WriteByte((ushort)offset, v);
    public void WriteWord(int offset, ushort v) => _p.WriteWord((ushort)offset, v);
    public void WriteDword(int offset, uint v) => _p.WriteDword((ushort)offset, v);
}
