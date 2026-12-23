using Domain;
using Xunit;

namespace UnitTests;

public sealed class EstimateExpiryTests
{
    private static readonly DateTimeOffset MadeAt = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    // I47.3
    [Theory]
    [InlineData(0, true)]
    [InlineData(86_400, true)]
    [InlineData(86_401, false)]
    public void IsUsable_UntilExactly24HoursAfterItWasMade(int secondsLater, bool usable) =>
        Assert.Equal(usable, EstimateExpiry.IsUsable(MadeAt, MadeAt.AddSeconds(secondsLater)));
}
