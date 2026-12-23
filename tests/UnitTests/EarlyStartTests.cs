using Domain;
using Xunit;

namespace UnitTests;

public sealed class EarlyStartTests
{
    // Thursday 7 January 2027, 10:00 in the UK, which is on GMT then.
    private static readonly DateTimeOffset Now = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);

    // S5.7
    [Theory]
    [InlineData(0, true)]
    [InlineData(14, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    [InlineData(30, false)]
    public void IsNeeded_For15DaysOrFewer(int daysAhead, bool needed) =>
        Assert.Equal(needed, EarlyStart.IsNeeded(Now.AddDays(daysAhead), Now));

    // S5.7: the time of day does not matter, only the dates.
    [Fact]
    public void IsNeeded_CountsDates_NotHours()
    {
        DateTimeOffset lateEvening = new(2027, 1, 7, 23, 59, 0, TimeSpan.Zero);
        DateTimeOffset earlyMorning16DaysLater = new(2027, 1, 23, 0, 1, 0, TimeSpan.Zero);

        Assert.False(EarlyStart.IsNeeded(earlyMorning16DaysLater, lateEvening));
        Assert.True(EarlyStart.IsNeeded(earlyMorning16DaysLater.AddMinutes(-2), lateEvening));
    }

    // I53.3. At 23:30 UTC on 1 July it is already 2 July in the UK, so a visit on 17 July is 15 days away, not 16.
    [Fact]
    public void IsNeeded_At2330UtcInSummer_CountsFromTheUkDate()
    {
        DateTimeOffset summerEvening = new(2027, 7, 1, 23, 30, 0, TimeSpan.Zero);
        DateTimeOffset visit = new(2027, 7, 17, 8, 0, 0, TimeSpan.Zero);
        DateTimeOffset dayAfter = visit.AddDays(1);

        Assert.True(EarlyStart.IsNeeded(visit, summerEvening));
        Assert.False(EarlyStart.IsNeeded(dayAfter, summerEvening));
    }

    [Fact]
    public void Wording_IsExactlyAsApproved() =>
        Assert.Equal(
            "I want the work to start before my 14 days to cancel have ended. I understand that if I cancel after the work has started, I may have to pay for what has been done. Once the work is finished, I can no longer cancel.",
            EarlyStart.Wording);
}
