namespace Domain;

/// <summary>A line of an address, or a town: 1 to 100 characters, kept and shown only as plain text.</summary>
public sealed record AddressLine
{
    public const int MostCharacters = 100;

    private AddressLine(string value) => Value = value;

    public string Value { get; }

    /// <summary>Spaces at either end are dropped. Null when nothing is left, it is too long, or it holds a control character such as a line break.</summary>
    public static AddressLine? FromText(string? text)
    {
        string trimmed = (text ?? "").Trim();
        bool allowed = trimmed.Length is > 0 and <= MostCharacters && !trimmed.Any(char.IsControl);
        return allowed ? new AddressLine(trimmed) : null;
    }

    public override string ToString() => Value;
}
