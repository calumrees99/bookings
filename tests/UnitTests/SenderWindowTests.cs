using Domain;
using Xunit;

namespace UnitTests;

public sealed class SenderWindowTests
{
    private static readonly DateTimeOffset SentAt = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);

    // I52.3
    [Theory]
    [InlineData(0, true)]
    [InlineData((24 * 3600) - 1, true)]
    [InlineData(24 * 3600, false)]
    [InlineData((25 * 3600) + 1, false)]
    public void ARequest_CountsUntilExactly24HoursOld(int secondsLater, bool counts) =>
        Assert.Equal(counts, SentAt > SenderWindow.CountsAfter(SentAt.AddSeconds(secondsLater)));

    // The clocks change in between, but the window is still exactly 24 hours.
    [Fact]
    public void CountsAfter_IsExactly24HoursEarlierInUtc()
    {
        DateTimeOffset now = new(2027, 3, 28, 13, 0, 0, TimeSpan.FromHours(1));

        Assert.Equal(new DateTimeOffset(2027, 3, 27, 12, 0, 0, TimeSpan.Zero), SenderWindow.CountsAfter(now));
        Assert.Equal(TimeSpan.Zero, SenderWindow.CountsAfter(now).Offset);
    }
}
