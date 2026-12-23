using System.Globalization;
using Domain;
using Infrastructure;

namespace Web;

/// <summary>The free start times for a saved estimate's visit, a week at a time (story S4).</summary>
public sealed class QuoteTimes(StoredDiary diary, IDriveTimes drives, TimeProvider time)
{
    public const string WeekFormat = "yyyy-MM-dd";

    /// <summary>How a start is sent back to hold it: the UTC time, such as "2027-03-29T07:00Z".</summary>
    private const string StartFormat = "yyyy-MM-dd'T'HH:mm'Z'";

    /// <summary>The address of the week that starts on <paramref name="monday"/>.</summary>
    public static string Address(DateOnly monday) =>
        $"/quote?step=time&week={monday.ToString(WeekFormat, CultureInfo.InvariantCulture)}";

    /// <summary>The value a button sends to hold the start at <paramref name="start"/> UK time on <paramref name="date"/>.</summary>
    public static string StartValue(DateOnly date, TimeOnly start) =>
        UkTime.ToUtc(date, start.ToTimeSpan())?.ToString(StartFormat, CultureInfo.InvariantCulture) ?? "";

    /// <summary>The start a button sent, or null when it is not one.</summary>
    public static DateTimeOffset? ParseStart(string? value) =>
        DateTimeOffset.TryParseExact(
            value, StartFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset start)
            ? start
            : null;

    /// <summary>
    /// The week asked for, such as "2027-01-11", or the first with a free time when it is missing, not a date or out of reach.
    /// The browser's <paramref name="ownHold"/> does not block its times.
    /// </summary>
    public async Task<QuoteWeek> FindAsync(StoredEstimate estimate, string? week, Guid? ownHold, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        DiarySettings settings = await diary.ReadSettingsAsync(cancellationToken);
        DateTimeOffset now = time.GetUtcNow();

        // A visit cannot start before now, and the gap rules look only at the same day, so this covers every start offered.
        IReadOnlyList<DiaryEntry> entries = await diary.ReadAsync(now, now.AddDays(settings.FurthestAheadDays + 2), ownHold, cancellationToken);
        FreeTimesQuery query = new(estimate.Visit, estimate.Postcode, time, settings, entries, drives);
        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(query, cancellationToken);
        DateOnly? asked = DateOnly.TryParseExact(week, WeekFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? date
            : null;
        return new QuoteWeek(FreeWeek.Choose(free, UkTime.DateOf(now), settings, asked), settings.FurthestAheadDays);
    }
}
