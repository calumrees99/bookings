using Domain;
using Xunit;

namespace UnitTests;

public sealed class AnswerDeadlineTests
{
    private static readonly DateTimeOffset RequestedAt = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);

    // I51.2
    [Theory]
    [InlineData(0, true)]
    [InlineData((24 * 3600) - 1, true)]
    [InlineData(24 * 3600, false)]
    [InlineData((24 * 3600) + 1, false)]
    public void IsOpen_UntilExactly24HoursAfterTheRequest(int secondsLater, bool open) =>
        Assert.Equal(open, AnswerDeadline.IsOpen(AnswerDeadline.For(RequestedAt), RequestedAt.AddSeconds(secondsLater)));

    // The clocks change in between, but the deadline is still exactly 24 hours later.
    [Fact]
    public void For_IsExactly24HoursLaterInUtc()
    {
        DateTimeOffset requestedBeforeTheClocksGoForward = new(2027, 3, 27, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateTimeOffset(2027, 3, 28, 12, 0, 0, TimeSpan.Zero), AnswerDeadline.For(requestedBeforeTheClocksGoForward));
        Assert.Equal(TimeSpan.Zero, AnswerDeadline.For(new DateTimeOffset(2027, 6, 1, 11, 0, 0, TimeSpan.FromHours(1))).Offset);
    }
}
