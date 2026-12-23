namespace Infrastructure;

/// <summary>
/// Where <see cref="SmtpEmailSender"/> hands emails over. With <paramref name="RequireTls"/> false, the connection is
/// only encrypted when the server offers it, which is for a test mailbox on the same computer.
/// <paramref name="UserName"/> is empty when the server needs no sign-in.
/// </summary>
public sealed record SmtpSettings(string Host, int Port, bool RequireTls, string UserName, string Password, string From, TimeSpan Timeout);
