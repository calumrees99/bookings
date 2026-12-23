using Domain;
using Xunit;

namespace UnitTests;

public sealed class PersonNameTests
{
    // I45.2: 1 and 100 characters are the limits, in any alphabet, with hyphens and apostrophes.
    [Theory]
    [InlineData("A", "A")]
    [InlineData(" Mary-Jane O'Neill ", "Mary-Jane O'Neill")]
    [InlineData("Siân O\u2019Brien", "Siân O\u2019Brien")]
    [InlineData("Zoë Ćwikła", "Zoë Ćwikła")]
    [InlineData("Αλέξανδρος", "Αλέξανδρος")]
    [InlineData("Дмитрий", "Дмитрий")]
    [InlineData("李小龍", "李小龍")]
    [InlineData("अनिल", "अनिल")]
    [InlineData("Jose\u0301", "Jose\u0301")]
    [InlineData("𠮷田", "𠮷田")]
    public void FromText_LettersOfAnyAlphabet_IsKeptTrimmed(string text, string expected) =>
        Assert.Equal(expected, PersonName.FromText(text)?.Value);

    // I45.2
    [Fact]
    public void FromText_AtTheLongestAllowed_IsKept() =>
        Assert.NotNull(PersonName.FromText(new string('a', PersonName.MostCharacters)));

    // I45.2
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData("' -")]
    [InlineData("Ann <b>")]
    [InlineData("R2D2")]
    [InlineData("ann@example.com")]
    public void FromText_EmptyOrNotOnlyNameCharacters_IsNull(string? text) => Assert.Null(PersonName.FromText(text));

    // I45.2
    [Fact]
    public void FromText_JustPastTheLongest_IsNull() =>
        Assert.Null(PersonName.FromText(new string('a', PersonName.MostCharacters + 1)));

    [Fact]
    public void ToString_IsTheName() => Assert.Equal("Ann", PersonName.FromText("Ann")!.ToString());
}
