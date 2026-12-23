using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>
/// An email waiting to be sent, or the record that it was (story S9). It is saved in the same database step as the
/// booking it is about. Its recipient, subject and text are kept only until it is sent, then removed. A booking has at
/// most one message of each <see cref="MessageCode"/>. Times are UTC.
/// </summary>
public sealed class StoredMessage
{
    public Guid Id { get; init; }

    /// <summary>Stored as its name, such as "N12".</summary>
    public required MessageCode Code { get; init; }

    public required Guid BookingId { get; init; }

    /// <summary>Stored as its name, such as "Waiting".</summary>
    public required MessageState State { get; init; }

    /// <summary>How many times sending was tried.</summary>
    public int Attempts { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? SentAt { get; init; }

    /// <summary>Which copy of the website is sending it. Set with <see cref="ClaimedUntil"/>.</summary>
    public Guid? ClaimedBy { get; init; }

    /// <summary>Until then only <see cref="ClaimedBy"/> may send it. After that any copy may take it over.</summary>
    public DateTimeOffset? ClaimedUntil { get; init; }

    /// <summary>Null once sent.</summary>
    [MaxLength(EmailAddress.MostCharacters)]
    public string? To { get; init; }

    /// <summary>Null once sent.</summary>
    [MaxLength(200)]
    public string? Subject { get; init; }

    /// <summary>The plain text version. Null once sent.</summary>
    public string? Text { get; init; }

    /// <summary>The HTML version. Null once sent.</summary>
    public string? Html { get; init; }

    public static StoredMessage Waiting(MessageCode code, Guid bookingId, Email email, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(email);
        return new StoredMessage
        {
            Id = Guid.NewGuid(),
            Code = code,
            BookingId = bookingId,
            State = MessageState.Waiting,
            CreatedAt = now,
            To = email.To.Value,
            Subject = email.Subject,
            Text = email.Text,
            Html = email.Html,
        };
    }

    /// <summary>The email to send. Only for a waiting message, which still has its text.</summary>
    public Email ToEmail() =>
        To is not null && EmailAddress.FromText(To) is { } to && Subject is not null && Text is not null && Html is not null
            ? new Email(to, Subject, Text, Html)
            : throw new InvalidOperationException($"Message {Id} has no email to send.");
}
