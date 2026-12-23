using System.Globalization;

namespace Domain;

/// <summary>How amounts and times read, the same on a page and in an email. Times are UK time.</summary>
public static class Wording
{
    /// <summary>Such as "£1,250", or "£60.50" when there are pence.</summary>
    public static string Pounds(Money amount) =>
        (amount.Pence / 100m).ToString(amount.Pence % 100 == 0 ? "£#,##0" : "£#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>Such as "£120 to £180", or "£120 to £180, including VAT".</summary>
    public static string PriceRange(Money low, Money high, bool vatIncluded) =>
        $"{Pounds(low)} to {Pounds(high)}{(vatIncluded ? ", including VAT" : "")}";

    /// <summary>Such as "Monday 11 January".</summary>
    public static string Day(DateOnly date) => date.ToString("dddd d MMMM", CultureInfo.InvariantCulture);

    /// <summary>The UK time of day, such as "09:30".</summary>
    public static string Time(DateTimeOffset instant) => UkTime.FromUtc(instant).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The UK day and time, such as "Monday 11 January at 09:30".</summary>
    public static string When(DateTimeOffset instant) => $"{Day(UkTime.DateOf(instant))} at {Time(instant)}";
}
