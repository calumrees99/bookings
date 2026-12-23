namespace Domain;

/// <summary>Asks for each drive once, because many start times share the same visits either side.</summary>
internal sealed class DriveMemo(IDriveTimes drives)
{
    private readonly Dictionary<(string From, string To), TimeSpan?> _known = [];

    /// <summary>Null when either place is unknown.</summary>
    public async Task<TimeSpan?> BetweenAsync(string from, string to, CancellationToken cancellationToken)
    {
        if (!_known.TryGetValue((from, to), out TimeSpan? drive))
        {
            drive = (await drives.BetweenAsync(from, to, cancellationToken)).Drive;
            _known[(from, to)] = drive;
        }

        return drive;
    }
}
