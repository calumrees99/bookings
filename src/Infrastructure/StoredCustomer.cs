using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>
/// A customer, found again by their email address whatever its capitals. The name and phone are the ones first given:
/// a later booking keeps its own and never changes these.
/// </summary>
public sealed class StoredCustomer
{
    public Guid Id { get; init; }

    [MaxLength(PersonName.MostCharacters)]
    public required string Name { get; init; }

    /// <summary>As first typed, without spaces at either end.</summary>
    [MaxLength(EmailAddress.MostCharacters)]
    public required string Email { get; init; }

    /// <summary>See <see cref="EmailAddress.Key"/>. No two customers share one.</summary>
    [MaxLength(EmailAddress.MostCharacters)]
    public required string EmailKey { get; init; }

    /// <summary>Digits only, starting with 0.</summary>
    [MaxLength(11)]
    public required string Phone { get; init; }

    /// <summary>In UTC.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
