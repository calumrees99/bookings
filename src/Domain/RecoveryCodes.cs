using System.Security.Cryptography;

namespace Domain;

/// <summary>Codes that stand in for the authenticator app if it is lost, such as "k7p2m-x9q4r", of about 48 random bits each.</summary>
public static class RecoveryCodes
{
    public const int Count = 10;

    // No 0, 1, 8 or 9, and no i, l or o, so that nothing is misread when the code is copied by hand.
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz234567";

    private const int HalfLength = 5;

    public static IReadOnlyList<string> New() =>
        [.. Enumerable.Range(0, Count).Select(_ => $"{Half()}-{Half()}")];

    private static string Half() => RandomNumberGenerator.GetString(Alphabet, HalfLength);
}
