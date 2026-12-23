namespace Infrastructure;

/// <summary>Which email a message is, by its number in the product specification. Stored as its name, such as "N12".</summary>
public enum MessageCode
{
    /// <summary>To the electrician: a customer has asked for a visit.</summary>
    N2,

    /// <summary>To the customer: the request was received and is not confirmed yet.</summary>
    N12,
}
