using Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Infrastructure;

/// <summary>
/// Makes and finds holds (story S5). Checking the free time rules and saving a hold is one step in the database, under
/// the diary lock that <see cref="StoredDiary"/> describes.
/// </summary>
public sealed class StoredHolds(AppDbContext database, StoredDiary diary, TimeProvider time)
{
    /// <summary>
    /// Holds <paramref name="start"/> for the estimate's visit, and releases <paramref name="replacing"/>, only if the
    /// start is free. Null when it is not, and then nothing has changed.
    /// </summary>
    public async Task<StoredHold?> HoldAsync(StoredEstimate estimate, DateTimeOffset start, Guid? replacing, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await diary.LockAsync(cancellationToken);
        if (!await diary.IsFreeAsync(estimate, start, replacing, cancellationToken))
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
}
