using System.Collections.Frozen;

namespace Domain;

/// <summary>The rules for the one account's password: 12 to 128 characters, and not a common one. There are no other rules.</summary>
public static class AccountPassword
{
    public const int FewestCharacters = 12;

    public const int MostCharacters = 128;

    // Common passwords that are long enough to pass the length rule, compared without regard to capitals.
    private static readonly FrozenSet<string> Common = new[]
    {
        "000000000000", "111111111111", "123123123123", "123456789012", "1234567890123", "12345678910111213",
        "1q2w3e4r5t6y", "1qaz2wsx3edc", "abc123456789", "abcdefghijkl", "aaaaaaaaaaaa", "qwertyuiopas",
        "qwerty123456", "qwertyuiop12", "qwertyuiop123", "asdfghjkl123", "password1234", "password12345",
        "password123!", "passwordpassword", "iloveyou1234", "letmein12345", "welcome12345", "changeme1234",
        "football1234", "monkey123456", "administrator", "trustno1trustno1", "superman1234", "baseball1234",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Null when the password is allowed. Characters are counted as Unicode code points, so an emoji counts once.</summary>
    public static PasswordProblem? Check(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        int characters = password.EnumerateRunes().Count();
        if (characters < FewestCharacters)
        {
            return PasswordProblem.TooShort;
        }

        if (characters > MostCharacters)
        {
            return PasswordProblem.TooLong;
        }

        return Common.Contains(password) ? PasswordProblem.Common : null;
    }
}
