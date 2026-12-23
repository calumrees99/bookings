using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

/// <summary>
/// The internet address that sent one booking request, kept only to count requests (story S5). It is never logged,
/// is not linked to the booking, and is deleted within an hour of being 24 hours old. See <see cref="Domain.SenderWindow"/>.
/// </summary>
public sealed class StoredSender
{
    /// <summary>Long enough for any IPv6 address written as text.</summary>
    public const int MostCharacters = 45;

    public Guid Id { get; init; }

    /// <summary>Empty when the address is not known, so that all such requests share one count.</summary>
    [MaxLength(MostCharacters)]
    public required string InternetAddress { get; init; }

    /// <summary>In UTC.</summary>
    public required DateTimeOffset SentAt { get; init; }
}
