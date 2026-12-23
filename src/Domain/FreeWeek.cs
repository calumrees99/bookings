namespace Domain;

/// <summary>
/// One week of free starts, Monday to Sunday, for the customer to look through (story S4).
/// <see cref="Previous"/> and <see cref="Next"/> are the Mondays of the weeks either side, when they are inside the limits.
/// </summary>
public sealed record FreeWeek(DateOnly Monday, IReadOnlyList<FreeDay> Days, DateOnly? Previous, DateOnly? Next)
{
    /// <summary>
    /// The asked-for week, or the first week with a free start when none is asked for or the one asked for is outside
    /// the weeks from today to the furthest day ahead. Null when there is no free start at all. A day in the middle of a
    /// week stands for that week.
    /// </summary>
    public static FreeWeek? Choose(IReadOnlyList<DateTimeOffset> free, DateOnly today, DiarySettings settings, DateOnly? asked)
    {
        ArgumentNullException.ThrowIfNull(free);
        ArgumentNullException.ThrowIfNull(settings);
        if (free.Count == 0)
        {
            return null;
        }

        DateOnly first = MondayOf(today);
        DateOnly last = MondayOf(today.AddDays(settings.FurthestAheadDays));
        DateOnly monday = asked is { } date && MondayOf(date) >= first && MondayOf(date) <= last
            ? MondayOf(date)
            : MondayOf(free.Min(UkTime.DateOf));
        List<FreeDay> days = [.. free
            .Select(UkTime.FromUtc)
            .Where(start => DateOnly.FromDateTime(start.DateTime) >= monday && DateOnly.FromDateTime(start.DateTime) < monday.AddDays(7))
            .OrderBy(start => start)
            .GroupBy(start => DateOnly.FromDateTime(start.DateTime))
            .Select(day => new FreeDay(day.Key, [.. day.Select(start => TimeOnly.FromDateTime(start.DateTime))]))];
        return new FreeWeek(
            monday,
            days,
            monday > first ? monday.AddDays(-7) : null,
            monday < last ? monday.AddDays(7) : null);
    }

    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
