using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

/// <summary>Time the electrician has taken out of the diary. Times are UTC.</summary>
public sealed class BlockedTime
{
    public Guid Id { get; init; }

    public required DateTimeOffset StartsAt { get; set; }

    public required DateTimeOffset EndsAt { get; set; }

    /// <summary>Private to the business. It is never shown to customers, so <see cref="StoredDiary"/> never reads it.</summary>
    [MaxLength(200)]
    public string? Reason { get; set; }
}
