using System.Globalization;
using Domain;
using Infrastructure;

namespace Web;

/// <summary>The enquiry form as sent. Each answer is kept as text, so that a wrong one can be named and shown again.</summary>
public sealed record EnquiryAnswers
{
    /// <summary>The name of the enquiry form. The quote page sends its own copy of the form to the enquiry page.</summary>
    public const string FormName = "enquiry";

    public const string NameLabel = "Your name";
    public const string EmailLabel = "Email address";
    public const string PhoneLabel = "Phone number (optional)";
    public const string PostcodeLabel = "Postcode (optional)";
    public const string MessageLabel = "Your message";

    public string? Name { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Postcode { get; init; }

    public string? Message { get; init; }

    /// <summary>A message for each wrong answer, in the order the form asks.</summary>
    public IReadOnlyList<string> Problems() =>
    [
        .. Problem(PersonName.FromText(Name) is null, $"{NameLabel}: enter 1 to {PersonName.MostCharacters} characters, using letters, spaces, hyphens and apostrophes."),
        .. Problem(EmailAddress.FromText(Email) is null, $"{EmailLabel}: enter one email address of up to {EmailAddress.MostCharacters} characters, such as name@example.com."),
        .. Problem(!IsBlank(Phone) && PhoneNumber.FromText(Phone) is null, $"{PhoneLabel}: enter a UK number of 10 or 11 digits, such as 07700 900000, or leave it empty."),
        .. Problem(!IsBlank(Postcode) && Domain.Postcode.FromText(Postcode) is null, $"{PostcodeLabel}: enter the whole postcode, such as ZZ1 1AB, or leave it empty."),
        .. Problem(MessageText.FromText(Message) is null, $"{MessageLabel}: enter 1 to {MessageText.MostCharacters.ToString("N0", CultureInfo.InvariantCulture)} characters."),
    ];

    /// <summary>Only for answers with no <see cref="Problems"/>. The quote, when there is one, must already be checked.</summary>
    public Enquiry ToEnquiry(DateTimeOffset receivedAt, CarriedQuote? quote) => new()
    {
        JobCode = quote?.Job.Code,
        Units = quote?.Units,
        InBathOrShowerRoom = quote?.InBathOrShowerRoom,
        CeilingOver3Metres = quote?.CeilingOver3Metres,
        PropertyAge = quote?.PropertyAge,
        Id = Guid.NewGuid(),
        Name = PersonName.FromText(Name)!.Value,
        Email = EmailAddress.FromText(Email)!.Value,
        Phone = PhoneNumber.FromText(Phone)?.Value,
        Postcode = Domain.Postcode.FromText(Postcode)?.Value,
        Message = MessageText.FromText(Message)!.Value,
        State = EnquiryState.New,
        ReceivedAt = receivedAt.ToUniversalTime(),
    };

    private static bool IsBlank(string? text) => string.IsNullOrWhiteSpace(text);

    private static string[] Problem(bool found, string message) => found ? [message] : [];
}
