using Domain;
using Xunit;

namespace UnitTests;

public sealed class WordingTests
{
    [Theory]
    [InlineData(125000, "£1,250")]
    [InlineData(6050, "£60.50")]
    [InlineData(0, "£0")]
    public void Pounds_ShowsPenceOnlyWhenThereAreSome(long pence, string expected) =>
        Assert.Equal(expected, Wording.Pounds(new Money(pence)));

    [Theory]
    [InlineData(false, "£120 to £180")]
    [InlineData(true, "£120 to £180, including VAT")]
    public void PriceRange_SaysWhenVatIsIncluded(bool vatIncluded, string expected) =>
        Assert.Equal(expected, Wording.PriceRange(Money.FromPounds(120), Money.FromPounds(180), vatIncluded));

    // In summer the UK is an hour ahead of UTC, and in winter it is not.
    [Theory]
    [InlineData("2027-07-12T08:00:00Z", "Monday 12 July at 09:00")]
    [InlineData("2027-01-11T09:00:00Z", "Monday 11 January at 09:00")]
    [InlineData("2027-03-27T23:30:00Z", "Saturday 27 March at 23:30")]
    [InlineData("2027-03-28T01:30:00Z", "Sunday 28 March at 02:30")]
    public void When_IsTheUkDayAndTime(string utc, string expected) =>
        Assert.Equal(expected, Wording.When(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)));
}
