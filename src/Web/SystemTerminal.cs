using System.Text;

namespace Web;

#pragma warning disable RS0030 // The account commands talk to the person at the terminal, which is not logging, so they need the console.

/// <summary>The terminal that <c>docker compose run</c> gives the account commands.</summary>
public sealed class SystemTerminal : IAccountTerminal
{
    public void Write(string text) => Console.Write(text);

    public void WriteLine(string text) => Console.WriteLine(text);

    public string? ReadLine() => Console.ReadLine();

    /// <summary>Reads key by key and shows nothing. Input from a file or pipe is not shown anyway, so it is read as a line.</summary>
    public string? ReadSecret()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        StringBuilder typed = new();
        for (ConsoleKeyInfo key = Console.ReadKey(intercept: true); key.Key != ConsoleKey.Enter; key = Console.ReadKey(intercept: true))
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                typed.Length = Math.Max(0, typed.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                typed.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return typed.ToString();
    }
}
