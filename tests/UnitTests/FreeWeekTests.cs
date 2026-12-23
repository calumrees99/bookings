using Domain;
using Xunit;

namespace UnitTests;

public sealed class FreeWeekTests
{
    private static readonly DateOnly Today = new(2027, 1, 7);
    private static readonly DateOnly FirstMonday = new(2027, 1, 4);
    private static readonly DateOnly LastMonday = new(2027, 3, 1);

    // I49.1: from Thursday 7 January the first free start is on Monday 11 January.
    [Fact]
    public async Task Choose_NothingAsked_ShowsTheFirstWeekWithAFreeTime()
    {
        FreeWeek week = FreeWeek.Choose(await ListAsync(), Today, DiarySettings.Default, null)!;

        Assert.Equal(new DateOnly(2027, 1, 11), week.Monday);
        Assert.Equal(new DateOnly(2027, 1, 4), week.Previous);
        Assert.Equal(new DateOnly(2027, 1, 18), week.Next);
        Assert.Equal(5, week.Days.Count);
        Assert.Equal(new DateOnly(2027, 1, 11), week.Days[0].Date);
        Assert.Equal(new TimeOnly(8, 0), week.Days[0].Starts[0]);
        Assert.Equal(new TimeOnly(16, 0), week.Days[0].Starts[^1]);
        Assert.Equal(17, week.Days[0].Starts.Count);
    }

    // I49.3
    [Theory]
    [InlineData(2027, 1, 4, 2027, 1, 4)]
    [InlineData(2027, 1, 20, 2027, 1, 18)]
    [InlineData(2027, 3, 7, 2027, 3, 1)]
    [InlineData(2027, 1, 3, 2027, 1, 11)]
    [InlineData(2027, 3, 8, 2027, 1, 11)]
    [InlineData(2026, 1, 1, 2027, 1, 11)]
    public async Task Choose_AskedForADay_ShowsItsWeekOnlyInsideTheLimits(int year, int month, int day, int shownYear, int shownMonth, int shownDay)
    {
        FreeWeek week = FreeWeek.Choose(await ListAsync(), Today, DiarySettings.Default, new DateOnly(year, month, day))!;

        Assert.Equal(new DateOnly(shownYear, shownMonth, shownDay), week.Monday);
    }

    // I49.3
    [Fact]
    public async Task Choose_FirstAndLastWeeks_LinkOnlyInwards()
    {
        IReadOnlyList<DateTimeOffset> free = await ListAsync();

        FreeWeek first = FreeWeek.Choose(free, Today, DiarySettings.Default, FirstMonday)!;
        FreeWeek last = FreeWeek.Choose(free, Today, DiarySettings.Default, LastMonday)!;

        Assert.Empty(first.Days);
        Assert.Null(first.Previous);
        Assert.Equal(new DateOnly(2027, 1, 11), first.Next);
        Assert.Equal(new DateOnly(2027, 2, 22), last.Previous);
        Assert.Null(last.Next);
        Assert.Equal(new DateOnly(2027, 3, 4), last.Days[^1].Date);
    }

    // S4.7
    [Fact]
    public void Choose_NoFreeTimes_IsNull() =>
        Assert.Null(FreeWeek.Choose([], Today, DiarySettings.Default, null));

    // A week shown in summer time keeps the UK times of day.
    [Fact]
    public void Choose_InSummerTime_GivesUkTimesOfDay()
    {
        DateTimeOffset start = new(2027, 6, 7, 7, 0, 0, TimeSpan.Zero);

        FreeWeek week = FreeWeek.Choose([start], new DateOnly(2027, 6, 1), DiarySettings.Default, null)!;

        FreeDay day = Assert.Single(week.Days);
        Assert.Equal(new DateOnly(2027, 6, 7), day.Date);
        Assert.Equal([new TimeOnly(8, 0)], day.Starts);
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(7, 4)]
    [InlineData(10, 4)]
    [InlineData(11, 11)]
    public void MondayOf_AnyDay_IsTheMondayOnOrBeforeIt(int day, int monday) =>
        Assert.Equal(new DateOnly(2027, 1, monday), FreeWeek.MondayOf(new DateOnly(2027, 1, day)));

    private static Task<IReadOnlyList<DateTimeOffset>> ListAsync() =>
        FreeTimes.ListAsync(
            new FreeTimesQuery(TimeSpan.FromHours(1), "P1", new FixedClock(new DateTimeOffset(2027, 1, 7, 9, 0, 0, TimeSpan.Zero)), DiarySettings.Default, [], new FakeDriveTimes()),
            TestContext.Current.CancellationToken);
}
