using System.Text.RegularExpressions;

namespace Domain;

/// <summary>A UK postcode in standard form, such as "ZZ1 1AB": capitals, with one space before the last three characters.</summary>
public sealed partial record Postcode
{
    private Postcode(string value) => Value = value;

    public string Value { get; }

    /// <summary>Accepts any spacing or capitals. Null when the text is not shaped like a postcode.</summary>
    public static Postcode? FromText(string? text)
    {
        string squashed = string.Concat((text ?? "").Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
        Match match = Shape().Match(squashed);
        return match.Success ? new Postcode($"{match.Groups["outward"].Value} {match.Groups["inward"].Value}") : null;
    }

    public override string ToString() => Value;

    [GeneratedRegex("^(?<outward>[A-Z]{1,2}[0-9][A-Z0-9]?)(?<inward>[0-9][A-Z]{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();
}
