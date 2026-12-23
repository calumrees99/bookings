using System.Text.RegularExpressions;
using Domain;
using Xunit;

namespace UnitTests;

public sealed partial class BookingReferenceTests
{
    // S5.1: such as "TR-7K4M2Q".
    [Fact]
    public void New_IsTrAndSixCharactersFromTheList()
    {
        string reference = BookingReference.New();

        Assert.Matches(Shape(), reference);
        Assert.Equal(BookingReference.Length, reference.Length);
        Assert.All(reference[BookingReference.Prefix.Length..], character => Assert.Contains(character, BookingReference.Characters));
    }

    // S5.1
    [Fact]
    public void Characters_LeaveOutThoseThatLookAlike() =>
        Assert.All("0158BILOSZ", character => Assert.DoesNotContain(character, BookingReference.Characters));

    // S5.1: random, so a thousand are very unlikely to repeat.
    [Fact]
    public void New_IsRandom() =>
        Assert.True(Enumerable.Range(0, 1000).Select(_ => BookingReference.New()).Distinct().Count() > 990);

    [GeneratedRegex("^TR-[A-Z0-9]{6}$")]
    private static partial Regex Shape();
}
