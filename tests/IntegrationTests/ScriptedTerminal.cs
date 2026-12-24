using System.Text;
using System.Text.RegularExpressions;
using Domain;
using Web;

namespace IntegrationTests;

/// <summary>
/// Types the given answers in turn, then nothing more, and keeps what the command wrote. An answer can be worked out from
/// what has been written so far, such as a code from the authenticator key shown.
/// </summary>
internal sealed partial class ScriptedTerminal(params Func<ScriptedTerminal, string?>[] answers) : IAccountTerminal
{
    private readonly Queue<Func<ScriptedTerminal, string?>> _answers = new(answers);
    private readonly StringBuilder _output = new();

    public string Output => _output.ToString();

    /// <summary>Every answer read without being shown, such as passwords.</summary>
    public List<string> Secrets { get; } = [];

    /// <summary>Every answer read as ordinary text.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>The authenticator key that the command showed.</summary>
    public AuthenticatorKey Key => AuthenticatorKey.FromText(KeyLine().Match(Output).Value)!;

    /// <summary>The recovery codes that the command showed.</summary>
    public IReadOnlyList<string> RecoveryCodes => [.. RecoveryCodeLine().Matches(Output).Select(match => match.Value)];

    public static Func<ScriptedTerminal, string?> Type(string? text) => _ => text;

    /// <summary>The code the app would show at that time, for the key that the command showed.</summary>
    public static Func<ScriptedTerminal, string?> CodeAt(DateTimeOffset time) => terminal => AuthenticatorCode.At(terminal.Key.Value, time);

    public void Write(string text) => _output.Append(text);

    public void WriteLine(string text) => _output.Append(text).Append('\n');

    public string? ReadLine() => Read(Lines);

    public string? ReadSecret() => Read(Secrets);

    private string? Read(List<string> record)
    {
        string? answer = _answers.TryDequeue(out Func<ScriptedTerminal, string?>? next) ? next(this) : null;
        if (answer is not null)
        {
            record.Add(answer);
            _output.Append('\n');
        }

        return answer;
    }

    [GeneratedRegex(@"(?m)^([A-Z2-7]{4} ){7}[A-Z2-7]{4}$")]
    private static partial Regex KeyLine();

    [GeneratedRegex(@"(?m)^[a-z2-7]{5}-[a-z2-7]{5}$")]
    private static partial Regex RecoveryCodeLine();
}
