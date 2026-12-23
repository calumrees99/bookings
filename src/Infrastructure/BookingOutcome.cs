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
}
