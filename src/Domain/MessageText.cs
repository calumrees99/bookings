namespace Domain;

/// <summary>What someone writes to the electrician: 1 to 1,000 characters, kept and shown only as plain text.</summary>
public sealed record MessageText
{
    public const int MostCharacters = 1000;

    private MessageText(string value) => Value = value;

    public string Value { get; }

    /// <summary>
    /// Spaces at either end are dropped, and each line break counts as one character whichever way the browser sent it.
    /// Null when nothing is left or it is too long.
    /// </summary>
    public static MessageText? FromText(string? text)
    {
        string trimmed = (text ?? "").ReplaceLineEndings("\n").Trim();
        return trimmed.Length is > 0 and <= MostCharacters ? new MessageText(trimmed) : null;
    }

    public override string ToString() => Value;
}
