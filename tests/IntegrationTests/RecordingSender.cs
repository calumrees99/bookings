using System.Collections.Concurrent;
using Domain;

namespace IntegrationTests;

/// <summary>
/// Keeps every email it is given in place of a mail service. With <paramref name="sendsBeforeStopping"/>, it accepts that
/// many and then hangs until the website stops, like a copy that stops part way through a send.
/// </summary>
internal sealed class RecordingSender(int sendsBeforeStopping = int.MaxValue) : IEmailSender
{
    private readonly ConcurrentQueue<Email> _sent = new();
    private readonly TaskCompletionSource _hanging = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyCollection<Email> Sent => _sent;

    /// <summary>Completes once a send hangs.</summary>
    public Task Hanging => _hanging.Task;

    public async Task SendAsync(Email email, CancellationToken cancellationToken)
    {
        if (_sent.Count >= sendsBeforeStopping)
        {
            _hanging.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        // Lets another copy of the website run in between, as a real send would.
        await Task.Yield();
        _sent.Enqueue(email);
    }
}
