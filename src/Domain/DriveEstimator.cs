namespace Domain;

/// <summary>Estimates a drive from the straight line between two places, ignoring traffic, rivers and motorways (stories S3 and S4).</summary>
public static class DriveEstimator
{
    private const double EarthRadiusKilometres = 6371;
    private const double RoadsPerStraightLine = 1.4;
    private const double KilometresPerHour = 40;
    private const long RoundUpToHundredthsOfAMinute = 500;

    /// <summary>The drive is empty unless both postcodes were found.</summary>
    public static DriveResult Between(PostcodeLookup from, PostcodeLookup to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        return from.Location is { } start && to.Location is { } end
            ? new DriveResult(from, to, Estimate(start, end))
            : new DriveResult(from, to, null);
    }

    /// <summary>Rounded to two decimal places of a minute, then up to the next 5 minutes.</summary>
    public static TimeSpan Estimate(GeoPoint from, GeoPoint to)
    {
        double minutes = StraightLineKilometres(from, to) * RoadsPerStraightLine / KilometresPerHour * 60;
        long hundredths = (long)Math.Round(minutes * 100, MidpointRounding.AwayFromZero);
        long roundedUp = (hundredths + RoundUpToHundredthsOfAMinute - 1) / RoundUpToHundredthsOfAMinute * RoundUpToHundredthsOfAMinute;
        return TimeSpan.FromMinutes(roundedUp / 100);
    }

    /// <summary>The haversine formula.</summary>
    private static double StraightLineKilometres(GeoPoint from, GeoPoint to)
    {
        double latitudeChange = Radians(to.Latitude - from.Latitude);
        double longitudeChange = Radians(to.Longitude - from.Longitude);
        double haversine = (Math.Sin(latitudeChange / 2) * Math.Sin(latitudeChange / 2))
            + (Math.Cos(Radians(from.Latitude)) * Math.Cos(Radians(to.Latitude)) * Math.Sin(longitudeChange / 2) * Math.Sin(longitudeChange / 2));
        return 2 * EarthRadiusKilometres * Math.Asin(Math.Sqrt(haversine));
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;
}
