namespace Domain;

/// <summary>A UK phone number of 10 or 11 digits starting with 0, such as "07700900000".</summary>
public sealed record PhoneNumber
{
    private const string Country = "+44";

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    /// <summary>Accepts spaces, and +44 in place of the first 0. Null for anything else.</summary>
    public static PhoneNumber? FromText(string? text)
    {
        string digits = string.Concat((text ?? "").Where(character => character != ' '));
        if (digits.StartsWith(Country, StringComparison.Ordinal))
        {
            digits = "0" + digits[Country.Length..];
        }

        bool valid = digits.Length is 10 or 11
            && digits.All(char.IsAsciiDigit)
            && digits[0] == '0'
            && digits[1] != '0';
        return valid ? new PhoneNumber(digits) : null;
    }

    public override string ToString() => Value;
}
