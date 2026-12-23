using System.Collections.Concurrent;

namespace IntegrationTests;

/// <summary>Keeps every address a client asks for and every address it is redirected to, as a browser's address bar would show them.</summary>
public sealed class AddressRecorder : DelegatingHandler
{
    private readonly ConcurrentQueue<string> _seen = new();

    public IReadOnlyCollection<string> Seen => _seen;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        _seen.Enqueue(request.RequestUri!.ToString());
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.Location is { } location)
        {
            _seen.Enqueue(location.ToString());
        }

        return response;
    }
}
