using Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Infrastructure;

/// <summary>
/// Makes and finds holds (story S5). Checking the free time rules and saving a hold is one step in the database, under a
/// lock that the database keeps, so that two copies of the website can never hold clashing times. Anything else that
/// takes diary time must take the same lock.
/// </summary>
public sealed class StoredHolds(AppDbContext database, StoredDiary diary, IDriveTimes drives, TimeProvider time)
{
    private const string DiaryLock = "Diary";

    // Each hold keeps the lock for a few queries, so a wait this long means something is wrong.
    private const int LockWaitMilliseconds = 30_000;

    /// <summary>
    /// Holds <paramref name="start"/> for the estimate's visit, and releases <paramref name="replacing"/>, only if the
    /// start is free. Null when it is not, and then nothing has changed.
    /// </summary>
    public async Task<StoredHold?> HoldAsync(StoredEstimate estimate, DateTimeOffset start, Guid? replacing, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await LockDiaryAsync(cancellationToken);
        if (!await IsFreeAsync(estimate, start, replacing, cancellationToken))
        {
            return null;
        }

        if (replacing is { } old)
        {
            await database.Holds.Where(hold => hold.Id == old).ExecuteDeleteAsync(cancellationToken);
        }

        StoredHold made = new()
        {
            Id = Guid.NewGuid(),
            EstimateId = estimate.Id,
            StartsAt = start.ToUniversalTime(),
            EndsAt = start.ToUniversalTime() + estimate.Visit,
            HeldUntil = HoldExpiry.EndsAt(time.GetUtcNow()),
        };
        database.Holds.Add(made);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return made;
    }

    /// <summary>The hold, while it is live and belongs to the estimate.</summary>
    public async Task<StoredHold?> FindLiveAsync(Guid id, Guid estimateId, CancellationToken cancellationToken)
    {
        StoredHold? hold = await database.Holds.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == id && row.EstimateId == estimateId, cancellationToken);
        return hold is not null && HoldExpiry.IsLive(hold.HeldUntil, time.GetUtcNow()) ? hold : null;
    }

    /// <summary>Waits for the diary lock, which is kept until the current transaction ends.</summary>
    private async Task LockDiaryAsync(CancellationToken cancellationToken) =>
        await database.Database.ExecuteSqlAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = {DiaryLock}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = {LockWaitMilliseconds};
            IF @result < 0 THROW 50000, 'The diary lock was not granted.', 1;
            """,
            cancellationToken);

    private async Task<bool> IsFreeAsync(StoredEstimate estimate, DateTimeOffset start, Guid? replacing, CancellationToken cancellationToken)
    {
        DiarySettings settings = await diary.ReadSettingsAsync(cancellationToken);

        // The gap rules look only at the same day, so a day either side covers every entry they use.
        IReadOnlyList<DiaryEntry> entries = await diary.ReadAsync(start.AddDays(-1), start.AddDays(2), replacing, cancellationToken);
        FreeTimesQuery query = new(estimate.Visit, estimate.Postcode, time, settings, entries, drives);
        return await FreeTimes.IsFreeAsync(query, start, cancellationToken);
    }
}
