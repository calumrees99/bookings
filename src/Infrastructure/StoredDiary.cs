using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>The one place that reads the diary. Holds and bookings are to be added here beside blocked time.</summary>
public sealed class StoredDiary(AppDbContext database)
{
    public async Task<DiarySettings> ReadSettingsAsync(CancellationToken cancellationToken) =>
        (await database.BusinessSettings.AsNoTracking().SingleAsync(cancellationToken)).ToDiarySettings();

    /// <summary>Every entry that overlaps the period, earliest first.</summary>
    public async Task<IReadOnlyList<DiaryEntry>> ReadAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        // EF fetches only the start and end for this last step, so the reason never leaves the database.
        return await database.BlockedTimes.AsNoTracking()
            .Where(block => block.StartsAt < to && block.EndsAt > from)
            .OrderBy(block => block.StartsAt)
            .Select(block => DiaryEntry.Blocked(block.StartsAt, block.EndsAt))
            .ToListAsync(cancellationToken);
    }
}
