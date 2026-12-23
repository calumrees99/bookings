namespace Infrastructure;

public enum BookingOutcome
{
    /// <summary>The booking was made now.</summary>
    Requested,

    /// <summary>The estimate already made a booking, which is given again and is unchanged.</summary>
    AlreadyRequested,

    /// <summary>Nothing was saved, because the hold has ended or is not this estimate's.</summary>
    HoldEnded,

    /// <summary>Nothing was saved, because the time now breaks a free time rule.</summary>
    TimeGone,

    /// <summary>
    /// Nothing was saved, because the email address or the internet address has reached its limit. Which one is never
    /// shown, so that nobody can learn whether an email address is known.
    /// </summary>
    Limited,

    /// <summary>Nothing was saved, because the visit is soon enough to need the early-start box, which was not ticked. The hold is kept.</summary>
    EarlyStartNeeded,
}
