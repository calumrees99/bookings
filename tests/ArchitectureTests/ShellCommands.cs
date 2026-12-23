namespace ArchitectureTests;

/// <summary>Text with shell commands in several forms, as a stranger could write in an issue.</summary>
internal static class ShellCommands
{
    /// <summary>Commands that each create <paramref name="marker"/> if anything runs them.</summary>
    public static string In(string marker) =>
        $"$(touch '{marker}') `touch '{marker}'` ; touch \"{marker}\" && touch {marker} | touch {marker}";
}
