namespace Infrastructure;

/// <summary>
/// A time kept for one browser's estimate while the customer gives their details (story S5). The visit length and
/// place come from the estimate, never from the browser. Times are UTC. Only <see cref="StoredHolds"/> makes one.
/// </summary>
public sealed class StoredHold
{
    public Guid Id { get; init; }

    public required Guid EstimateId { get; init; }

    public required DateTimeOffset StartsAt { get; init; }

    public required DateTimeOffset EndsAt { get; init; }

    /// <summary>When the hold ends, whether or not this row has been deleted by then. See <see cref="Domain.HoldExpiry"/>.</summary>
    public required DateTimeOffset HeldUntil { get; init; }
}
