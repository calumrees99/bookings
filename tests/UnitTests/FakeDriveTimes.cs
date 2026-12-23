using Domain;

namespace UnitTests;

/// <summary>The drives in the S4 worked example, the same either way. A place not listed has no known drive. Only the drive matters here.</summary>
internal sealed class FakeDriveTimes : IDriveTimes
{
    private static readonly Dictionary<(string, string), int> Minutes = new()
    {
        [("P1", "P2")] = 10,
        [("P2", "P3")] = 40,
        [("P1", "P3")] = 30,
    };

    private static readonly HashSet<string> Known = ["P1", "P2", "P3"];

    public int Asked { get; private set; }

    public Task<DriveResult> FromBaseAsync(string postcode, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The drive from base blocks nothing.");

    public Task<DriveResult> BetweenAsync(string fromPostcode, string toPostcode, CancellationToken cancellationToken)
    {
        Asked++;
        return Task.FromResult(new DriveResult(PostcodeLookup.NotAPostcode(), PostcodeLookup.NotAPostcode(), Drive(fromPostcode, toPostcode)));
    }

    private static TimeSpan? Drive(string from, string to)
    {
        if (!Known.Contains(from) || !Known.Contains(to))
        {
            return null;
        }

        if (from == to)
        {
            return TimeSpan.Zero;
        }

        return TimeSpan.FromMinutes(Minutes.TryGetValue((from, to), out int there) ? there : Minutes[(to, from)]);
    }
}
