using System.Text.Json;
using Xunit;

namespace IntegrationTests;

/// <summary>Reads the emails in the test mailbox, Mailpit, through its API.</summary>
internal sealed class Mailbox(HttpClient mailpit)
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Waits until at least <paramref name="count"/> emails to <paramref name="to"/> have arrived, and reads them all.</summary>
    public async Task<List<MailboxEmail>> WaitForAsync(string to, int count, TimeSpan limit)
    {
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        waiting.CancelAfter(limit);
        using PeriodicTimer timer = new(RetryInterval);
        List<string> ids;
        while ((ids = await SearchAsync(to, waiting.Token)).Count < count)
        {
            await timer.WaitForNextTickAsync(waiting.Token);
        }

        return [.. await Task.WhenAll(ids.Select(id => ReadAsync(id, waiting.Token)))];
    }

    /// <summary>How many emails to <paramref name="to"/> have arrived.</summary>
    public async Task<int> CountAsync(string to) => (await SearchAsync(to, TestContext.Current.CancellationToken)).Count;

    private async Task<List<string>> SearchAsync(string to, CancellationToken cancellationToken)
    {
        Uri search = new($"/api/v1/search?limit=100&query={Uri.EscapeDataString($"to:\"{to}\"")}", UriKind.Relative);
        using JsonDocument found = JsonDocument.Parse(await mailpit.GetStringAsync(search, cancellationToken));
        return [.. found.RootElement.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("ID").GetString()!)];
    }

    private async Task<MailboxEmail> ReadAsync(string id, CancellationToken cancellationToken)
    {
        Uri address = new($"/api/v1/message/{Uri.EscapeDataString(id)}", UriKind.Relative);
        using JsonDocument message = JsonDocument.Parse(await mailpit.GetStringAsync(address, cancellationToken));
        JsonElement root = message.RootElement;
        return new MailboxEmail(
            root.GetProperty("To")[0].GetProperty("Address").GetString()!,
            root.GetProperty("Subject").GetString()!,
            root.GetProperty("Text").GetString()!,
            root.GetProperty("HTML").GetString()!);
    }
}
