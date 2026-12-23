using System.Globalization;
using Domain;

namespace Web;

/// <summary>
/// The answers to the questions about one job, as sent. Each is kept as text, so that an answer that is not one of
/// the choices can be named and shown again.
/// </summary>
public sealed record JobAnswers
{
    public const string Yes = "yes";
    public const string No = "no";
    public const string BathroomQuestion = "Is the work in a room with a bath or shower?";
    public const string CeilingQuestion = "Is the ceiling over 3 metres high?";
    public const string AgeQuestion = "When was the property built?";
    public const string PostcodeQuestion = "What is the postcode where the work is?";

    private const string Before1970 = "before-1970";
    private const string In1970OrLater = "1970-or-later";
    private const string AgeNotKnown = "not-known";

    public static IReadOnlyList<(string Value, string Label)> YesOrNo { get; } = [(Yes, "Yes"), (No, "No")];

    public static IReadOnlyList<(string Value, string Label)> Ages { get; } =
    [
        (Before1970, "Before 1970"),
        (In1970OrLater, "In 1970 or later"),
        (AgeNotKnown, "Not known"),
    ];

    public string? Units { get; init; }

    public string? Bathroom { get; init; }

    public string? HighCeiling { get; init; }

    public string? Age { get; init; }

    public string? Postcode { get; init; }

    public static string UnitsQuestion(PricedJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return $"How many {job.UnitName}?";
    }

    /// <summary>Whether the job asks how many. Jobs that allow only one do not.</summary>
    public static bool AsksUnits(PricedJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.MostUnits > 1;
    }

    /// <summary>A message for each question the job asks that has no answer, or one that is not a choice, in the order asked.</summary>
    public IReadOnlyList<string> Problems(PricedJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return
        [
            .. Problem(AsksUnits(job) && UnitCount() is null, $"{UnitsQuestion(job)} Enter a whole number, such as 2."),
            .. Problem(job.Asks.Contains(JobQuestion.Bathroom) && YesNo(Bathroom) is null, $"{BathroomQuestion} Choose yes or no."),
            .. Problem(job.Asks.Contains(JobQuestion.HighCeiling) && YesNo(HighCeiling) is null, $"{CeilingQuestion} Choose yes or no."),
            .. Problem(job.Asks.Contains(JobQuestion.PropertyAge) && PropertyAge() is null, $"{AgeQuestion} Choose one of the answers."),
            .. Problem(Domain.Postcode.FromText(Postcode) is null, $"{PostcodeQuestion} Enter the whole postcode, such as ZZ1 1AB."),
        ];
    }

    /// <summary>Only for answers with no <see cref="Problems"/>. Questions the job does not ask are left out.</summary>
    public EstimateRequest ToRequest(PricedJob job, TimeSpan drive, bool vatRegistered)
    {
        ArgumentNullException.ThrowIfNull(job);
        return new EstimateRequest
        {
            JobCode = job.Code,
            Units = AsksUnits(job) ? UnitCount() ?? 0 : 1,
            InBathOrShowerRoom = YesNo(Bathroom) ?? false,
            CeilingOver3Metres = YesNo(HighCeiling) ?? false,
            PropertyAge = PropertyAge() ?? Domain.PropertyAge.NotKnown,
            Drive = drive,
            VatRegistered = vatRegistered,
        };
    }

    private static string[] Problem(bool found, string message) => found ? [message] : [];

    private static bool? YesNo(string? answer) => answer switch
    {
        Yes => true,
        No => false,
        _ => null,
    };

    /// <summary>Any whole number of 1 or more. A number over the job's limit is refused later, with the reason.</summary>
    private int? UnitCount() =>
        int.TryParse(Units, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int units) && units >= 1
            ? units
            : null;

    private PropertyAge? PropertyAge() => Age switch
    {
        Before1970 => Domain.PropertyAge.BuiltBefore1970,
        In1970OrLater => Domain.PropertyAge.Built1970OrLater,
        AgeNotKnown => Domain.PropertyAge.NotKnown,
        _ => null,
    };
}
