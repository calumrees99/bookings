using System.Globalization;
using Domain;
using Infrastructure;

namespace Web;

/// <summary>The booking request form as sent. Each answer is kept as text, so that a wrong one can be named and shown again.</summary>
public sealed record RequestAnswers
{
    public const string NameLabel = "Your name";
    public const string EmailLabel = "Email address";
    public const string PhoneLabel = "Phone number";
    public const string Line1Label = "Address line 1";
    public const string Line2Label = "Address line 2 (optional)";
    public const string TownLabel = "Town or city";
    public const string AccessNotesLabel = "Anything we need to know to get in (optional)";

    public string? Name { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Line1 { get; init; }

    public string? Line2 { get; init; }

    public string? Town { get; init; }

    public string? AccessNotes { get; init; }

    /// <summary>Whether the browser sent the early-start box ticked. Only the server decides whether it is needed.</summary>
    public bool EarlyStart { get; init; }

    /// <summary>A message for each wrong answer, in the order the form asks.</summary>
    public IReadOnlyList<string> Problems() =>
    [
        .. Problem(PersonName.FromText(Name) is null, $"{NameLabel}: enter 1 to {PersonName.MostCharacters} characters, using letters, spaces, hyphens and apostrophes."),
        .. Problem(EmailAddress.FromText(Email) is null, $"{EmailLabel}: enter one email address of up to {EmailAddress.MostCharacters} characters, such as name@example.com."),
        .. Problem(PhoneNumber.FromText(Phone) is null, $"{PhoneLabel}: enter a UK number of 10 or 11 digits, such as 07700 900000."),
        .. Problem(AddressLine.FromText(Line1) is null, $"{Line1Label}: enter 1 to {AddressLine.MostCharacters} characters."),
        .. Problem(!IsBlank(Line2) && AddressLine.FromText(Line2) is null, $"{Line2Label}: enter up to {AddressLine.MostCharacters} characters, or leave it empty."),
        .. Problem(AddressLine.FromText(Town) is null, $"{TownLabel}: enter 1 to {AddressLine.MostCharacters} characters."),
        .. Problem(
            !IsBlank(AccessNotes) && MessageText.FromText(AccessNotes) is null,
            $"{AccessNotesLabel}: enter up to {MessageText.MostCharacters.ToString("N0", CultureInfo.InvariantCulture)} characters, or leave it empty."),
    ];

    /// <summary>Only for answers with no <see cref="Problems"/>.</summary>
    public BookingDetails ToDetails() => new(
        PersonName.FromText(Name)!,
        EmailAddress.FromText(Email)!,
        PhoneNumber.FromText(Phone)!,
        AddressLine.FromText(Line1)!,
        AddressLine.FromText(Line2),
        AddressLine.FromText(Town)!,
        MessageText.FromText(AccessNotes),
        EarlyStart);

    private static bool IsBlank(string? text) => string.IsNullOrWhiteSpace(text);

    private static string[] Problem(bool found, string message) => found ? [message] : [];
}
