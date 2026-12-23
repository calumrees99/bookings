namespace Infrastructure;

/// <summary>Stored as its name, such as "Waiting".</summary>
public enum MessageState
{
    /// <summary>Not sent yet. The text is kept until it is.</summary>
    Waiting,

    /// <summary>Accepted by the mail service. The text has been removed.</summary>
    Sent,
}
