using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>
/// A visit the customer asked for (story S5). It keeps the name and phone typed for it, which may differ from the
/// customer's. One estimate makes at most one booking. Times are UTC. Only <see cref="StoredBookings"/> makes one.
/// </summary>
public sealed class StoredBooking
{
    public const int EarlyStartWordingMostCharacters = 1000;

    public Guid Id { get; init; }

    /// <summary>See <see cref="BookingReference"/>. No two bookings share one.</summary>
    [MaxLength(BookingReference.Length)]
    public required string Reference { get; init; }

    /// <summary>Stored as its name, such as "Requested".</summary>
    public required BookingState State { get; init; }

    public required Guid EstimateId { get; init; }

    public required Guid CustomerId { get; init; }

    public required Guid AddressId { get; init; }

    public required DateTimeOffset StartsAt { get; init; }

    public required DateTimeOffset EndsAt { get; init; }

    [MaxLength(PersonName.MostCharacters)]
    public required string Name { get; init; }

    /// <summary>Digits only, starting with 0.</summary>
    [MaxLength(11)]
    public required string Phone { get; init; }

    [MaxLength(MessageText.MostCharacters)]
    public string? AccessNotes { get; init; }

    public required DateTimeOffset RequestedAt { get; init; }

    /// <summary>See <see cref="AnswerDeadline"/>.</summary>
    public required DateTimeOffset AnswerBy { get; init; }

    /// <summary>When the customer ticked the box to start within the 14 days to cancel. Null when the box was not needed.</summary>
    public DateTimeOffset? EarlyStartAgreedAt { get; init; }

    /// <summary>The exact words shown beside that box, so that a later change of <see cref="EarlyStart.Wording"/> never alters what was agreed.</summary>
    [MaxLength(EarlyStartWordingMostCharacters)]
    public string? EarlyStartWording { get; init; }
}
