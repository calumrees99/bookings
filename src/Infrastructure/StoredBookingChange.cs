using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

/// <summary>An entry in a booking's history: what changed, who changed it and when. It is never changed or deleted.</summary>
public sealed class StoredBookingChange
{
    public const string ByCustomer = "Customer";

    public Guid Id { get; init; }

    public required Guid BookingId { get; init; }

    /// <summary>Such as "Requested".</summary>
    [MaxLength(200)]
    public required string Change { get; init; }

    /// <summary>Such as <see cref="ByCustomer"/>.</summary>
    [MaxLength(50)]
    public required string ChangedBy { get; init; }

    /// <summary>In UTC.</summary>
    public required DateTimeOffset ChangedAt { get; init; }
}
