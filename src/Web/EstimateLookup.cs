using Infrastructure;

namespace Web;

/// <summary>The browser's current estimate. <see cref="Estimate"/> is set only when it is <see cref="EstimateState.Usable"/>.</summary>
public sealed record EstimateLookup(EstimateState State, StoredEstimate? Estimate)
{
    public static EstimateLookup None { get; } = new(EstimateState.None, null);
}
