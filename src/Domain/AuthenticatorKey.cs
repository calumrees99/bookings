using System.Security.Cryptography;
using System.Text;

namespace Domain;

/// <summary>The secret an authenticator app makes its codes from: 20 random bytes, shown in base 32 as RFC 4648 sets out.</summary>
public sealed class AuthenticatorKey
{
    public const int Bytes = 20;

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>160 bits at 5 bits a letter, so no padding is needed.</summary>
    private const int Letters = 32;

    private readonly byte[] _value;

    private AuthenticatorKey(byte[] value) => _value = value;

    /// <summary>The key as it is typed into an app, such as "JBSWY3DPEHPK3PXP...", without spaces or padding.</summary>
    public string Text => Encode(_value);

    public ReadOnlySpan<byte> Value => _value;

    public static AuthenticatorKey New() => new(RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>Reads a key written by <see cref="Text"/>, ignoring spaces and capitals. Null for anything else.</summary>
    public static AuthenticatorKey? FromText(string? text)
    {
        string letters = (text ?? "").Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        if (letters.Length != Letters)
        {
            return null;
        }

        List<byte> bytes = [];
        int buffer = 0;
        int bits = 0;
        foreach (char letter in letters)
        {
            int index = Alphabet.IndexOf(letter, StringComparison.Ordinal);
            if (index < 0)
            {
                return null;
            }

            buffer = (buffer << 5) | index;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }

        return new AuthenticatorKey([.. bytes]);
    }

    /// <summary>The otpauth:// address that an app reads from a QR code or a link, as Google Authenticator's key format sets out.</summary>
    public string AddressFor(string issuer, string account)
    {
        string label = $"{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}";
        return $"otpauth://totp/{label}?secret={Text}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits={AuthenticatorCode.Digits}&period={(int)AuthenticatorCode.Step.TotalSeconds}";
    }

    private static string Encode(byte[] value)
    {
        StringBuilder text = new();
        int buffer = 0;
        int bits = 0;
        foreach (byte next in value)
        {
            buffer = (buffer << 8) | next;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                text.Append(Alphabet[(buffer >> bits) & 0x1F]);
            }
        }

        return text.ToString();
    }
}
