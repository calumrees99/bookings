using System.Data.Common;
using Domain;
using Infrastructure;
using Microsoft.Extensions.Options;

namespace Web;

/// <summary>
/// Sends waiting messages (story S9): at startup and then every <see cref="EmailOptions.CheckEverySeconds"/>. Every copy
/// of the website runs one, and <see cref="StoredMessages"/> lets only one of them send each message. A message that
/// fails stays waiting, and is tried again once its claim runs out.
/// </summary>
public sealed class MessageSender(
    IServiceScopeFactory scopes, IEmailSender sender, IOptions<EmailOptions> options, TimeProvider time, ILogger<MessageSender> logger) : BackgroundService
{
    private const int Batch = 20;

    /// <summary>Names this copy of the website in its claims.</summary>
    private readonly Guid _claimant = Guid.NewGuid();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(options.Value.CheckEverySeconds), time);
        do
        {
            await SendWaitingAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SendWaitingAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        StoredMessages messages = scope.ServiceProvider.GetRequiredService<StoredMessages>();
        try
        {
            List<Guid> waiting;
            do
            {
                waiting = await messages.FindWaitingAsync(Batch, cancellationToken);
                foreach (Guid id in waiting)
                {
                    await SendAsync(messages, id, cancellationToken);
                }
            }
            while (waiting.Count == Batch);
        }
        catch (DbException failure)
        {
            // The next tick tries again. One failure must not stop the website.
            Log.MessagesNotChecked(logger, failure.GetType().Name);
        }
    }

    private async Task SendAsync(StoredMessages messages, Guid id, CancellationToken cancellationToken)
    {
        TimeSpan claim = TimeSpan.FromSeconds(options.Value.ClaimSeconds);
        if (await messages.ClaimAsync(id, _claimant, claim, cancellationToken) is not { } message)
        {
            return;
        }

        try
        {
            await sender.SendAsync(message.ToEmail(), cancellationToken);
        }
        catch (EmailNotSentException failure)
        {
            await messages.MarkNotSentAsync(id, _claimant, cancellationToken);
            Log.MessageNotSent(logger, id, message.Code, message.BookingId, failure.Reason);
            return;
        }

        // Once the mail service has the email, a stop must not leave it unmarked, or it would be sent again.
        bool marked = await messages.MarkSentAsync(id, _claimant, CancellationToken.None);
        Log.MessageSent(logger, id, message.Code, message.BookingId, marked);
    }
}
