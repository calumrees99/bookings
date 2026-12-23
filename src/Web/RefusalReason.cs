using Domain;

namespace Web;

/// <summary>Why a job has no estimate, in plain words for the customer.</summary>
public static class RefusalReason
{
    public const string UnknownPostcode = "We could not find that postcode, so we cannot work out how far away the job is.";

    public static string For(PricedJob job, EstimateRefusal refusal)
    {
        ArgumentNullException.ThrowIfNull(job);
        return refusal switch
        {
            EstimateRefusal.UnitsOutOfRange =>
                $"We can price up to {job.MostUnits} {job.UnitName} online. For more, the electrician needs to talk the job through with you.",
            EstimateRefusal.BathOrShowerRoom =>
                "Work in a room with a bath or shower has extra safety rules, so the electrician needs to talk the job through with you.",
            EstimateRefusal.OutsideServiceArea =>
                "That postcode is further away than we can price online, so the electrician needs to check whether we can come.",
        };
    }
}
