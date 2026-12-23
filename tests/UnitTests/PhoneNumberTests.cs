using Domain;
using Xunit;

namespace UnitTests;

public sealed class PhoneNumberTests
{
    // I45.2: 10 and 11 digits are the limits, stored starting with 0.
    [Theory]
    [InlineData("07700 900000", "07700900000")]
    [InlineData("07700900000", "07700900000")]
    [InlineData("+44 7700 900000", "07700900000")]
    [InlineData("+447700900000", "07700900000")]
    [InlineData(" 020 7946 0000 ", "02079460000")]
    [InlineData("01632 96000", "0163296000")]
    [InlineData("+44 1632 96000", "0163296000")]
    public void FromText_UkNumber_IsStoredStartingWith0(string text, string expected) =>
        Assert.Equal(expected, PhoneNumber.FromText(text)?.Value);

    // I45.2
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("016329600")]
    [InlineData("077009000000")]
    [InlineData("+44 77009000000")]
    [InlineData("7700 900000")]
    [InlineData("00447700900000")]
    [InlineData("0044770090000")]
    [InlineData("+44 07700 900000")]
    [InlineData("+1 202 555 0100")]
    [InlineData("07700-900000")]
    [InlineData("(07700) 900000")]
    [InlineData("0770O 900000")]
    [InlineData("０7700900000")]
    public void FromText_NotAUkNumber_IsNull(string? text) => Assert.Null(PhoneNumber.FromText(text));

    [Fact]
    public void ToString_IsTheDigits() => Assert.Equal("07700900000", PhoneNumber.FromText("07700 900000")!.ToString());
}
