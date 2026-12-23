namespace Domain;

/// <summary>Either an estimate or the reason there is none.</summary>
public sealed record EstimateResult
{
    private EstimateResult(Estimate? estimate, EstimateRefusal? refusal)
    {
        Estimate = estimate;
        Refusal = refusal;
    }

    public Estimate? Estimate { get; }

    public EstimateRefusal? Refusal { get; }

    public static EstimateResult Of(Estimate estimate) => new(estimate, null);

    public static EstimateResult Refused(EstimateRefusal refusal) => new(null, refusal);
}
