using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>A customer's address, as given for a booking. Each value is already checked by its Domain type.</summary>
public sealed class StoredAddress
{
    public Guid Id { get; init; }

    public required Guid CustomerId { get; init; }

    [MaxLength(AddressLine.MostCharacters)]
    public required string Line1 { get; init; }

    [MaxLength(AddressLine.MostCharacters)]
    public string? Line2 { get; init; }

    [MaxLength(AddressLine.MostCharacters)]
    public required string Town { get; init; }

    /// <summary>In standard form, such as "ZZ1 1AB". It comes from the estimate.</summary>
    [MaxLength(8)]
    public required string Postcode { get; init; }
}
