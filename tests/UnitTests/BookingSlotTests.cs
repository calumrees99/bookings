using Domain;
using Xunit;

namespace UnitTests;

public sealed class BookingSlotTests
{
    private static readonly DateTimeOffset Nine = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    public void Overlaps_OneHourSlots_OnlyWhenTimesCross(int offsetHours, bool expected)
    {
        BookingSlot first = new(Nine, Nine.AddHours(1));
        BookingSlot second = new(Nine.AddHours(offsetHours), Nine.AddHours(offsetHours + 1));

        Assert.Equal(expected, first.Overlaps(second));
    }

    [Fact]
    public void Add_TwoAmounts_SumsPence()
    {
        Assert.Equal(new Money(350), new Money(100) + new Money(250));
    }

    [Fact]
    public void HasStarted_SlotInThePast_IsTrue()
    {
        Assert.True(new BookingSlot(Nine.AddYears(-20), Nine.AddYears(-19)).HasStarted(TimeProvider.System));
    }
}
