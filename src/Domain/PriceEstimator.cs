namespace Domain;

/// <summary>Works out a price range and visit length before the customer gives any contact details (story S3).</summary>
public static class PriceEstimator
{
    private static readonly Money RoundPriceTo = Money.FromPounds(5);
    private static readonly TimeSpan RoundVisitTo = TimeSpan.FromMinutes(30);

    /// <exception cref="ArgumentException">The job is not on the price list.</exception>
    public static EstimateResult Work(PriceList priceList, EstimateRequest request)
    {
        ArgumentNullException.ThrowIfNull(priceList);
        ArgumentNullException.ThrowIfNull(request);
        PricedJob job = priceList.Find(request.JobCode);
        PriceRules rules = priceList.Rules;

        if (Refusal(rules, job, request) is { } refusal)
        {
            return EstimateResult.Refused(refusal);
        }

        Estimate estimate = AddUnits(job, request.Units);
        estimate = AddOldProperty(rules, job, request, estimate);
        estimate = AddHighCeiling(rules, job, request, estimate);
        estimate = RaiseToMinimum(rules, estimate);
        estimate = AddLongDrive(rules, request, estimate);
        estimate = AddVat(rules, request, estimate);
        return EstimateResult.Of(Round(estimate));
    }

    private static EstimateRefusal? Refusal(PriceRules rules, PricedJob job, EstimateRequest request)
    {
        if (request.Units < 1 || request.Units > job.MostUnits)
        {
            return EstimateRefusal.UnitsOutOfRange;
        }

        if (job.Asks.Contains(JobQuestion.Bathroom) && request.InBathOrShowerRoom)
        {
            return EstimateRefusal.BathOrShowerRoom;
        }

        return request.Drive > rules.ServiceAreaLimit ? EstimateRefusal.OutsideServiceArea : null;
    }

    private static Estimate AddUnits(PricedJob job, int units)
    {
        int extraUnits = units - 1;
        return new Estimate(
            job.FirstUnit.Low + (job.ExtraUnit.Low * extraUnits),
            job.FirstUnit.High + (job.ExtraUnit.High * extraUnits),
            job.FirstVisit + (job.ExtraVisitPerUnit * extraUnits));
    }

    private static Estimate AddOldProperty(PriceRules rules, PricedJob job, EstimateRequest request, Estimate estimate)
    {
        bool mayBeOld = request.PropertyAge switch
        {
            PropertyAge.NotKnown => true,
            PropertyAge.BuiltBefore1970 => true,
            PropertyAge.Built1970OrLater => false,
        };

        return job.Asks.Contains(JobQuestion.PropertyAge) && mayBeOld
            ? estimate with { High = estimate.High.MultiplyRoundingUp(rules.OldPropertyMultiplier) }
            : estimate;
    }

    private static Estimate AddHighCeiling(PriceRules rules, PricedJob job, EstimateRequest request, Estimate estimate) =>
        job.Asks.Contains(JobQuestion.HighCeiling) && request.CeilingOver3Metres
            ? new Estimate(
                estimate.Low + rules.HighCeilingExtra.Low,
                estimate.High + rules.HighCeilingExtra.High,
                estimate.Visit + rules.HighCeilingExtraVisit)
            : estimate;

    private static Estimate RaiseToMinimum(PriceRules rules, Estimate estimate)
    {
        Money low = Money.Max(estimate.Low, rules.MinimumCharge);
        return estimate with { Low = low, High = Money.Max(estimate.High, low) };
    }

    private static Estimate AddLongDrive(PriceRules rules, EstimateRequest request, Estimate estimate) =>
        request.Drive > rules.LongDriveOver
            ? estimate with { Low = estimate.Low + rules.LongDriveExtra, High = estimate.High + rules.LongDriveExtra }
            : estimate;

    /// <summary>Part pence go down on the low price and up on the high price, so the range only widens.</summary>
    private static Estimate AddVat(PriceRules rules, EstimateRequest request, Estimate estimate) =>
        request.VatRegistered
            ? estimate with
            {
                Low = estimate.Low.MultiplyRoundingDown(rules.VatMultiplier),
                High = estimate.High.MultiplyRoundingUp(rules.VatMultiplier),
            }
            : estimate;

    private static Estimate Round(Estimate estimate)
    {
        long halfHours = (estimate.Visit.Ticks + RoundVisitTo.Ticks - 1) / RoundVisitTo.Ticks;
        return new Estimate(
            estimate.Low.RoundDownTo(RoundPriceTo),
            estimate.High.RoundUpTo(RoundPriceTo),
            RoundVisitTo * halfHours);
    }
}
