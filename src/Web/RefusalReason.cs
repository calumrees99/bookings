using Domain;

namespace Web;

/// <summary>Why a job has no estimate, in plain words for the customer.</summary>
public static class RefusalReason
{
    public static NoPriceReason From(EstimateRefusal refusal) => refusal switch
    {
        EstimateRefusal.UnitsOutOfRange => NoPriceReason.UnitsOutOfRange,
        EstimateRefusal.BathOrShowerRoom => NoPriceReason.BathOrShowerRoom,
        EstimateRefusal.OutsideServiceArea => NoPriceReason.OutsideServiceArea,
    };

    public static string For(PricedJob job, NoPriceReason reason)
    {
        ArgumentNullException.ThrowIfNull(job);
        return reason switch
        {
            NoPriceReason.UnitsOutOfRange =>
                $"We can price up to {job.MostUnits} {job.UnitName} online. For more, the electrician needs to talk the job through with you.",
            NoPriceReason.BathOrShowerRoom =>
                "Work in a room with a bath or shower has extra safety rules, so the electrician needs to talk the job through with you.",
            NoPriceReason.OutsideServiceArea =>
                "That postcode is further away than we can price online, so the electrician needs to check whether we can come.",
            NoPriceReason.UnknownPostcode =>
                "We could not find that postcode, so we cannot work out how far away the job is.",
        };
    }
}
