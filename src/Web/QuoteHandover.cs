using Domain;

namespace Web;

/// <summary>
/// The answers from a quote as the browser sent them back with the enquiry form. They come from hidden fields, so they
/// are checked again against the price list before anything is stored.
/// </summary>
public sealed record QuoteHandover
{
    public string? Job { get; init; }

    public string? Reason { get; init; }

    public JobAnswers Answers { get; init; } = new();

    /// <summary>True for an enquiry that did not come from a quote.</summary>
    public bool IsEmpty =>
        new[] { Job, Reason, Answers.Units, Answers.Bathroom, Answers.HighCeiling, Answers.Age }.All(string.IsNullOrEmpty);

    /// <summary>
    /// Null unless the job is on the list, the reason is one of the reasons, and each answer is one the job form offers
    /// for a question that job asks.
    /// </summary>
    public CarriedQuote? Check(PriceList priceList)
    {
        ArgumentNullException.ThrowIfNull(priceList);
        PricedJob? job = priceList.Jobs.FirstOrDefault(candidate => candidate.Code == Job);
        NoPriceReason? reason = Enum.GetValues<NoPriceReason>()
            .Where(candidate => candidate.ToString() == Reason)
            .Cast<NoPriceReason?>()
            .FirstOrDefault();
        return job is null || reason is null || !Answers.AnswersOnlyWhatIsAsked(job) ? null : Answers.Carry(job, reason.Value);
    }
}
