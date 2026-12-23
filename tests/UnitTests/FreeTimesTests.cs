using System.Globalization;
using Domain;
using Xunit;

namespace UnitTests;

public sealed class FreeTimesTests
{
    private static readonly DateTimeOffset ThursdayNine = Uk(2027, 1, 7, 9);
    private static readonly DateOnly Monday = new(2027, 1, 11);

    private static readonly DiaryEntry[] WorkedExample = [DiaryEntry.Reserved(Uk(2027, 1, 11, 10), Uk(2027, 1, 11, 12), "P2")];

    // S4.1
    [Theory]
    [InlineData("P2", "08:00 08:30", "12:30")]
    [InlineData("P1", "08:00 08:30", "12:30")]
    [InlineData("P3", "08:00", "13:00")]
    public async Task List_WorkedExample_MatchesTheTable(string place, string morning, string afternoonFrom)
    {
        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(Query(place, 60, WorkedExample), TestContext.Current.CancellationToken);

        IEnumerable<string> expected = morning.Split(' ').Concat(HalfHours(afternoonFrom, "16:00"));
        Assert.Equal(expected, OnDay(free, Monday));
    }

    // S4.2
    [Fact]
    public async Task List_EightHourVisit_FitsOnlyAnEmptyDayFromEightToNine()
    {
        IReadOnlyList<DateTimeOffset> busy = await FreeTimes.ListAsync(Query("P1", 480, WorkedExample), TestContext.Current.CancellationToken);
        IReadOnlyList<DateTimeOffset> empty = await FreeTimes.ListAsync(Query("P1", 480, []), TestContext.Current.CancellationToken);

        Assert.Empty(OnDay(busy, Monday));
        Assert.Equal(["08:00", "08:30", "09:00"], OnDay(empty, Monday));
    }

    // S4.3
    [Fact]
    public async Task List_FromThursdayMorning_RunsFromMondayToTheFourthOfMarch()
    {
        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(Query("P1", 60, []), TestContext.Current.CancellationToken);

        Assert.Equal(Uk(2027, 1, 11, 8), free[0]);
        Assert.Equal(new DateOnly(2027, 3, 4), UkTime.DateOf(free[^1]));
    }

    // S4.3
    [Fact]
    public async Task List_FromMondayMorning_StartsExactlyFortyEightHoursLater()
    {
        FreeTimesQuery query = Query("P1", 60, []) with { Clock = new FixedClock(Uk(2027, 1, 4, 9)) };

        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(query, TestContext.Current.CancellationToken);

        Assert.Equal(Uk(2027, 1, 6, 9), free[0]);
    }

    // S4.4
    [Fact]
    public async Task List_BlockAtNoon_OffersTimesThatTouchItButNotThatOverlap()
    {
        DiaryEntry[] diary = [DiaryEntry.Blocked(Uk(2027, 1, 11, 12), Uk(2027, 1, 11, 13))];

        List<string> free = OnDay(await FreeTimes.ListAsync(Query("P1", 60, diary), TestContext.Current.CancellationToken), Monday);

        Assert.Contains("11:00", free);
        Assert.Contains("13:00", free);
        Assert.DoesNotContain("11:30", free);
        Assert.DoesNotContain("12:00", free);
        Assert.DoesNotContain("12:30", free);
    }

    // S4.5
    [Fact]
    public async Task List_BlockAfterAVisit_StillLeavesTheDriveFromThatVisit()
    {
        DiaryEntry[] diary =
        [
            DiaryEntry.Reserved(Uk(2027, 1, 11, 9), Uk(2027, 1, 11, 10), "P2"),
            DiaryEntry.Blocked(Uk(2027, 1, 11, 10), Uk(2027, 1, 11, 10, 30)),
        ];

        List<string> free = OnDay(await FreeTimes.ListAsync(Query("P3", 60, diary), TestContext.Current.CancellationToken), Monday);

        Assert.DoesNotContain("10:30", free);
        Assert.Contains("11:00", free);
    }

    // I48.1
    [Fact]
    public async Task List_AcrossTheClocksGoingForward_GivesUkTimesInUtc()
    {
        FreeTimesQuery query = Query("P1", 60, []) with { Clock = new FixedClock(Uk(2027, 3, 22, 9)) };

        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(query, TestContext.Current.CancellationToken);

        Assert.Equal(new DateTimeOffset(2027, 3, 26, 8, 0, 0, TimeSpan.Zero), free.First(time => time.Day == 26));
        Assert.Equal(new DateTimeOffset(2027, 3, 29, 7, 0, 0, TimeSpan.Zero), free.First(time => time.Day == 29));
        Assert.All(free, time => Assert.Equal(TimeSpan.Zero, time.Offset));
    }

    // I48.2
    [Theory]
    [InlineData("P1")]
    [InlineData("P2")]
    [InlineData("P3")]
    public async Task IsFree_EachHalfHour_AgreesWithTheList(string place)
    {
        FreeTimesQuery query = Query(place, 60, WorkedExample);
        HashSet<DateTimeOffset> listed = [.. await FreeTimes.ListAsync(query, TestContext.Current.CancellationToken)];

        for (DateTimeOffset start = ThursdayNine; start < Uk(2027, 3, 5, 0); start = start.AddMinutes(30))
        {
            Assert.Equal(listed.Contains(start), await IsFree(query, start));
        }
    }

    // I48.2
    [Theory]
    [InlineData(8, 0, true)]
    [InlineData(8, 15, false)]
    [InlineData(7, 30, false)]
    [InlineData(16, 30, false)]
    public async Task IsFree_OnAnEmptyMonday_NeedsAStartOnTheGridInsideHours(int hour, int minute, bool expected) =>
        Assert.Equal(expected, await IsFree(Query("P1", 60, []), Uk(2027, 1, 11, hour, minute)));

    // S4.1
    [Fact]
    public async Task IsFree_OnASaturday_IsFalse() =>
        Assert.False(await IsFree(Query("P1", 60, []), Uk(2027, 1, 9, 8)));

    // S4.1
    [Fact]
    public async Task IsFree_VisitRunningIntoTheNextDay_IsFalse() =>
        Assert.False(await IsFree(Query("P1", 25 * 60, []), Uk(2027, 1, 11, 8)));

    // S4.1: with no known drive, the gap cannot be shown to fit.
    [Fact]
    public async Task IsFree_PlaceWithNoKnownDrive_OnlyOnDaysWithNoVisit()
    {
        FreeTimesQuery query = Query("PX", 60, WorkedExample);

        Assert.False(await IsFree(query, Uk(2027, 1, 11, 8)));
        Assert.False(await IsFree(query, Uk(2027, 1, 11, 14)));
        Assert.True(await IsFree(query, Uk(2027, 1, 12, 8)));
    }

    // S4.1: the gap rules only look at visits on the same day.
    [Fact]
    public async Task IsFree_VisitsOnOtherDays_NeedNoGap()
    {
        DiarySettings allDay = DiarySettings.Default with
        {
            WorkingDays = Enum.GetValues<DayOfWeek>().ToHashSet(),
            DayStarts = TimeOnly.MinValue,
            DayEnds = new TimeOnly(23, 59),
        };
        DiaryEntry[] diary =
        [
            DiaryEntry.Reserved(Uk(2027, 1, 10, 23), Uk(2027, 1, 10, 23, 50), "P3"),
            DiaryEntry.Reserved(Uk(2027, 1, 12, 0), Uk(2027, 1, 12, 1), "P3"),
        ];
        FreeTimesQuery query = Query("P2", 30, diary) with { Settings = allDay };

        Assert.True(await IsFree(query, Uk(2027, 1, 11, 0)));
        Assert.True(await IsFree(query, Uk(2027, 1, 11, 23)));
    }

    // I48.1
    [Fact]
    public async Task List_HourTheClocksSkip_IsLeftOut()
    {
        DiarySettings sundayNight = DiarySettings.Default with
        {
            WorkingDays = new HashSet<DayOfWeek> { DayOfWeek.Sunday },
            DayStarts = TimeOnly.MinValue,
            DayEnds = new TimeOnly(4, 0),
            ShortestNotice = TimeSpan.Zero,
        };
        FreeTimesQuery query = Query("P1", 30, []) with { Settings = sundayNight, Clock = new FixedClock(Uk(2027, 3, 26, 9)) };

        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(query, TestContext.Current.CancellationToken);

        Assert.Equal([0, 30, 60, 90, 120, 150], free.Where(time => time.Month == 3).Select(time => (int)(time - Utc(2027, 3, 28)).TotalMinutes));
    }

    // S4.1
    [Fact]
    public async Task List_DayStartingOffTheGrid_StartsAtTheNextGridTime()
    {
        FreeTimesQuery query = Query("P1", 60, []) with { Settings = DiarySettings.Default with { DayStarts = new TimeOnly(8, 10) } };

        Assert.Equal("08:30", OnDay(await FreeTimes.ListAsync(query, TestContext.Current.CancellationToken), Monday)[0]);
    }

    [Fact]
    public async Task List_AsksForEachDriveOnce()
    {
        FakeDriveTimes drives = new();

        await FreeTimes.ListAsync(Query("P3", 60, WorkedExample) with { Drives = drives }, TestContext.Current.CancellationToken);

        Assert.Equal(2, drives.Asked);
    }

    [Fact]
    public async Task List_NoVisitLengthOrPlace_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => FreeTimes.ListAsync(Query("P1", 0, []), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() => IsFree(Query(" ", 60, []), ThursdayNine));
    }

    [Fact]
    public void DiaryEntry_EndingBeforeItStartsOrReservedWithNoPlace_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DiaryEntry.Blocked(ThursdayNine, ThursdayNine));
        Assert.Throws<ArgumentException>(() => DiaryEntry.Reserved(ThursdayNine, ThursdayNine.AddHours(1), ""));
    }

    private static Task<bool> IsFree(FreeTimesQuery query, DateTimeOffset start) =>
        FreeTimes.IsFreeAsync(query, start, TestContext.Current.CancellationToken);

    private static FreeTimesQuery Query(string place, int minutes, IReadOnlyList<DiaryEntry> diary) =>
        new(TimeSpan.FromMinutes(minutes), place, new FixedClock(ThursdayNine), DiarySettings.Default, diary, new FakeDriveTimes());

    private static DateTimeOffset Uk(int year, int month, int day, int hour, int minute = 0) =>
        UkTime.ToUtc(new DateOnly(year, month, day), new TimeSpan(hour, minute, 0))!.Value;

    private static DateTimeOffset Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, TimeSpan.Zero);

    private static List<string> OnDay(IEnumerable<DateTimeOffset> times, DateOnly day) =>
        [.. times.Where(time => UkTime.DateOf(time) == day).Select(time => UkTime.FromUtc(time).ToString("HH:mm", CultureInfo.InvariantCulture))];

    private static IEnumerable<string> HalfHours(string first, string last)
    {
        for (TimeOnly time = TimeOnly.Parse(first, CultureInfo.InvariantCulture);
            time <= TimeOnly.Parse(last, CultureInfo.InvariantCulture);
            time = time.AddMinutes(30))
        {
            yield return time.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
