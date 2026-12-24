using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Domain;

/// <summary>
/// The codes an authenticator app shows, as RFC 6238 sets out: six digits that change every 30 seconds, from HMAC-SHA-1,
/// because that is what every authenticator app supports.
/// </summary>
public static class AuthenticatorCode
{
    public const int Digits = 6;

    public static readonly TimeSpan Step = TimeSpan.FromSeconds(30);

    /// <summary>The code for the 30 seconds that hold <paramref name="time"/>. RFC 6238 also tests 8 digits, so that can be asked for.</summary>
    public static string At(ReadOnlySpan<byte> key, DateTimeOffset time, int digits = Digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 6);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 8);
        return ForStep(key, StepAt(time), digits);
    }

    /// <summary>
    /// True when <paramref name="code"/> is the code for now, or for the 30 seconds just before or after, to allow for a
    /// clock that is slightly wrong. Spaces are ignored, as some apps show the code in two halves.
    /// </summary>
    public static bool Matches(ReadOnlySpan<byte> key, string? code, DateTimeOffset now)
    {
        string typed = (code ?? "").Replace(" ", "", StringComparison.Ordinal);
        if (typed.Length != Digits || !typed.All(char.IsAsciiDigit))
        {
            return false;
        }

        long step = StepAt(now);
        bool matches = false;
        for (long nearby = step - 1; nearby <= step + 1; nearby++)
        {
            // Every step is checked in constant time, so that the time taken says nothing about the code.
            matches |= CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(ForStep(key, nearby, Digits)), System.Text.Encoding.ASCII.GetBytes(typed));
        }

        return matches;
    }

    private static long StepAt(DateTimeOffset time) => time.ToUnixTimeSeconds() / (long)Step.TotalSeconds;

    private static string ForStep(ReadOnlySpan<byte> key, long step, int digits)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
#pragma warning disable CA5350 // RFC 6238 apps use HMAC-SHA-1, which is still safe as an HMAC. The spec in issue 97 chose it.
        HMACSHA1.HashData(key, counter, hash);
#pragma warning restore CA5350

        // RFC 4226 dynamic truncation: the last four bits choose where four bytes are read, without the top bit.
        int offset = hash[^1] & 0x0F;
        int value = BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & 0x7FFFFFFF;
        int modulus = (int)Math.Pow(10, digits);
        return (value % modulus).ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(digits, '0');
    }
}
