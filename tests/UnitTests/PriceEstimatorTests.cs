using Domain;
using Xunit;

namespace UnitTests;

public sealed class PriceEstimatorTests
{
    // I41.1
    [Theory]
    [InlineData("Q1", "J1", 1, false, PropertyAge.Built1970OrLater, 10, false, 60, 90, 60)]
    [InlineData("Q2", "J2", 3, false, PropertyAge.BuiltBefore1970, 25, false, 225, 615, 240)]
    [InlineData("Q3", "J1", 2, true, PropertyAge.Built1970OrLater, 20, false, 120, 210, 120)]
    [InlineData("Q4", "J5", 1, false, PropertyAge.NotKnown, 10, false, 450, 960, 480)]
    [InlineData("Q5", "J4", 3, false, PropertyAge.Built1970OrLater, 40, false, 200, 265, 300)]
    [InlineData("Q6", "J3", 3, false, PropertyAge.Built1970OrLater, 10, true, 80, 140, 90)]
    [InlineData("Q7", "J3", 1, false, PropertyAge.Built1970OrLater, 10, false, 60, 75, 60)]
    public void Work_StartingPriceList_MatchesExample(
        string example,
        string jobCode,
        int units,
        bool highCeiling,
        PropertyAge age,
        int driveMinutes,
        bool vatRegistered,
        long lowPounds,
        long highPounds,
        int visitMinutes)
    {
        EstimateRequest request = new()
        {
            JobCode = jobCode,
            Units = units,
            CeilingOver3Metres = highCeiling,
            PropertyAge = age,
            Drive = TimeSpan.FromMinutes(driveMinutes),
            VatRegistered = vatRegistered,
        };

        Estimate expected = new(Money.FromPounds(lowPounds), Money.FromPounds(highPounds), TimeSpan.FromMinutes(visitMinutes));
        Assert.True(expected == PriceEstimator.Work(PriceList.Starting, request).Estimate, example);
    }

    // I41.2
    [Theory]
    [InlineData("J1", 6)]
    [InlineData("J2", 4)]
    [InlineData("J3", 10)]
    [InlineData("J4", 6)]
    [InlineData("J5", 1)]
    [InlineData("J6", 1)]
    [InlineData("J7", 1)]
    public void Work_OneUnitOverTheLimit_CannotBeEstimated(string jobCode, int limit)
    {
        Assert.NotNull(Work(Request(jobCode) with { Units = limit }).Estimate);

        AssertRefused(Work(Request(jobCode) with { Units = limit + 1 }), EstimateRefusal.UnitsOutOfRange);
    }

    // I41.2
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Work_FewerThanOneUnit_CannotBeEstimated(int units) =>
        AssertRefused(Work(Request("J1") with { Units = units }), EstimateRefusal.UnitsOutOfRange);

    // I41.3
    [Theory]
    [InlineData("J1")]
    [InlineData("J2")]
    [InlineData("J3")]
    public void Work_BathOrShowerRoom_CannotBeEstimated(string jobCode) =>
        AssertRefused(Work(Request(jobCode) with { InBathOrShowerRoom = true }), EstimateRefusal.BathOrShowerRoom);

    // I41.3: a job that does not ask about a bathroom ignores the answer.
    [Fact]
    public void Work_BathroomAnswerForJobThatDoesNotAsk_IsIgnored() =>
        Assert.NotNull(Work(Request("J4") with { InBathOrShowerRoom = true }).Estimate);

    // I41.4
    [Theory]
    [InlineData(40, true)]
    [InlineData(41, false)]
    [InlineData(45, false)]
    public void Work_Drive_PricedUpToServiceAreaLimit(int driveMinutes, bool priced)
    {
        EstimateResult result = Work(Request("J1") with { Drive = TimeSpan.FromMinutes(driveMinutes) });

        if (priced)
        {
            Assert.NotNull(result.Estimate);
            Assert.Null(result.Refusal);
        }
        else
        {
            AssertRefused(result, EstimateRefusal.OutsideServiceArea);
        }
    }

    // I41.5
    [Fact]
    public void Work_DifferentPriceList_UsesItsPricesLengthsAndLimits()
    {
        PriceList list = OtherList();
        EstimateRequest request = Request("X1") with
        {
            Units = 3,
            CeilingOver3Metres = true,
            PropertyAge = PropertyAge.BuiltBefore1970,
            Drive = TimeSpan.FromMinutes(31),
            VatRegistered = true,
        };

        // Units: £100 + 2 × £20 = £140 to £200 + 2 × £50 = £300, 45 + 2 × 10 = 65 min.
        // Age × 1.5: high £450. Ceiling: £150 to £460, 70 min. Drive: £160 to £470. VAT × 1.1: £176 to £517.
        // Rounded: £175 to £520, 90 min.
        Assert.Equal(
            new Estimate(Money.FromPounds(175), Money.FromPounds(520), TimeSpan.FromMinutes(90)),
            PriceEstimator.Work(list, request).Estimate);
        AssertRefused(PriceEstimator.Work(list, request with { Units = 4 }), EstimateRefusal.UnitsOutOfRange);
        AssertRefused(PriceEstimator.Work(list, request with { Drive = TimeSpan.FromMinutes(36) }), EstimateRefusal.OutsideServiceArea);
    }

    // I41.5
    [Fact]
    public void Work_DifferentMinimumCharge_RaisesHighPriceToMatch()
    {
        PriceList list = OtherList() with { Rules = OtherList().Rules with { MinimumCharge = Money.FromPounds(400) } };

        Assert.Equal(
            new Estimate(Money.FromPounds(400), Money.FromPounds(400), TimeSpan.FromMinutes(60)),
            PriceEstimator.Work(list, Request("X1")).Estimate);
    }

    [Fact]
    public void Work_VatOnPartPence_WidensTheRange()
    {
        PriceList list = OtherList() with { Rules = OtherList().Rules with { MinimumCharge = new Money(0) } };
        PricedJob job = list.Jobs[0] with { FirstUnit = new PriceRange(new Money(10_001), new Money(10_001)) };
        list = list with { Jobs = [job] };

        // £100.01 × 1.1 is £110.011 on both sides, which rounds to £110 and £115.
        Assert.Equal(
            new Estimate(Money.FromPounds(110), Money.FromPounds(115), TimeSpan.FromMinutes(60)),
            PriceEstimator.Work(list, Request("X1") with { VatRegistered = true }).Estimate);
    }

    [Fact]
    public void Work_UnknownJob_Throws() =>
        Assert.Throws<ArgumentException>(() => Work(Request("J99")));

    [Fact]
    public void StartingPriceList_HasEachJobOnce() =>
        Assert.Equal(["J1", "J2", "J3", "J4", "J5", "J6", "J7"], PriceList.Starting.Jobs.Select(job => job.Code));

    private static EstimateRequest Request(string jobCode) => new()
    {
        JobCode = jobCode,
        Units = 1,
        PropertyAge = PropertyAge.Built1970OrLater,
        Drive = TimeSpan.FromMinutes(10),
        VatRegistered = false,
    };

    private static EstimateResult Work(EstimateRequest request) => PriceEstimator.Work(PriceList.Starting, request);

    private static void AssertRefused(EstimateResult result, EstimateRefusal refusal)
    {
        Assert.Null(result.Estimate);
        Assert.Equal(refusal, result.Refusal);
    }

    private static PriceList OtherList() => new()
    {
        Rules = new PriceRules
        {
            MinimumCharge = Money.FromPounds(50),
            OldPropertyMultiplier = 1.5m,
            HighCeilingExtra = new PriceRange(Money.FromPounds(10), Money.FromPounds(10)),
            HighCeilingExtraVisit = TimeSpan.FromMinutes(5),
            LongDriveOver = TimeSpan.FromMinutes(30),
            LongDriveExtra = Money.FromPounds(10),
            ServiceAreaLimit = TimeSpan.FromMinutes(35),
            VatMultiplier = 1.1m,
        },
        Jobs =
        [
            new PricedJob
            {
                Code = "X1",
                Description = "A made-up job",
                UnitName = "things",
                FirstUnit = new PriceRange(Money.FromPounds(100), Money.FromPounds(200)),
                ExtraUnit = new PriceRange(Money.FromPounds(20), Money.FromPounds(50)),
                FirstVisit = TimeSpan.FromMinutes(45),
                ExtraVisitPerUnit = TimeSpan.FromMinutes(10),
                MostUnits = 3,
                Asks = new HashSet<JobQuestion> { JobQuestion.HighCeiling, JobQuestion.PropertyAge },
            },
        ],
    };
}
