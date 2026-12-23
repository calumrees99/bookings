using System.ComponentModel.DataAnnotations;
using Infrastructure;

namespace Web;

/// <summary>
/// Settings for sending email, from the "Email" section. The password comes only from the environment, never from the
/// repository. Docker Compose points these at the test mailbox.
/// </summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    [Required]
    public string SmtpHost { get; set; } = "localhost";

    [Range(1, 65535)]
    public int SmtpPort { get; set; } = 587;

    /// <summary>False only for a test mailbox, which offers no encryption.</summary>
    public bool RequireTls { get; set; } = true;

    /// <summary>Empty when the mail server needs no sign-in.</summary>
    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    [Required]
    [EmailAddress]
    public string From { get; set; } = "bookings@example.com";

    /// <summary>How often each copy of the website looks for waiting messages. Each is sent within 60 seconds.</summary>
    [Range(1, 30)]
    public int CheckEverySeconds { get; set; } = 10;

    /// <summary>How long a copy may take to send a message before another copy may take it over.</summary>
    [Range(1, 3600)]
    public int ClaimSeconds { get; set; } = 120;

    /// <summary>How long the mail server may take to answer. Less than <see cref="ClaimSeconds"/>, so that a claim outlasts a send.</summary>
    [Range(1, 600)]
    public int TimeoutSeconds { get; set; } = 30;

    public SmtpSettings ToSmtpSettings() =>
        new(SmtpHost, SmtpPort, RequireTls, UserName, Password, From, TimeSpan.FromSeconds(TimeoutSeconds));
}
