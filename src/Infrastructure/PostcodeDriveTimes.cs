using Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>Drives estimated from the postcode table, so no address leaves the system.</summary>
public sealed class PostcodeDriveTimes(AppDbContext database) : IDriveTimes
{
    public async Task<DriveResult> FromBaseAsync(string postcode, CancellationToken cancellationToken)
    {
        string basePostcode = await database.BusinessSettings.Select(settings => settings.BasePostcode).SingleAsync(cancellationToken);
        return await BetweenAsync(basePostcode, postcode, cancellationToken);
    }

    public async Task<DriveResult> BetweenAsync(string fromPostcode, string toPostcode, CancellationToken cancellationToken) =>
        DriveEstimator.Between(await FindAsync(fromPostcode, cancellationToken), await FindAsync(toPostcode, cancellationToken));

    public async Task<PostcodeLookup> FindAsync(string text, CancellationToken cancellationToken)
    {
        if (Postcode.FromText(text) is not { } postcode)
        {
            return PostcodeLookup.NotAPostcode();
        }

        PostcodeLocation? location = await database.Postcodes.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Postcode == postcode.Value, cancellationToken);
        return location is null
            ? PostcodeLookup.NotFound(postcode)
            : PostcodeLookup.Found(postcode, new GeoPoint(location.Latitude, location.Longitude));
    }
}
