using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>The one place that reads the diary: blocked time and live holds. Bookings are to be added here beside them.</summary>
public sealed class StoredDiary(AppDbContext database, TimeProvider time)
{
    public async Task<DiarySettings> ReadSettingsAsync(CancellationToken cancellationToken) =>
        (await database.BusinessSettings.AsNoTracking().SingleAsync(cancellationToken)).ToDiarySettings();

    /// <summary>
    /// Every entry that overlaps the period, earliest first. A live hold is reserved time at the customer's place.
    /// <paramref name="ownHold"/> is left out, so that a browser's own hold never blocks the times it is shown.
    /// </summary>
    public async Task<IReadOnlyList<DiaryEntry>> ReadAsync(DateTimeOffset from, DateTimeOffset to, Guid? ownHold, CancellationToken cancellationToken)
    {
        // EF fetches only the start and end for this last step, so the reason never leaves the database.
        List<DiaryEntry> blocks = await database.BlockedTimes.AsNoTracking()
            .Where(block => block.StartsAt < to && block.EndsAt > from)
            .Select(block => DiaryEntry.Blocked(block.StartsAt, block.EndsAt))
            .ToListAsync(cancellationToken);

        // The same test as HoldExpiry.IsLive, written so that the database can run it.
        DateTimeOffset now = time.GetUtcNow();
        Guid own = ownHold ?? Guid.Empty;
        List<DiaryEntry> holds = await database.Holds.AsNoTracking()
            .Where(hold => hold.StartsAt < to && hold.EndsAt > from && now < hold.HeldUntil && hold.Id != own)
            .Join(database.Estimates, hold => hold.EstimateId, estimate => estimate.Id, (hold, estimate) => new { hold.StartsAt, hold.EndsAt, estimate.Postcode })
            .Select(hold => DiaryEntry.Reserved(hold.StartsAt, hold.EndsAt, hold.Postcode))
            .ToListAsync(cancellationToken);
        return [.. blocks.Concat(holds).OrderBy(entry => entry.Slot.StartsAt)];
    }
}
