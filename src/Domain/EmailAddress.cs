using System.Text.RegularExpressions;

namespace Domain;

/// <summary>One email address, such as "name@example.com", of up to 254 characters.</summary>
public sealed partial record EmailAddress
{
    public const int MostCharacters = 254;

    private const int MostLocalCharacters = 64;

    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    /// <summary>The same for every way of writing the address in capitals, so that a customer is found again.</summary>
    public string Key => Value.ToLowerInvariant();

    /// <summary>Spaces at either end are dropped. Null for anything but one address with a dotted domain.</summary>
    public static EmailAddress? FromText(string? text)
    {
        string trimmed = (text ?? "").Trim();
        Match match = Shape().Match(trimmed);
        return trimmed.Length <= MostCharacters && match.Success && match.Groups["local"].Length <= MostLocalCharacters
            ? new EmailAddress(trimmed)
            : null;
    }

    public override string ToString() => Value;

    // The local part is dot-separated runs of the characters RFC 5322 allows without quotes. Each domain label is
    // letters, digits and inner hyphens, and the last is not all digits.
    [GeneratedRegex(
        @"^(?<local>[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*)@(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex Shape();
}
