namespace Domain;

/// <summary>
/// The mail service did not accept an email. <see cref="Reason"/> names the kind of failure and holds no part of the
/// email, so that it is safe to log.
/// </summary>
public sealed class EmailNotSentException : Exception
{
    public EmailNotSentException()
        : this("Unknown", null)
    {
    }

    public EmailNotSentException(string reason)
        : this(reason, null)
    {
    }

    public EmailNotSentException(string reason, Exception? innerException)
        : base($"The email was not sent: {reason}.", innerException) => Reason = reason;

    public string Reason { get; }
}
