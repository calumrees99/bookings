using System.Text;
using System.Text.RegularExpressions;

namespace ArchitectureTests;

/// <summary>Reads .github/CODEOWNERS the way GitHub does: the last pattern that matches a path gives its owners.</summary>
internal static class CodeOwners
{
    private static readonly IReadOnlyList<(Regex Pattern, string[] Owners)> Rules =
    [
        .. from line in File.ReadLines(Path.Combine(Repo.Root, ".github", "CODEOWNERS"))
           let text = line.Trim()
           where text.Length > 0 && !text.StartsWith('#')
           let parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
           select (ToRegex(parts[0]), parts[1..]),
    ];

    public static IReadOnlyList<string> For(string path) =>
        Rules.LastOrDefault(rule => rule.Pattern.IsMatch(path)).Owners ?? [];

    private static Regex ToRegex(string pattern)
    {
        bool folder = pattern.EndsWith('/');
        string body = pattern.Trim('/');
        bool anchored = pattern.StartsWith('/') || body.Contains('/', StringComparison.Ordinal);
        StringBuilder regex = new(anchored ? "^" : "^(?:.*/)?");
        for (int i = 0; i < body.Length; i++)
        {
            regex.Append(body[i] switch
            {
                '*' when i + 1 < body.Length && body[i + 1] == '*' => ".*",
                '*' => "[^/]*",
                '?' => "[^/]",
                _ => Regex.Escape(body[i].ToString()),
            });
            i += body[i] == '*' && i + 1 < body.Length && body[i + 1] == '*' ? 1 : 0;
        }

        regex.Append(folder ? "/.*$" : "(?:/.*)?$");
        return new Regex(regex.ToString(), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }
}
