using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>
/// Finds waiting messages, and lets one copy of the website at a time send each (story S9). A copy claims a message
/// with one conditional update, so two copies cannot both claim it. A claim lasts a short time, after which another copy
/// may take the message over: so a copy that stops part way loses nothing. A copy that stops after the mail service
/// accepted a message and before it was marked sent leads to a repeat, which is better than a loss.
/// </summary>
public sealed class StoredMessages(AppDbContext database, TimeProvider time)
{
    /// <summary>The IDs of up to <paramref name="count"/> waiting messages that nobody holds a live claim on, oldest first.</summary>
    public async Task<List<Guid>> FindWaitingAsync(int count, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        return await Claimable(now)
            .OrderBy(message => message.CreatedAt)
            .Select(message => message.Id)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Claims the message for <paramref name="claimant"/> until <paramref name="length"/> from now, and returns it.
    /// Null when it is sent or another copy holds a live claim.
    /// </summary>
    public async Task<StoredMessage?> ClaimAsync(Guid id, Guid claimant, TimeSpan length, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        int claimed = await Claimable(now)
            .Where(message => message.Id == id)
            .ExecuteUpdateAsync(
                update => update.SetProperty(message => message.ClaimedBy, claimant).SetProperty(message => message.ClaimedUntil, now + length),
                cancellationToken);
        return claimed == 1
            ? await database.Messages.AsNoTracking().SingleAsync(message => message.Id == id && message.ClaimedBy == claimant, cancellationToken)
            : null;
    }

    /// <summary>Records that the message was sent, and removes its recipient and text. False when the claim was lost.</summary>
    public async Task<bool> MarkSentAsync(Guid id, Guid claimant, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        int marked = await database.Messages
            .Where(message => message.Id == id && message.ClaimedBy == claimant && message.State == MessageState.Waiting)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(message => message.State, MessageState.Sent)
                    .SetProperty(message => message.SentAt, now)
                    .SetProperty(message => message.Attempts, message => message.Attempts + 1)
                    .SetProperty(message => message.ClaimedBy, (Guid?)null)
                    .SetProperty(message => message.ClaimedUntil, (DateTimeOffset?)null)
                    .SetProperty(message => message.To, (string?)null)
                    .SetProperty(message => message.Subject, (string?)null)
                    .SetProperty(message => message.Text, (string?)null)
                    .SetProperty(message => message.Html, (string?)null),
                cancellationToken);
        return marked == 1;
    }

    /// <summary>
    /// Counts a failed try. The message stays waiting, and the claim is kept until it runs out, so that it is not tried
    /// again at once.
    /// </summary>
    public async Task MarkNotSentAsync(Guid id, Guid claimant, CancellationToken cancellationToken) =>
        await database.Messages
            .Where(message => message.Id == id && message.ClaimedBy == claimant && message.State == MessageState.Waiting)
            .ExecuteUpdateAsync(update => update.SetProperty(message => message.Attempts, message => message.Attempts + 1), cancellationToken);

    private IQueryable<StoredMessage> Claimable(DateTimeOffset now) =>
        database.Messages.Where(message => message.State == MessageState.Waiting && (message.ClaimedUntil == null || message.ClaimedUntil <= now));
}
