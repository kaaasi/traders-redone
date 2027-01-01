using System.Text;
using Traders.Core.Rules;
using Traders.Vga.Layers;

namespace Traders.Tests.Vga;

/// <summary>
/// Debts as text (#541): minus sign and digits, right-aligned in the field; what does not fit takes the place of the "$", then
/// whole thousands, millions. Literal samples, written by hand; they also check the comparison program's own rule
/// (<see cref="CorrectedOriginal.Debt"/>) and the core's (<see cref="AmountText"/>, end screens).
/// </summary>
public class NegativeAmountTextTests
{
    public static TheoryData<int, int, string, string> Samples => new()
    {
        // amount, digits, with "$" (0A96:05FB), without (0A96:057A, cash in the trade)
        { -1, 5, "$   -1", "   -1" },
        { -42, 5, "$  -42", "  -42" },
        { -9_999, 5, "$-9999", "-9999" },
        { -10_000, 5, "-10000", " -10K" },
        { -32_768, 5, "-32768", " -32K" },
        { -65_536, 5, "-65536", " -65K" },
        { -99_999, 5, "-99999", " -99K" },
        { -100_000, 5, "$-100K", "-100K" },
        { -999_999, 5, "$-999K", "-999K" },
        { -1_234_567, 5, "-1234K", "  -1M" },
        { -12_345_678, 5, "$ -12M", " -12M" },
        { -100_000_000, 5, "$-100M", "-100M" },
        { int.MinValue, 5, "-2147M", "  -2G" },
        { -5, 3, "$ -5", " -5" },
        { -99, 3, "$-99", "-99" },
        { -570, 3, "-570", "---" },
        { -5_700, 3, "$-5K", "-5K" },
        { -32_768, 3, "-32K", "---" },
        { -7, 1, "-7", "-" },
        { -70, 1, "--", "-" },
    };

    [Theory]
    [MemberData(nameof(Samples))]
    public void Debts_are_printed_with_their_sign_inside_the_field(int amount, int width, string dollar, string plain)
    {
        Assert.Equal(dollar, GraphicsLayers.NegativeAmount(amount, width, true, ' '));
        Assert.Equal(plain, GraphicsLayers.NegativeAmount(amount, width, false, ' '));
        Assert.Equal(dollar, AmountText.Negative(amount, width, true, ' '));
        Assert.Equal(plain, AmountText.Negative(amount, width, false, ' '));
        Assert.Equal(dollar, CorrectedOriginal.Debt(amount, width, "$", ' '));
        Assert.Equal(plain, CorrectedOriginal.Debt(amount, width, "", ' '));
        Assert.Equal(width, plain.Length);
        Assert.Equal(width + 1, dollar.Length);
    }

    /// <summary>The fill character of the trade (2Fh) goes in front of the sign, as in front of the digits of other numbers.</summary>
    [Fact]
    public void Fill_character_goes_before_the_sign() => Assert.Equal("//-42", GraphicsLayers.NegativeAmount(-42, 5, false, '/'));
}
