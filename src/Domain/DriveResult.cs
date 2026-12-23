namespace Domain;

/// <summary>A drive between two postcodes. The drive is empty unless both were found.</summary>
public sealed record DriveResult(PostcodeLookup From, PostcodeLookup To, TimeSpan? Drive);
