namespace Domain;

/// <summary>Where a booking has got to. Accepting, declining and expiring come with stories S8 and S16.</summary>
public enum BookingState
{
    /// <summary>Sent by the customer, and reserved time until the answer deadline.</summary>
    Requested,
}
