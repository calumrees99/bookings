namespace Domain;

/// <summary>
/// One email, ready to send, as plain text and as simple HTML (story S9). The subject never holds a name, an address or
/// a phone number, because it shows on locked screens.
/// </summary>
public sealed record Email(EmailAddress To, string Subject, string Text, string Html);
