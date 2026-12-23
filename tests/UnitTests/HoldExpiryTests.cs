using Domain;
using Xunit;

namespace UnitTests;

public sealed class HoldExpiryTests
{
    private static readonly DateTimeOffset MadeAt = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);

    // I50.4
    [Theory]
    [InlineData(0, true)]
    [InlineData(599, true)]
    [InlineData(600, false)]
    [InlineData(601, false)]
    public void IsLive_UntilExactly10MinutesAfterItWasMade(int secondsLater, bool live) =>
        Assert.Equal(live, HoldExpiry.IsLive(HoldExpiry.EndsAt(MadeAt), MadeAt.AddSeconds(secondsLater)));

    [Fact]
    public void EndsAt_IsInUtc()
    {
        DateTimeOffset madeInSummer = new(2027, 6, 1, 11, 0, 0, TimeSpan.FromHours(1));

        Assert.Equal(new DateTimeOffset(2027, 6, 1, 10, 10, 0, TimeSpan.Zero), HoldExpiry.EndsAt(madeInSummer));
        Assert.Equal(TimeSpan.Zero, HoldExpiry.EndsAt(madeInSummer).Offset);
    }
}
