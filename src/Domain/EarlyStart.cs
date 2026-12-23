namespace Domain;

/// <summary>
/// A customer who books at a distance has 14 days to cancel, so a visit sooner than that needs them to ask for the
/// work to start early (story S5). One more day allows for the electrician accepting the day after the request. Days
/// are counted by UK calendar dates.
/// </summary>
public static class EarlyStart
{
    /// <summary>The box is needed for a visit this many days or fewer after the request's UK date.</summary>
    public const int MostDaysAhead = 15;

    /// <summary>The words shown beside the box. A legal professional must check them before real use.</summary>
    public const string Wording =
        "I want the work to start before my 14 days to cancel have ended. I understand that if I cancel after the work has started, I may have to pay for what has been done. Once the work is finished, I can no longer cancel.";

    /// <summary>Whether a visit starting at <paramref name="visitStartsAt"/>, asked for at <paramref name="now"/>, needs the box ticked.</summary>
    public static bool IsNeeded(DateTimeOffset visitStartsAt, DateTimeOffset now) =>
        UkTime.DateOf(visitStartsAt).DayNumber - UkTime.DateOf(now).DayNumber <= MostDaysAhead;
}
