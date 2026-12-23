using System.Globalization;
using Domain;

namespace Web;

/// <summary>How amounts and lengths of time read on a page.</summary>
public static class Display
{
    /// <summary>Such as "£1,250", or "£60.50" when there are pence.</summary>
    public static string Pounds(Money amount) =>
        (amount.Pence / 100m).ToString(amount.Pence % 100 == 0 ? "£#,##0" : "£#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>Such as "1 hour 30 minutes".</summary>
    public static string Duration(TimeSpan length)
    {
        int hours = (int)length.TotalHours;
        string[] parts =
        [
            hours == 0 ? "" : $"{hours} {(hours == 1 ? "hour" : "hours")}",
            length.Minutes == 0 ? "" : $"{length.Minutes} minutes",
        ];
        return string.Join(' ', parts.Where(part => part.Length > 0));
    }

    /// <summary>Such as "Monday 11 January".</summary>
    public static string Day(DateOnly date) => date.ToString("dddd d MMMM", CultureInfo.InvariantCulture);

    /// <summary>Such as "09:30".</summary>
    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The UK time of day, such as "09:30".</summary>
    public static string Time(DateTimeOffset instant) => Time(TimeOnly.FromDateTime(UkTime.FromUtc(instant).DateTime));

    /// <summary>The UK day and time, such as "Monday 11 January at 09:30".</summary>
    public static string When(DateTimeOffset instant) => $"{Day(UkTime.DateOf(instant))} at {Time(instant)}";
}
