using Domain;
using Xunit;

namespace UnitTests;

public sealed class PostcodeTests
{
    // I42.3
    [Theory]
    [InlineData("zz11ab", "ZZ1 1AB")]
    [InlineData(" ZZ1  1ab ", "ZZ1 1AB")]
    [InlineData("ZZ1 1AB", "ZZ1 1AB")]
    [InlineData("a9 9aa", "A9 9AA")]
    [InlineData("A99AA", "A9 9AA")]
    [InlineData("a9a9aa", "A9A 9AA")]
    [InlineData("AA999AA", "AA99 9AA")]
    public void FromText_AnySpacingOrCapitals_IsInStandardForm(string text, string expected) =>
        Assert.Equal(expected, Postcode.FromText(text)?.ToString());

    // I42.4
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a postcode")]
    [InlineData("ZZ1")]
    [InlineData("1ZZ 1AB")]
    [InlineData("ZZ1 1A")]
    [InlineData("ZZ1 1ABC")]
    [InlineData("ZZZ1 1AB")]
    public void FromText_NotShapedLikeAPostcode_IsNull(string? text) => Assert.Null(Postcode.FromText(text));
}
