using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>A question or a job that cannot be priced online, sent from the enquiry form. Each value is already checked by its Domain type.</summary>
public sealed class Enquiry
{
    public Guid Id { get; init; }

    [MaxLength(PersonName.MostCharacters)]
    public required string Name { get; init; }

    [MaxLength(EmailAddress.MostCharacters)]
    public required string Email { get; init; }

    /// <summary>Digits only, starting with 0.</summary>
    [MaxLength(11)]
    public string? Phone { get; init; }

    /// <summary>In standard form, such as "ZZ1 1AB". It need not be in the postcode table.</summary>
    [MaxLength(8)]
    public string? Postcode { get; init; }

    [MaxLength(MessageText.MostCharacters)]
    public required string Message { get; init; }

    /// <summary>Stored as its name, such as "New".</summary>
    public EnquiryState State { get; set; }

    /// <summary>When the enquiry arrived, in UTC.</summary>
    public DateTimeOffset ReceivedAt { get; init; }
}
