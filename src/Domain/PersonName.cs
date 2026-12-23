using System.Globalization;
using System.Text;

namespace Domain;

/// <summary>A person's name: 1 to 100 characters of letters in any alphabet, with spaces, hyphens and apostrophes.</summary>
public sealed record PersonName
{
    public const int MostCharacters = 100;

    private PersonName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Spaces at either end are dropped. Null when nothing is left, it is too long, or it holds anything else.</summary>
    public static PersonName? FromText(string? text)
    {
        string trimmed = (text ?? "").Trim();
        bool allowed = trimmed.Length <= MostCharacters
            && trimmed.EnumerateRunes().Any(Rune.IsLetter)
            && trimmed.EnumerateRunes().All(IsAllowed);
        return allowed ? new PersonName(trimmed) : null;
    }

    public override string ToString() => Value;

    // Marks are the accents that some alphabets write as separate characters.
    private static bool IsAllowed(Rune character) =>
        Rune.IsLetter(character)
        || Rune.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
        || character.Value is ' ' or '-' or '\'' or '\u2019';
}
