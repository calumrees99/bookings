using System.Globalization;
using Domain;

namespace Web;

/// <summary>How lengths of time and times read on a page. Amounts and UK times read as <see cref="Wording"/> says, the same as in an email.</summary>
public static class Display
{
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
    public static string Day(DateOnly date) => Wording.Day(date);

    /// <summary>Such as "09:30".</summary>
    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The UK time of day, such as "09:30".</summary>
    public static string Time(DateTimeOffset instant) => Wording.Time(instant);

    /// <summary>The UK day and time, such as "Monday 11 January at 09:30".</summary>
    public static string When(DateTimeOffset instant) => Wording.When(instant);
}
