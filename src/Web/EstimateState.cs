namespace Web;

public enum EstimateState
{
    /// <summary>No cookie, one this website did not make, no such estimate, or the safety answer is not clear.</summary>
    None,

    /// <summary>Made more than <see cref="Domain.EstimateExpiry.Lifetime"/> ago.</summary>
    OutOfDate,

    Usable,
}
