using Domain;
using Xunit;

namespace UnitTests;

public sealed class DriveEstimatorTests
{
    private static readonly Dictionary<string, GeoPoint> Places = new()
    {
        ["P0"] = new(53.80000, -1.55000),
        ["P1"] = new(53.84047, -1.55000),
        ["P2"] = new(53.88094, -1.55000),
        ["P3"] = new(53.71906, -1.55000),
        ["P4"] = new(53.97087, -1.55000),
        ["P5"] = new(53.97986, -1.55000),
    };

    // I42.1
    [Theory]
    [InlineData("P0", 0)]
    [InlineData("P1", 10)]
    [InlineData("P2", 20)]
    [InlineData("P3", 20)]
    [InlineData("P4", 40)]
    [InlineData("P5", 45)]
    public void Estimate_FromBase_MatchesExample(string place, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), DriveEstimator.Estimate(Places["P0"], Places[place]));

    // I42.2
    [Theory]
    [InlineData("P1", "P2", 10)]
    [InlineData("P1", "P3", 30)]
    [InlineData("P2", "P3", 40)]
    public void Estimate_EitherDirection_MatchesExample(string from, string to, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), DriveEstimator.Estimate(Places[from], Places[to]));
        Assert.Equal(TimeSpan.FromMinutes(minutes), DriveEstimator.Estimate(Places[to], Places[from]));
    }

    // Longitude counts too: about 7.5 km due east of base is 15.76 minutes, so 20.
    [Fact]
    public void Estimate_EastOfBase_UsesLongitude() =>
        Assert.Equal(TimeSpan.FromMinutes(20), DriveEstimator.Estimate(Places["P0"], new GeoPoint(53.80000, -1.43571)));

    // I42.1, I42.4
    [Fact]
    public void Between_BothFound_GivesTheDrive()
    {
        PostcodeLookup from = Found("ZZ1 1AA", "P0");
        PostcodeLookup to = Found("ZZ1 1AF", "P4");

        Assert.Equal(new DriveResult(from, to, TimeSpan.FromMinutes(40)), DriveEstimator.Between(from, to));
    }

    // I42.4
    [Fact]
    public void Between_EitherNotFoundOrNotAPostcode_GivesNoDrive()
    {
        PostcodeLookup found = Found("ZZ1 1AA", "P0");
        PostcodeLookup notFound = PostcodeLookup.NotFound(Postcode.FromText("ZZ9 9ZZ")!);
        PostcodeLookup notAPostcode = PostcodeLookup.NotAPostcode();

        Assert.Null(DriveEstimator.Between(found, notFound).Drive);
        Assert.Null(DriveEstimator.Between(notFound, found).Drive);
        Assert.Null(DriveEstimator.Between(found, notAPostcode).Drive);
        Assert.Null(DriveEstimator.Between(notAPostcode, found).Drive);
        Assert.NotEqual(notFound, notAPostcode);
    }

    private static PostcodeLookup Found(string postcode, string place) => PostcodeLookup.Found(Postcode.FromText(postcode)!, Places[place]);
}
