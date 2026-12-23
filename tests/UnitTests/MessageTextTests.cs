using Domain;
using Xunit;

namespace UnitTests;

public sealed class MessageTextTests
{
    // I45.2
    [Theory]
    [InlineData("?", "?")]
    [InlineData("  Can you fit an outside light?  ", "Can you fit an outside light?")]
    [InlineData("Line one\r\nLine two", "Line one\nLine two")]
    [InlineData("<script>alert(1)</script>", "<script>alert(1)</script>")]
    public void FromText_OneOrMoreCharacters_IsKeptTrimmed(string text, string expected) =>
        Assert.Equal(expected, MessageText.FromText(text)?.Value);

    // I45.2
    [Fact]
    public void FromText_AtTheLongestAllowed_IsKept() =>
        Assert.NotNull(MessageText.FromText(new string('a', MessageText.MostCharacters)));

    // A browser sends each line break as two characters, but the person typed one.
    [Fact]
    public void FromText_AtTheLongestWithBrowserLineBreaks_IsKept() =>
        Assert.Equal(MessageText.MostCharacters, MessageText.FromText(string.Join("\r\n", Enumerable.Repeat("abcd", 200)) + "!")?.Value.Length);

    // I45.2
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n ")]
    public void FromText_Empty_IsNull(string? text) => Assert.Null(MessageText.FromText(text));

    // I45.2
    [Fact]
    public void FromText_JustPastTheLongest_IsNull() =>
        Assert.Null(MessageText.FromText(new string('a', MessageText.MostCharacters + 1)));

    [Fact]
    public void ToString_IsTheMessage() => Assert.Equal("Hello", MessageText.FromText("Hello")!.ToString());
}
