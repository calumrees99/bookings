namespace Domain;

/// <summary>Hands an email to a mail service. Any service can sit behind it.</summary>
public interface IEmailSender
{
    /// <summary>Returns once the mail service has accepted the email. Throws <see cref="EmailNotSentException"/> when it did not.</summary>
    public Task SendAsync(Email email, CancellationToken cancellationToken);
}
