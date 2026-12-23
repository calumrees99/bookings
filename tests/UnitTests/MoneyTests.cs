using Domain;
using Xunit;

namespace UnitTests;

public sealed class MoneyTests
{
    [Fact]
    public void Multiply_ByUnits_MultipliesPence() => Assert.Equal(new Money(750), new Money(250) * 3);

    [Theory]
    [InlineData(1, 2, 2)]
    [InlineData(2, 1, 2)]
    [InlineData(2, 2, 2)]
    public void Max_ReturnsTheLarger(long left, long right, long expected) =>
        Assert.Equal(new Money(expected), Money.Max(new Money(left), new Money(right)));

    [Theory]
    [InlineData(500, 500, 500)]
    [InlineData(501, 500, 1000)]
    [InlineData(999, 500, 1000)]
    public void RoundTo_Step_RoundsBothWays(long pence, long down, long up)
    {
        Assert.Equal(new Money(down), new Money(pence).RoundDownTo(new Money(500)));
        Assert.Equal(new Money(up), new Money(pence).RoundUpTo(new Money(500)));
    }

    [Fact]
    public void Multiply_ByFactor_DropsOrRoundsUpPartPence()
    {
        Assert.Equal(new Money(13), new Money(11).MultiplyRoundingDown(1.2m));
        Assert.Equal(new Money(14), new Money(11).MultiplyRoundingUp(1.2m));
    }
}
