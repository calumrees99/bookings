namespace Domain;

/// <summary>What the customer asked for. Answers to questions the job does not ask are ignored.</summary>
public sealed record EstimateRequest
{
    public required string JobCode { get; init; }

    public required int Units { get; init; }

    public bool InBathOrShowerRoom { get; init; }

    public bool CeilingOver3Metres { get; init; }

    public PropertyAge PropertyAge { get; init; }

    public required TimeSpan Drive { get; init; }

    public required bool VatRegistered { get; init; }
}
