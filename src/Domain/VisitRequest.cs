namespace Domain;

/// <summary>
/// What the emails about a new booking request say (story S9). <see cref="Name"/>, <see cref="Phone"/>,
/// <see cref="Address"/> and <see cref="AccessNotes"/> are as the customer typed them for this booking.
/// </summary>
public sealed record VisitRequest
{
    public required string Reference { get; init; }

    public required DateTimeOffset StartsAt { get; init; }

    public required DateTimeOffset AnswerBy { get; init; }

    /// <summary>Such as "Replace light fittings (3 lights)".</summary>
    public required string Job { get; init; }

    public required Money Low { get; init; }

    public required Money High { get; init; }

    public required bool VatIncluded { get; init; }

    public required PersonName Name { get; init; }

    public required PhoneNumber Phone { get; init; }

    /// <summary>The lines of the address, ending with the town and postcode.</summary>
    public required IReadOnlyList<string> Address { get; init; }

    public MessageText? AccessNotes { get; init; }

    public required string BusinessName { get; init; }

    /// <summary>As visitors see it, such as "07700 900000".</summary>
    public required string BusinessPhone { get; init; }
}
