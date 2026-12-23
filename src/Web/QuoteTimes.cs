using System.Globalization;
using Domain;
using Infrastructure;

namespace Web;

/// <summary>The free start times for a saved estimate's visit, a week at a time (story S4).</summary>
public sealed class QuoteTimes(StoredDiary diary, IDriveTimes drives, TimeProvider time)
{
    public const string WeekFormat = "yyyy-MM-dd";

    /// <summary>The address of the week that starts on <paramref name="monday"/>.</summary>
    public static string Address(DateOnly monday) =>
        $"/quote?step=time&week={monday.ToString(WeekFormat, CultureInfo.InvariantCulture)}";

    /// <summary>The week asked for, such as "2027-01-11", or the first with a free time when it is missing, not a date or out of reach.</summary>
    public async Task<QuoteWeek> FindAsync(StoredEstimate estimate, string? week, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        DiarySettings settings = await diary.ReadSettingsAsync(cancellationToken);
        DateTimeOffset now = time.GetUtcNow();

        // A visit cannot start before now, and the gap rules look only at the same day, so this covers every start offered.
        IReadOnlyList<DiaryEntry> entries = await diary.ReadAsync(now, now.AddDays(settings.FurthestAheadDays + 2), cancellationToken);
        FreeTimesQuery query = new(estimate.Visit, estimate.Postcode, time, settings, entries, drives);
        IReadOnlyList<DateTimeOffset> free = await FreeTimes.ListAsync(query, cancellationToken);
        DateOnly? asked = DateOnly.TryParseExact(week, WeekFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? date
            : null;
        return new QuoteWeek(FreeWeek.Choose(free, UkTime.DateOf(now), settings, asked), settings.FurthestAheadDays);
    }
}
