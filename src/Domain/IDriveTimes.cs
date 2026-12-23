namespace Domain;

/// <summary>The one way to ask how long a drive takes, so that a routing service could replace the estimate.</summary>
public interface IDriveTimes
{
    /// <summary>From the business's base postcode to the given one.</summary>
    public Task<DriveResult> FromBaseAsync(string postcode, CancellationToken cancellationToken);

    public Task<DriveResult> BetweenAsync(string fromPostcode, string toPostcode, CancellationToken cancellationToken);
}
