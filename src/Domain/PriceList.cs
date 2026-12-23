namespace Domain;

/// <summary>The jobs that can be estimated online, and the rules that apply to all of them.</summary>
public sealed record PriceList
{
    public required PriceRules Rules { get; init; }

    public required IReadOnlyList<PricedJob> Jobs { get; init; }

    /// <summary>The first price list. Its prices, visit lengths and limits are invented (guess G4).</summary>
    public static PriceList Starting { get; } = new()
    {
        Rules = new PriceRules
        {
            MinimumCharge = Money.FromPounds(60),
            OldPropertyMultiplier = 1.20m,
            HighCeilingExtra = Pounds(30, 60),
            HighCeilingExtraVisit = TimeSpan.FromMinutes(30),
            LongDriveOver = TimeSpan.FromMinutes(20),
            LongDriveExtra = Money.FromPounds(15),
            ServiceAreaLimit = TimeSpan.FromMinutes(40),
            VatMultiplier = 1.20m,
        },
        Jobs =
        [
            Job("J1", "Replace a light fitting the customer supplies", "lights", Pounds(55, 90), Pounds(35, 60), 60, 30, 6, JobQuestion.Bathroom, JobQuestion.HighCeiling),
            Job("J2", "Add a double socket to an existing circuit", "sockets", Pounds(90, 200), Pounds(60, 150), 120, 60, 4, JobQuestion.Bathroom, JobQuestion.PropertyAge),
            Job("J3", "Replace a socket or switch front", "fronts", Pounds(50, 75), Pounds(10, 20), 60, 15, 10, JobQuestion.Bathroom),
            Job("J4", "Electrical safety report, unit is a bedroom", "bedrooms", Pounds(125, 170), Pounds(30, 40), 240, 30, 6),
            Job("J5", "Replace the consumer unit (fuse box)", "consumer units", Pounds(450, 800), Pounds(0, 0), 480, 0, 1, JobQuestion.PropertyAge),
            Job("J6", "Add an outdoor socket to an existing circuit", "outdoor sockets", Pounds(100, 300), Pounds(0, 0), 180, 0, 1, JobQuestion.PropertyAge),
            Job("J7", "Find a fault, first hour only", "faults", Pounds(60, 110), Pounds(0, 0), 60, 0, 1),
        ],
    };

    /// <exception cref="ArgumentException">The code is not on this list.</exception>
    public PricedJob Find(string code) =>
        Jobs.FirstOrDefault(job => job.Code == code) ?? throw new ArgumentException($"No job has the code {code}.", nameof(code));

    private static PriceRange Pounds(long low, long high) => new(Money.FromPounds(low), Money.FromPounds(high));

    private static PricedJob Job(
        string code,
        string description,
        string unitName,
        PriceRange firstUnit,
        PriceRange extraUnit,
        int firstVisitMinutes,
        int extraVisitMinutes,
        int mostUnits,
        params JobQuestion[] asks) => new()
        {
            Code = code,
            Description = description,
            UnitName = unitName,
            FirstUnit = firstUnit,
            ExtraUnit = extraUnit,
            FirstVisit = TimeSpan.FromMinutes(firstVisitMinutes),
            ExtraVisitPerUnit = TimeSpan.FromMinutes(extraVisitMinutes),
            MostUnits = mostUnits,
            Asks = asks.ToHashSet(),
        };
}
