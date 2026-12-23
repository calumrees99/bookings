namespace IntegrationTests;

/// <summary>One email as the test mailbox received it.</summary>
internal sealed record MailboxEmail(string To, string Subject, string Text, string Html);
