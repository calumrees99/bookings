using Domain;
using Xunit;

namespace UnitTests;

public sealed class EmailAddressTests
{
    // I45.2
    [Theory]
    [InlineData("name@example.com", "name@example.com")]
    [InlineData("  first.last+tag@mail.example.co.uk ", "first.last+tag@mail.example.co.uk")]
    [InlineData("o'neill@example-shop.uk", "o'neill@example-shop.uk")]
    public void FromText_OneAddress_IsKeptTrimmed(string text, string expected) =>
        Assert.Equal(expected, EmailAddress.FromText(text)?.Value);

    // I45.2: 64 + 1 + 189 = 254 characters.
    [Fact]
    public void FromText_AtTheLongestAllowed_IsKept()
    {
        string address = Address(EmailAddress.MostCharacters);

        Assert.Equal(EmailAddress.MostCharacters, address.Length);
        Assert.Equal(address, EmailAddress.FromText(address)?.Value);
    }

    // I45.2
    [Fact]
    public void FromText_JustPastTheLongest_IsNull() =>
        Assert.Null(EmailAddress.FromText(Address(EmailAddress.MostCharacters + 1)));

    // I45.2
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("name")]
    [InlineData("name@")]
    [InlineData("@example.com")]
    [InlineData("name@example")]
    [InlineData("name@example.123")]
    [InlineData("name@@example.com")]
    [InlineData("name@-example.com")]
    [InlineData("name@example-.com")]
    [InlineData(".name@example.com")]
    [InlineData("na..me@example.com")]
    [InlineData("na me@example.com")]
    [InlineData("Ann <ann@example.com>")]
    [InlineData("ann@example.com, bob@example.com")]
    [InlineData("ann@example.com\nbcc@example.com")]
    public void FromText_NotOneAddress_IsNull(string? text) => Assert.Null(EmailAddress.FromText(text));

    [Fact]
    public void FromText_LocalPartPast64Characters_IsNull() =>
        Assert.Null(EmailAddress.FromText($"{new string('a', 65)}@example.com"));

    [Fact]
    public void ToString_IsTheAddress() => Assert.Equal("a@example.com", EmailAddress.FromText("a@example.com")!.ToString());

    // I51.3
    [Fact]
    public void Key_IsTheSameWhateverTheCapitalsAndOuterSpaces() =>
        Assert.Equal(EmailAddress.FromText("name@example.com")!.Key, EmailAddress.FromText("  Name@EXAMPLE.com ")!.Key);

    // A 64-character local part and a domain of labels up to 63 characters, making the length given.
    private static string Address(int length)
    {
        string local = new('a', 64);
        int domainLength = length - local.Length - 1;
        List<string> labels = [];
        while (domainLength > 0)
        {
            int label = Math.Min(63, domainLength - (labels.Count == 0 ? 0 : 1));
            labels.Add(new string('b', label));
            domainLength -= label + (labels.Count == 1 ? 0 : 1);
        }

        return $"{local}@{string.Join('.', labels)}";
    }
}
