using System.Data.Common;
using Infrastructure;

namespace Web;

/// <summary>
/// Deletes the internet addresses of booking requests once they are 24 hours old: at startup and then every
/// <see cref="Interval"/>, which is well inside the hour allowed. Every copy of the website does this, which is harmless.
/// </summary>
public sealed class SenderCleanup(IServiceScopeFactory scopes, TimeProvider time, ILogger<SenderCleanup> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval, time);
        do
        {
            await DeleteExpiredAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        try
        {
            int deleted = await scope.ServiceProvider.GetRequiredService<StoredSenders>().DeleteExpiredAsync(cancellationToken);
            Log.SendersDeleted(logger, deleted);
        }
        catch (DbException failure)
        {
            // The next tick tries again. One failure must not stop the website.
            Log.SendersNotDeleted(logger, failure);
        }
    }
}
