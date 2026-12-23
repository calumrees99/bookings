using Domain;

namespace Web;

/// <summary>
/// The answers from a quote that could not be priced online, carried over to the enquiry form. Questions the job does
/// not ask have no answer.
/// </summary>
public sealed record CarriedQuote
{
    public required PricedJob Job { get; init; }

    public required NoPriceReason Reason { get; init; }

    /// <summary>1 for a job that does not ask how many.</summary>
    public required int Units { get; init; }

    public bool? InBathOrShowerRoom { get; init; }

    public bool? CeilingOver3Metres { get; init; }

    public PropertyAge? PropertyAge { get; init; }
}
