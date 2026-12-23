using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>Deletes the internet addresses that sent booking requests, once they no longer count. See <see cref="SenderWindow"/>.</summary>
public sealed class StoredSenders(AppDbContext database, TimeProvider time)
{
    /// <summary>Deletes every address that is 24 hours old or older, and returns how many went.</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset after = SenderWindow.CountsAfter(time.GetUtcNow());
        return await database.Senders.Where(sender => sender.SentAt <= after).ExecuteDeleteAsync(cancellationToken);
    }
}
