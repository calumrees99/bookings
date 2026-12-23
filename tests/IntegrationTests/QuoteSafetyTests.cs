using System.Net;
using System.Text.RegularExpressions;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Xunit;

namespace IntegrationTests;

/// <summary>The safety questions that start the quote journey.</summary>
public sealed partial class QuoteSafetyTests(RunningApp app)
{
    private const string QuoteAddress = "/quote";
    private const string NextStep = "/quote?step=job";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";
    private const string JobQuestion = "What job do you need?";

    private static readonly string[] Advice =
    [
        "Call 999</a> if there is a fire or someone is hurt.",
        "If it is safe to reach, turn off the main switch, and do not touch the affected area.",
        "If the whole street has lost power, <a href=\"tel:105\">call 105</a>.",
        PhoneLink,
    ];

    public static TheoryData<string> DangerSigns => [.. SafetyCheck.DangerSigns];

    // S2.1 and S2.2. No quote, hold or booking exists yet, so every later step is refused by its address and by its form.
    [Theory]
    [MemberData(nameof(DangerSigns))]
    public async Task DangerSign_TickedAlone_ShowsAdviceAndRefusesLaterSteps(string sign)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        using HttpResponseMessage answer = await SendAsync(client, QuoteAddress, token, "safety", ("Signs", sign));
        AssertAdvice(await ReadMainAsync(answer));

        using HttpResponseMessage page = await client.GetAsync(new Uri(NextStep, UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        AssertAdvice(await ReadMainAsync(page));
        foreach (string form in new[] { "quote", "hold", "booking" })
        {
            using HttpResponseMessage direct = await SendAsync(client, NextStep, token, form, ("NoneApply", "true"));
            Assert.False(direct.IsSuccessStatusCode, $"The {form} form was accepted after a danger sign.");
        }
    }

    // S2.3
    [Fact]
    public async Task Questions_Unanswered_StopTheCustomerAndSayWhy()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        using HttpResponseMessage empty = await SendAsync(client, QuoteAddress, token, "safety");
        using HttpResponseMessage skipped = await client.GetAsync(new Uri(NextStep, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, skipped.StatusCode);
        foreach (string main in new[] { await ReadMainAsync(empty), await ReadMainAsync(skipped) })
        {
            Assert.Contains("We need to know it is safe before we can go on.", main, StringComparison.Ordinal);
            Assert.Contains("None of these apply", main, StringComparison.Ordinal);
            Assert.DoesNotContain(JobQuestion, main, StringComparison.Ordinal);
        }
    }

    // I32.1
    [Fact]
    public async Task DangerSign_ThenNoneApply_StillShowsAdviceForADay()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        using HttpResponseMessage danger = await SendAsync(client, QuoteAddress, token, "safety", ("Signs", "Exposed wires"));
        using HttpResponseMessage changed = await SendAsync(client, QuoteAddress, token, "safety", ("NoneApply", "true"));
        using HttpResponseMessage reopened = await client.GetAsync(new Uri(QuoteAddress, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("max-age=86400", Assert.Single(danger.Headers.GetValues("Set-Cookie")), StringComparison.Ordinal);
        Assert.False(changed.Headers.Contains("Set-Cookie"));
        AssertAdvice(await ReadMainAsync(changed));
        AssertAdvice(await ReadMainAsync(reopened));
    }

    // I32.2
    [Fact]
    public async Task DangerSignAndNoneApply_TickedTogether_ShowAdvice()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        using HttpResponseMessage answer = await SendAsync(
            client, QuoteAddress, token, "safety", ("Signs", "Exposed wires"), ("NoneApply", "true"));

        AssertAdvice(await ReadMainAsync(answer));
    }

    // I32.3, changed by issue 44: the next step now asks about the job instead of saying quotes are not ready.
    [Fact]
    public async Task NoneApply_LeadsToTheJobQuestions()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        using HttpResponseMessage answer = await SendAsync(client, QuoteAddress, token, "safety", ("NoneApply", "true"));
        string main = await ReadMainAsync(answer);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(NextStep, answer.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains(JobQuestion, main, StringComparison.Ordinal);
        Assert.DoesNotContain("Online quotes are not ready yet.", main, StringComparison.Ordinal);
    }

    // I32.4
    [Fact]
    public async Task SafetyForm_WithoutItsToken_IsRefused()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage answer = await SendAsync(client, QuoteAddress, "", "safety", ("NoneApply", "true"));

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.False(answer.Headers.Contains("Set-Cookie"));
    }

    // I32.5. The last safe answer is refused whether or not a new minute starts part way, because 61 cannot fit in two minutes.
    [Fact]
    public async Task SafetyForm_SentTooOften_AsksToWaitButStillGivesAdvice()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        string? refused = null;
        for (int count = 0; count < 61 && refused is null; count++)
        {
            using HttpResponseMessage answer = await SendAsync(client, QuoteAddress, token, "safety", ("NoneApply", "true"));
            Assert.True(count >= 30 || answer.IsSuccessStatusCode, $"Form {count + 1} was refused.");
            refused = answer.StatusCode == HttpStatusCode.TooManyRequests ? await ReadMainAsync(answer) : null;
        }

        Assert.NotNull(refused);
        Assert.Contains("Wait a minute and try again, or call 07700 900000.", refused, StringComparison.Ordinal);
        using HttpResponseMessage danger = await SendAsync(client, QuoteAddress, token, "safety", ("Signs", "Exposed wires"));
        AssertAdvice(await ReadMainAsync(danger));
    }

    // I35.1. A new factory is a new copy of the website, with nothing kept in memory from the one that showed the form.
    [Fact]
    public async Task DangerSign_SentAfterARestart_ShowsAdvice()
    {
        CookieContainer cookies = new();
        string token = await OpenQuestionsThenRestartAsync(cookies);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory, cookies);

        using HttpResponseMessage answer = await SendAsync(client, QuoteAddress, token, "safety", ("Signs", "Sparks or scorch marks"));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        AssertAdvice(await ReadMainAsync(answer));
    }

    // I35.2
    [Fact]
    public async Task NoneApply_SentAfterARestart_ReachesTheNextStep()
    {
        CookieContainer cookies = new();
        string token = await OpenQuestionsThenRestartAsync(cookies);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory, cookies);

        using HttpResponseMessage answer = await SendAsync(client, QuoteAddress, token, "safety", ("NoneApply", "true"));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(NextStep, answer.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains(JobQuestion, await ReadMainAsync(answer), StringComparison.Ordinal);
    }

    // I35.3
    [Theory]
    [InlineData("")]
    [InlineData("CfDJ8NotARealTokenFromThisWebsite")]
    public async Task SafetyForm_WithAMissingOrFalseTokenAfterARestart_IsRefused(string falseToken)
    {
        CookieContainer cookies = new();
        string token = await OpenQuestionsThenRestartAsync(cookies);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = CreateClient(factory, cookies);

        using HttpResponseMessage refused = await SendAsync(client, QuoteAddress, falseToken, "safety", ("NoneApply", "true"));
        using HttpResponseMessage altered = await SendAsync(client, QuoteAddress, token[..^4] + "AAAA", "safety", ("NoneApply", "true"));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, altered.StatusCode);
        Assert.Null(cookies.GetAllCookies()["quote-safety"]);
    }

    // S2.1 and S2.3 again in Chrome on a small phone, using only the keyboard. The pages come from the built image.
    [Fact]
    public async Task Questions_InABrowserWithAKeyboard_LeadToAdvice()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            BaseURL = app.Web.BaseAddress!.ToString(),
            ViewportSize = new ViewportSize { Width = 375, Height = 667 },
        });
        await page.GotoAsync(QuoteAddress);

        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue" }).PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Tick each danger sign that applies");
        await page.GetByLabel("Exposed wires").PressAsync("Space");
        await page.GetByLabel("Exposed wires").PressAsync("Enter");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Do not wait for a quote" })).ToBeVisibleAsync();
        Assert.Equal(375, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", app.ConnectionString));

    /// <summary>Opens the safety questions on one copy of the website, which then stops, and returns the form's token.</summary>
    private async Task<string> OpenQuestionsThenRestartAsync(CookieContainer cookies)
    {
        string token;
        await using (WebApplicationFactory<Program> before = CreateFactory())
        {
            using HttpClient client = CreateClient(before, cookies);
            token = await GetTokenAsync(client);
        }

        await using AppDbContext database = app.OpenDatabase();
        Assert.NotEmpty(await database.DataProtectionKeys.ToListAsync(TestContext.Current.CancellationToken));
        return token;
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, CookieContainer cookies) =>
        factory.CreateDefaultClient(new Uri("http://localhost"), new RedirectHandler(), new CookieContainerHandler(cookies));

    private static async Task<string> GetTokenAsync(HttpClient client)
    {
        string page = await client.GetStringAsync(new Uri(QuoteAddress, UriKind.Relative), TestContext.Current.CancellationToken);
        return TokenField().Match(page).Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, string address, string token, string form, params (string Name, string Value)[] fields)
    {
        using FormUrlEncodedContent content = new(
            fields.Append(("_handler", form)).Append(("__RequestVerificationToken", token))
                .Select(field => KeyValuePair.Create(field.Item1, field.Item2)));
        return await client.PostAsync(new Uri(address, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return page[page.IndexOf("<main>", StringComparison.Ordinal)..];
    }

    private static void AssertAdvice(string main)
    {
        Assert.All(Advice, line => Assert.Contains(line, main, StringComparison.Ordinal));
        Assert.DoesNotContain("<form", main, StringComparison.Ordinal);
        Assert.DoesNotContain(JobQuestion, main, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenField();
}
