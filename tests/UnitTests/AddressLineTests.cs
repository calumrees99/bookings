using Domain;
using Xunit;

namespace UnitTests;

public sealed class AddressLineTests
{
    // S5.8
    [Theory]
    [InlineData("1", "1")]
    [InlineData("  12 Example Road  ", "12 Example Road")]
    [InlineData("Flat 3, O'Brien House", "Flat 3, O'Brien House")]
    [InlineData("<b>Example</b>", "<b>Example</b>")]
    public void FromText_OneOrMoreCharacters_IsKeptTrimmed(string text, string expected) =>
        Assert.Equal(expected, AddressLine.FromText(text)?.Value);

    // S5.8
    [Fact]
    public void FromText_AtTheLongestAllowed_IsKept() =>
        Assert.NotNull(AddressLine.FromText(new string('a', AddressLine.MostCharacters)));

    // S5.8
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Line one\nLine two")]
    [InlineData("Tab\there")]
    public void FromText_EmptyOrWithAControlCharacter_IsNull(string? text) => Assert.Null(AddressLine.FromText(text));

    // S5.8
    [Fact]
    public void FromText_JustPastTheLongest_IsNull() =>
        Assert.Null(AddressLine.FromText(new string('a', AddressLine.MostCharacters + 1)));

    [Fact]
    public void ToString_IsTheLine() => Assert.Equal("Example Town", AddressLine.FromText("Example Town")!.ToString());
}
