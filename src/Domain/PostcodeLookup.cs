namespace Domain;

/// <summary>What is known about some text that may be a postcode.</summary>
public sealed record PostcodeLookup
{
    private PostcodeLookup(PostcodeStatus status, Postcode? postcode, GeoPoint? location)
    {
        Status = status;
        Postcode = postcode;
        Location = location;
    }

    public PostcodeStatus Status { get; }

    /// <summary>In standard form, unless the text was not a postcode.</summary>
    public Postcode? Postcode { get; }

    /// <summary>Only for a postcode that was found.</summary>
    public GeoPoint? Location { get; }

    public static PostcodeLookup NotAPostcode() => new(PostcodeStatus.NotAPostcode, null, null);

    public static PostcodeLookup NotFound(Postcode postcode) => new(PostcodeStatus.NotFound, postcode, null);

    public static PostcodeLookup Found(Postcode postcode, GeoPoint location) => new(PostcodeStatus.Found, postcode, location);
}
