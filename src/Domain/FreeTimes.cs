namespace Domain;

/// <summary>
/// The start times that will really work, leaving time to drive between visits (story S4).
/// The drive from base to the first visit, and home from the last, blocks nothing.
/// A start next to a visit at a place with no known drive is not free.
/// </summary>
public static class FreeTimes
{
    /// <summary>Every free start from now to the furthest day ahead, earliest first, in UTC.</summary>
    public static async Task<IReadOnlyList<DateTimeOffset>> ListAsync(FreeTimesQuery query, CancellationToken cancellationToken)
    {
        Validate(query);
        DriveMemo drives = new(query.Drives);
        List<DateTimeOffset> free = [];
        foreach (DateTimeOffset start in Candidates(query.Settings, query.Clock.GetUtcNow()))
        {
            if (await IsFreeAsync(query, start, drives, cancellationToken))
            {
                free.Add(start);
            }
        }

        return free;
    }

    /// <summary>The same rules for one start, for when a time is held or a request is sent.</summary>
    public static async Task<bool> IsFreeAsync(FreeTimesQuery query, DateTimeOffset start, CancellationToken cancellationToken)
    {
        Validate(query);
        return await IsFreeAsync(query, start, new DriveMemo(query.Drives), cancellationToken);
    }

    private static void Validate(FreeTimesQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(query.VisitLength, TimeSpan.Zero);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.Place);
        ArgumentNullException.ThrowIfNull(query.Clock);
        ArgumentNullException.ThrowIfNull(query.Settings);
        ArgumentNullException.ThrowIfNull(query.Diary);
        ArgumentNullException.ThrowIfNull(query.Drives);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(query.Settings.StartEvery, TimeSpan.Zero);
    }

    /// <summary>Each start on the grid inside working hours, on every day up to the furthest ahead.</summary>
    private static IEnumerable<DateTimeOffset> Candidates(DiarySettings settings, DateTimeOffset now)
    {
        DateOnly today = UkTime.DateOf(now);
        long firstSlot = (settings.DayStarts.Ticks + settings.StartEvery.Ticks - 1) / settings.StartEvery.Ticks;
        for (DateOnly day = today; day <= today.AddDays(settings.FurthestAheadDays); day = day.AddDays(1))
        {
            for (TimeSpan time = settings.StartEvery * firstSlot; time < settings.DayEnds.ToTimeSpan(); time += settings.StartEvery)
            {
                if (UkTime.ToUtc(day, time) is { } start)
                {
                    yield return start;
                }
            }
        }
    }

    private static async Task<bool> IsFreeAsync(FreeTimesQuery query, DateTimeOffset start, DriveMemo drives, CancellationToken cancellationToken)
    {
        BookingSlot visit = new(start.ToUniversalTime(), start.ToUniversalTime() + query.VisitLength);
        if (!InWorkingHours(query.Settings, visit) || !InBookingWindow(query, visit) || query.Diary.Any(entry => entry.Slot.Overlaps(visit)))
        {
            return false;
        }

        return await LeavesGapBeforeAsync(query, visit, drives, cancellationToken)
            && await LeavesGapAfterAsync(query, visit, drives, cancellationToken);
    }

    /// <summary>Rule 1: on the grid, and inside working hours on one working day.</summary>
    private static bool InWorkingHours(DiarySettings settings, BookingSlot visit)
    {
        DateTimeOffset start = UkTime.FromUtc(visit.StartsAt);
        DateTimeOffset end = UkTime.FromUtc(visit.EndsAt);
        return settings.WorkingDays.Contains(start.DayOfWeek)
            && start.TimeOfDay.Ticks % settings.StartEvery.Ticks == 0
            && start.TimeOfDay >= settings.DayStarts.ToTimeSpan()
            && end.Date == start.Date
            && end.TimeOfDay <= settings.DayEnds.ToTimeSpan();
    }

    /// <summary>Rule 2: the shortest notice, which may be met exactly, and the furthest day ahead.</summary>
    private static bool InBookingWindow(FreeTimesQuery query, BookingSlot visit)
    {
        DateTimeOffset now = query.Clock.GetUtcNow();
        return visit.StartsAt >= now + query.Settings.ShortestNotice
            && UkTime.DateOf(visit.StartsAt) <= UkTime.DateOf(now).AddDays(query.Settings.FurthestAheadDays);
    }

    /// <summary>Rule 4: the nearest visit before, that day, ends in time to drive here and set up. Blocks are looked past.</summary>
    private static async Task<bool> LeavesGapBeforeAsync(FreeTimesQuery query, BookingSlot visit, DriveMemo drives, CancellationToken cancellationToken)
    {
        DateOnly day = UkTime.DateOf(visit.StartsAt);
        DiaryEntry? before = query.Diary
            .Where(entry => entry.Place is not null && entry.Slot.EndsAt <= visit.StartsAt && UkTime.DateOf(entry.Slot.EndsAt) == day)
            .MaxBy(entry => entry.Slot.EndsAt);
        if (before?.Place is not { } from)
        {
            return true;
        }

        TimeSpan? drive = await drives.BetweenAsync(from, query.Place, cancellationToken);
        return drive is { } known && before.Slot.EndsAt + known + query.Settings.SetUpGap <= visit.StartsAt;
    }

    /// <summary>Rule 5: the nearest visit after, that day, starts late enough to drive there and set up. Blocks are looked past.</summary>
    private static async Task<bool> LeavesGapAfterAsync(FreeTimesQuery query, BookingSlot visit, DriveMemo drives, CancellationToken cancellationToken)
    {
        DateOnly day = UkTime.DateOf(visit.StartsAt);
        DiaryEntry? after = query.Diary
            .Where(entry => entry.Place is not null && entry.Slot.StartsAt >= visit.EndsAt && UkTime.DateOf(entry.Slot.StartsAt) == day)
            .MinBy(entry => entry.Slot.StartsAt);
        if (after?.Place is not { } to)
        {
            return true;
        }

        TimeSpan? drive = await drives.BetweenAsync(query.Place, to, cancellationToken);
        return drive is { } known && visit.EndsAt + known + query.Settings.SetUpGap <= after.Slot.StartsAt;
    }
}
