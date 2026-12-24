namespace Web;

/// <summary>Where the account commands ask their questions. Values typed here are never passed on the command line or logged.</summary>
public interface IAccountTerminal
{
    public void Write(string text);

    public void WriteLine(string text);

    /// <summary>One line, or null when there is no more input.</summary>
    public string? ReadLine();

    /// <summary>One line, without showing what is typed, or null when there is no more input.</summary>
    public string? ReadSecret();
}
