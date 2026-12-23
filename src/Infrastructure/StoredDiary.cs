using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>
/// The one place that reads the diary: blocked time, live holds and requested bookings. Anything that takes diary time
/// must check the free time rules here and save inside one transaction that has called <see cref="LockAsync"/>, so
/// that two copies of the website can never take clashing times.
/// </summary>
public sealed class StoredDiary(AppDbContext database, IDriveTimes drives, TimeProvider time)
{
    private const string DiaryLock = "Diary";

    // Each check keeps the lock for a few queries, so a wait this long means something is wrong.
    private const int LockWaitMilliseconds = 30_000;

    public async Task<DiarySettings> ReadSettingsAsync(CancellationToken cancellationToken) =>
        (await database.BusinessSettings.AsNoTracking().SingleAsync(cancellationToken)).ToDiarySettings();

    /// <summary>
    /// Every entry that overlaps the period, earliest first. A live hold, and a requested booking until its answer
    /// deadline, are reserved time at the customer's place. <paramref name="ownHold"/> is left out, so that a
    /// browser's own hold never blocks the times it is shown.
    /// </summary>
    public async Task<IReadOnlyList<DiaryEntry>> ReadAsync(DateTimeOffset from, DateTimeOffset to, Guid? ownHold, CancellationToken cancellationToken) =>
        await ReadEntriesAsync(from, to, ownHold, countHolds: true, cancellationToken);

    private async Task<IReadOnlyList<DiaryEntry>> ReadEntriesAsync(DateTimeOffset from, DateTimeOffset to, Guid? ownHold, bool countHolds, CancellationToken cancellationToken)
    {
        // EF fetches only the start and end for this last step, so the reason never leaves the database.
        List<DiaryEntry> blocks = await database.BlockedTimes.AsNoTracking()
            .Where(block => block.StartsAt < to && block.EndsAt > from)
            .Select(block => DiaryEntry.Blocked(block.StartsAt, block.EndsAt))
            .ToListAsync(cancellationToken);

        // The same tests as HoldExpiry.IsLive and AnswerDeadline.IsOpen, written so that the database can run them.
        DateTimeOffset now = time.GetUtcNow();
        Guid own = ownHold ?? Guid.Empty;
        List<DiaryEntry> holds = await database.Holds.AsNoTracking()
            .Where(hold => countHolds && hold.StartsAt < to && hold.EndsAt > from && now < hold.HeldUntil && hold.Id != own)
            .Join(database.Estimates, hold => hold.EstimateId, estimate => estimate.Id, (hold, estimate) => new { hold.StartsAt, hold.EndsAt, estimate.Postcode })
            .Select(hold => DiaryEntry.Reserved(hold.StartsAt, hold.EndsAt, hold.Postcode))
            .ToListAsync(cancellationToken);
        List<DiaryEntry> requests = await database.Bookings.AsNoTracking()
            .Where(booking => booking.StartsAt < to && booking.EndsAt > from && booking.State == BookingState.Requested && now < booking.AnswerBy)
            .Join(database.Addresses, booking => booking.AddressId, address => address.Id, (booking, address) => new { booking.StartsAt, booking.EndsAt, address.Postcode })
            .Select(booking => DiaryEntry.Reserved(booking.StartsAt, booking.EndsAt, booking.Postcode))
            .ToListAsync(cancellationToken);
        return [.. blocks.Concat(holds).Concat(requests).OrderBy(entry => entry.Slot.StartsAt)];
    }

    /// <summary>Waits for the diary lock, which is kept until the current transaction ends.</summary>
    public async Task LockAsync(CancellationToken cancellationToken) =>
        await database.Database.ExecuteSqlAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = {DiaryLock}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {LockWaitMilliseconds};
            IF @result < 0 THROW 50000, 'The diary lock was not granted.', 1;
            """,
            cancellationToken);

    /// <summary>The free time rules for the estimate's visit at <paramref name="start"/>, as if <paramref name="ownHold"/> were not there.</summary>
    public async Task<bool> IsFreeAsync(StoredEstimate estimate, DateTimeOffset start, Guid? ownHold, CancellationToken cancellationToken) =>
        await CheckRulesAsync(estimate, start, ownHold, countHolds: true, cancellationToken);

    /// <summary>
    /// The free time rules for sending a request for a held time. Other holds are not counted: each was checked
    /// against this one when it was made, and should two ever clash, the first request sent takes the time.
    /// </summary>
    public async Task<bool> IsFreeForRequestAsync(StoredEstimate estimate, DateTimeOffset start, CancellationToken cancellationToken) =>
        await CheckRulesAsync(estimate, start, ownHold: null, countHolds: false, cancellationToken);

    private async Task<bool> CheckRulesAsync(StoredEstimate estimate, DateTimeOffset start, Guid? ownHold, bool countHolds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        DiarySettings settings = await ReadSettingsAsync(cancellationToken);

        // The gap rules look only at the same day, so a day either side covers every entry they use.
        IReadOnlyList<DiaryEntry> entries = await ReadEntriesAsync(start.AddDays(-1), start.AddDays(2), ownHold, countHolds, cancellationToken);
        FreeTimesQuery query = new(estimate.Visit, estimate.Postcode, time, settings, entries, drives);
        return await FreeTimes.IsFreeAsync(query, start, cancellationToken);
    }
}
