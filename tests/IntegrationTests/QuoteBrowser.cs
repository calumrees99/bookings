using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Xunit;

namespace IntegrationTests;

/// <summary>One browser on the quote pages, with cookies the test can read and change.</summary>
internal sealed partial class QuoteBrowser
{
    public static readonly Uri Site = new("http://localhost");

    private const string JobStep = "/quote?step=job";

    private readonly HttpClient _client;

    public QuoteBrowser(WebApplicationFactory<Program> factory, Uri? site = null, bool followRedirects = true)
    {
        DelegatingHandler cookies = new CookieContainerHandler(Cookies);
        _client = followRedirects
            ? factory.CreateDefaultClient(site ?? Site, new RedirectHandler(), cookies)
            : factory.CreateDefaultClient(site ?? Site, cookies);
    }

    public CookieContainer Cookies { get; } = new();

    public Task<HttpResponseMessage> GetAsync(string address) =>
        _client.GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

    /// <summary>Answers "none apply" and returns the form token.</summary>
    public async Task<string> PassSafetyAsync()
    {
        string page = await _client.GetStringAsync(new Uri("/quote", UriKind.Relative), TestContext.Current.CancellationToken);
        string token = TokenField().Match(page).Groups[1].Value;
        using HttpResponseMessage answer = await SendAsync("/quote", token, "safety", "NoneApply=true");
        Assert.True(answer.IsSuccessStatusCode || answer.StatusCode == HttpStatusCode.Redirect);
        return token;
    }

    public Task<HttpResponseMessage> SendJobAsync(string job, string token, string answers) =>
        SendAsync($"{JobStep}&job={job}", token, "job", answers);

    /// <summary>Sends a form. The answers are written like "Units=3&amp;Postcode=ZZ1 1AB".</summary>
    public async Task<HttpResponseMessage> SendAsync(string address, string token, string form, string answers)
    {
        IEnumerable<KeyValuePair<string, string>> fields = answers.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(answer => answer.Split('=', 2))
            .Select(parts => KeyValuePair.Create(parts[0], parts[1]))
            .Append(KeyValuePair.Create("_handler", form))
            .Append(KeyValuePair.Create("__RequestVerificationToken", token));
        using FormUrlEncodedContent content = new(fields);
        return await _client.PostAsync(new Uri(address, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenField();
}
