using System.Reflection;
using Traders.Core.Ending;
using Traders.Core.Events;
using Traders.Core.State;
using Traders.RefEmu;

namespace Traders.Tests.Events;

/// <summary>
/// Border cases of the two copies of 2295:0001 (sprintf "%*lu" with the fill character DS:1126 for leading blanks and zeros,
/// #404, R12P5-5): <see cref="IncidentText.FormatNumber"/> (incident amounts, width 4) and the private number text of the end
/// screens (<c>EndScreens.NumberText</c>, widths 1 and 5, ranking and money). The expected text always comes from the original
/// routine called in the RefEmu: amount 0 (the last digit stays a digit only up to width − 1 leading characters), amounts
/// of exactly and above 10^width (the last digits are lost), fill characters other than blank, all widths of the 22-byte buffer.
/// </summary>
public class NumberTextCopiesDifferentialTests
{
    private const ushort Seg = 0x7000, Off = 0x0100, Fill = 0x1126;
    private const int Window = 32;

    private static readonly uint[] Numbers =
        [0, 1, 9, 10, 11, 99, 100, 999, 1000, 9999, 10000, 99999, 100000, 123456, 1000000, 0x7FFF_FFFF, 0x8000_0000, 4294967295];

    private static readonly byte[] Fills = [(byte)' ', (byte)'0', (byte)'*', 0x00, 0xFF];

    private static OriginalProgram _program = null!;
    private static readonly object Lock = new();

    /// <summary>The original's text: 2295:0001(number, width, Seg:Off) with the fill character, <see cref="Window"/> bytes behind Off.</summary>
    private static byte[] Original(uint number, short width, byte fill)
    {
        lock (Lock)
        {
            _program ??= OriginalProgram.BootToMainMenu(TestGameData.DosDir);
            _program.WriteByte(Fill, fill);
            _program.Machine.Mem.WriteBlock((uint)(Seg * 16 + Off), Enumerable.Repeat((byte)0xAA, Window).ToArray());
            _program.Call(0x2295, 0x0001, (ushort)number, (ushort)(number >> 16), (ushort)width, Off, Seg);
            return _program.Machine.Mem.ReadBlock(Seg, Off, Window);
        }
    }

    // [DIFFERENTIAL] 2295:0001
    [GameDataFact]
    public void Incident_amount_text_matches_the_original_for_all_widths_amounts_and_fills()
    {
        foreach (byte fill in Fills)
        foreach (short width in Enumerable.Range(0, 22).Select(w => (short)w))
        foreach (uint number in Numbers)
        {
            var d = new Dgroup();
            d.Set(IncidentText.NumberFill, fill);
            var memory = new Memory();
            IncidentText.FormatNumber(d, memory, number, width, Off, Seg);
            var expected = Original(number, width, fill);
            Assert.True(expected.AsSpan().SequenceEqual(memory.Bytes.AsSpan(Off, Window)),
                $"number {number}, width {width}, fill {fill:X2}: original {Convert.ToHexString(expected)}, port {Convert.ToHexString(memory.Bytes.AsSpan(Off, Window))}");
        }
    }

    // [DIFFERENTIAL] 2295:0001
    [GameDataTheory]
    [InlineData(1)]
    [InlineData(5)]
    public void End_screen_number_text_matches_the_original(int width)
    {
        var method = typeof(EndScreens).GetMethod("NumberText", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("EndScreens.NumberText not found");
        foreach (byte fill in Fills)
        foreach (uint number in Numbers)
        foreach (bool dollar in new[] { false, true })
        {
            var d = new Dgroup();
            d.Set(IncidentText.NumberFill, fill);
            var port = (byte[])method.Invoke(null, [d, number, width, dollar])!;
            var expected = Original(number, (short)width, fill);
            // with "$" a number with the sign bit is a debt (#541, NegativeAmountTextTests)
            byte[] text = dollar && (int)number < 0 ? System.Text.Encoding.Latin1.GetBytes(CorrectedOriginal.Debt((int)number, width, "$", (char)fill))
                : dollar ? [(byte)'$', .. expected.AsSpan(0, width).ToArray()] : expected.AsSpan(0, width).ToArray();
            Assert.True(text.AsSpan().SequenceEqual(port),
                $"number {number}, width {width}, fill {fill:X2}, dollar {dollar}: original {Convert.ToHexString(text)}, port {Convert.ToHexString(port)}");
        }
    }

    /// <summary>Flat memory behind the far address; the pattern 0xAA marks bytes that were not written.</summary>
    private sealed class Memory : ITextMemory
    {
        public byte[] Bytes { get; } = Enumerable.Repeat((byte)0xAA, 0x10000).ToArray();

        public byte Read(ushort segment, ushort offset) => Bytes[offset];

        public void Write(ushort segment, ushort offset, byte value)
        {
            Assert.Equal(Seg, segment);
            Bytes[offset] = value;
        }
    }
}
