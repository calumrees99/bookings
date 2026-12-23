using System.Security.Cryptography;

namespace Domain;

/// <summary>
/// A short random reference for talking about a booking on the phone, such as "TR-7K4M2Q". It leaves out letters and
/// digits that look alike, such as O and 0, I, L and 1, S and 5, B and 8, and Z and 2. It never opens a booking.
/// </summary>
public static class BookingReference
{
    public const string Prefix = "TR-";

    public const string Characters = "234679ACDEFGHJKMNPQRTUVWXY";

    public const int Length = 9;

    private const int RandomCharacters = Length - 3;

    public static string New() => Prefix + RandomNumberGenerator.GetString(Characters, RandomCharacters);
}
