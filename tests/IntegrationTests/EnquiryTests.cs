using System.Net;
using System.Text.RegularExpressions;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Xunit;

namespace IntegrationTests;

/// <summary>The enquiry form, on a database of its own, so that a test can count the enquiries stored.</summary>
public sealed partial class EnquiryTests(RunningApp app) : IAsyncLifetime
{
    private const string EnquiryAddress = "/enquiry";
    private const string ReceivedAddress = "/enquiry?step=received";
    private const string Received = "We have received your enquiry";
    private const string Emergency = "If there is a fire or someone is hurt, call 999 now.";
    private const string AdviceHeading = "Do not wait for a quote";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";

    private static readonly DateTimeOffset Now = new(2026, 7, 1, 14, 30, 0, TimeSpan.FromHours(1));

    private readonly AppDbContext _database = app.OpenDatabase("EnquiryTests");
    private readonly string _marker = Guid.NewGuid().ToString("N");

    public static TheoryData<string, string, bool> FieldsAtAndPastTheirLimits => new()
    {
        { "Name", new string('a', 100), true },
        { "Name", new string('a', 101), false },
        { "Name", "", false },
        { "Email", Email(254), true },
        { "Email", Email(255), false },
        { "Email", "", false },
        { "Phone", "01632 96000", true },
        { "Phone", "01632 9600", false },
        { "Phone", "+44 7700 900000", true },
        { "Phone", "07700 9000000", false },
        { "Postcode", "zz11ab", true },
        { "Postcode", "ZZ1 1ABC", false },
        { "Message", new string('m', 1000), true },
        { "Message", new string('m', 1001), false },
        { "Message", "", false },
    };

    public async ValueTask InitializeAsync() => await _database.Database.MigrateAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // I45.1
    [Fact]
    public async Task ValidDetails_AreStoredAsNewWithTheTimeInUtc_AndThePageSaysReceived()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);

        using HttpResponseMessage response = await SendAsync(client, token, Details());
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ReceivedAddress, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.StartsWith(Emergency, Whitespace().Replace(Tag().Replace(main, ""), " ").Trim(), StringComparison.Ordinal);
        Assert.Contains(Received, main, StringComparison.Ordinal);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
        Assert.DoesNotContain("email", main[main.IndexOf(Received, StringComparison.Ordinal)..], StringComparison.OrdinalIgnoreCase);
        Enquiry stored = Assert.Single(await StoredAsync());
        Assert.Equal("Testname O'Example-Person", stored.Name);
        Assert.Equal($"{_marker}@example.com", stored.Email);
        Assert.Equal("07700900123", stored.Phone);
        Assert.Equal("ZZ1 1AB", stored.Postcode);
        Assert.Equal($"Can you fit an outside light?\nRef {_marker}", stored.Message);
        Assert.Equal(EnquiryState.New, stored.State);
        Assert.Equal(Now, stored.ReceivedAt);
        Assert.Equal(TimeSpan.Zero, stored.ReceivedAt.Offset);
    }

    // I45.2
    [Theory]
    [MemberData(nameof(FieldsAtAndPastTheirLimits))]
    public async Task Field_AtAndJustPastItsLimit_IsStoredOrNamedWithNothingLost(string field, string value, bool allowed)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        Dictionary<string, string> details = Details();
        details[field] = value;
        int before = await _database.Enquiries.CountAsync(TestContext.Current.CancellationToken);

        using HttpResponseMessage response = await SendAsync(client, token, details);
        string main = await ReadMainAsync(response);
        int after = await _database.Enquiries.CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(allowed ? before + 1 : before, after);
        Assert.Equal(allowed, main.Contains(Received, StringComparison.Ordinal));
        if (!allowed)
        {
            string problems = main[main.IndexOf("role=\"alert\"", StringComparison.Ordinal)..main.IndexOf("<form", StringComparison.Ordinal)];
            Assert.Equal(1, ProblemItem().Count(problems));
            Assert.Contains(Label(field), problems, StringComparison.Ordinal);
            AssertKept(main, details);
        }
    }

    // I45.2
    [Fact]
    public async Task EveryFieldWrong_NamesEachField_StoresNothing_AndKeepsWhatWasTyped()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        Dictionary<string, string> details = new()
        {
            ["Name"] = "R2-D2 <b>",
            ["Email"] = "not an email & more",
            ["Phone"] = "12345",
            ["Postcode"] = "not a postcode",
            ["Message"] = new string('m', 1001),
        };

        using HttpResponseMessage response = await SendAsync(client, token, details);
        string main = await ReadMainAsync(response);

        Assert.Empty(await _database.Enquiries.Where(enquiry => enquiry.Message.Length > 1000).ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(5, ProblemItem().Count(main));
        Assert.All(details.Keys, field => Assert.Contains($"<li><strong>{Label(field)}:", main, StringComparison.Ordinal));
        AssertKept(main, details);
    }

    // The message is plain text: markup in it is shown as typed and never runs.
    [Fact]
    public async Task Message_WithMarkup_IsShownAsText()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        Dictionary<string, string> details = Details();
        details["Email"] = "";
        details["Message"] = "<script>alert(1)</script>";

        using HttpResponseMessage response = await SendAsync(client, token, details);
        string page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;</textarea>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert(1)", page, StringComparison.Ordinal);
    }

    // S7.4. No email is sent for any enquiry yet: that comes with story S9.
    [Fact]
    public async Task TrapField_FilledIn_StoresNothingButLooksLikeSuccess()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        Dictionary<string, string> trapped = Details();
        trapped["Website"] = "http://spam.example";

        using HttpResponseMessage response = await SendAsync(client, token, trapped);
        using HttpResponseMessage real = await SendAsync(client, token, Details());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ReceivedAddress, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Equal(await ReadMainAsync(real), await ReadMainAsync(response));
        Assert.Single(await StoredAsync());
    }

    // I45.3
    [Fact]
    public async Task Form_HasAWorkingPrivacyLinkBesideIt()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();

        string page = await client.GetStringAsync(new Uri(EnquiryAddress, UriKind.Relative), TestContext.Current.CancellationToken);
        string form = page[page.IndexOf("<form", StringComparison.Ordinal)..page.IndexOf("</form>", StringComparison.Ordinal)];
        using HttpResponseMessage privacy = await client.GetAsync(new Uri("/privacy", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("<a href=\"/privacy\">privacy notice</a>", form, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, privacy.StatusCode);
        Assert.Contains("<h1>Privacy notice</h1>", await privacy.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    // I45.4
    [Fact]
    public async Task DangerSign_TickedToday_ShowsAdviceAndStoresNothing()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        using (FormUrlEncodedContent danger = Form(token, "safety", new() { ["Signs"] = "Exposed wires" }))
        {
            using HttpResponseMessage answer = await client.PostAsync(new Uri("/quote", UriKind.Relative), danger, TestContext.Current.CancellationToken);
            Assert.Contains("max-age=86400", Assert.Single(answer.Headers.GetValues("Set-Cookie")), StringComparison.Ordinal);
        }

        using HttpResponseMessage opened = await client.GetAsync(new Uri(EnquiryAddress, UriKind.Relative), TestContext.Current.CancellationToken);
        using HttpResponseMessage sent = await SendAsync(client, token, Details());

        foreach (HttpResponseMessage response in new[] { opened, sent })
        {
            string main = await ReadMainAsync(response);
            Assert.Contains(AdviceHeading, main, StringComparison.Ordinal);
            Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
            Assert.DoesNotContain("<form", main, StringComparison.Ordinal);
            Assert.DoesNotContain(Received, main, StringComparison.Ordinal);
        }

        Assert.Empty(await StoredAsync());
    }

    // I45.5. Six cannot fit in one hour, wherever the minute-long steps of the hour fall.
    [Fact]
    public async Task SixthEnquiryInAnHour_StoresNothing_KeepsTheDetails_AndGivesThePhoneNumber()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        for (int count = 1; count <= 5; count++)
        {
            using HttpResponseMessage allowed = await SendAsync(client, token, Details());
            Assert.True(allowed.IsSuccessStatusCode && (await ReadMainAsync(allowed)).Contains(Received, StringComparison.Ordinal), $"Enquiry {count} was refused.");
        }

        Dictionary<string, string> sixth = Details();
        sixth["Message"] = "The sixth";
        using HttpResponseMessage refused = await SendAsync(client, token, sixth);
        string main = await ReadMainAsync(refused);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("Please call 07700 900000 instead.", main, StringComparison.Ordinal);
        AssertKept(main, sixth);
        Assert.Equal(5, (await StoredAsync()).Count);
    }

    // I45.6
    [Theory]
    [InlineData("")]
    [InlineData("CfDJ8NotARealTokenFromThisWebsite")]
    public async Task Form_WithoutItsToken_IsRefusedAndStoresNothing(string token)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        await GetTokenAsync(client);

        using HttpResponseMessage response = await SendAsync(client, token, Details());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    // I45.7
    [Fact]
    public async Task Enquiry_WithKnownDetails_NeverAppearsInTheLogs()
    {
        using LogRecorder logs = new();
        await using WebApplicationFactory<Program> factory = CreateFactory().WithWebHostBuilder(
            host => host.ConfigureServices(services => services.AddLogging(logging => logging.AddProvider(logs))));
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client);
        Dictionary<string, string> details = Details();

        using HttpResponseMessage received = await SendAsync(client, token, details);
        details["Name"] = "Testname Wrongly 1";
        using HttpResponseMessage refused = await SendAsync(client, token, details);

        Enquiry stored = Assert.Single(await StoredAsync());
        string[] known = [.. details.Values, stored.Name, stored.Phone!, stored.Message, "Testname", _marker, "900123", "ZZ1 1AB", "outside light"];
        Assert.Contains(logs.Lines, line => line.Contains($"Enquiry {stored.Id} received", StringComparison.Ordinal));
        Assert.All(known, detail => Assert.DoesNotContain(logs.Lines, line => line.Contains(detail, StringComparison.OrdinalIgnoreCase)));
    }

    // The trap is hidden from people, from screen readers and from the keyboard. The pages come from the built image.
    [Fact]
    public async Task TrapField_InABrowser_CannotBeSeenOrReached()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            BaseURL = app.Web.BaseAddress!.ToString(),
            ViewportSize = new ViewportSize { Width = 375, Height = 667 },
        });
        await page.GotoAsync(EnquiryAddress);

        ILocator trap = page.Locator("#website");
        LocatorBoundingBoxResult? box = await trap.BoundingBoxAsync();
        Assert.True(box is null || box.X + box.Width <= 0, "The trap field is on the screen.");
        Assert.Equal(0, await page.GetByRole(AriaRole.Textbox, new PageGetByRoleOptions { Name = "Leave this empty" }).CountAsync());
        await page.GetByLabel("Your message").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("privacy notice", await page.EvaluateAsync<string>("document.activeElement.textContent"));
        Assert.Equal(375, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.ConfigureServices(services => services.AddSingleton<TimeProvider>(new FixedTime(Now)));
        });

    /// <summary>Valid details, invented for each test. Only the message and email hold the marker that finds them again.</summary>
    private Dictionary<string, string> Details() => new()
    {
        ["Name"] = "Testname O'Example-Person",
        ["Email"] = $"{_marker}@example.com",
        ["Phone"] = "+44 7700 900123",
        ["Postcode"] = "zz1 1ab",
        ["Message"] = $"Can you fit an outside light?\r\nRef {_marker}",
    };

    private async Task<List<Enquiry>> StoredAsync() =>
        await _database.Enquiries.AsNoTracking()
            .Where(enquiry => enquiry.Email == $"{_marker}@example.com" || enquiry.Message.Contains(_marker))
            .ToListAsync(TestContext.Current.CancellationToken);

    private static string Label(string field) => field switch
    {
        "Name" => "Your name",
        "Email" => "Email address",
        "Phone" => "Phone number (optional)",
        "Postcode" => "Postcode (optional)",
        _ => "Your message",
    };

    /// <summary>Each answer is back in its box, exactly as typed, apart from the browser's line breaks.</summary>
    private static void AssertKept(string main, Dictionary<string, string> details)
    {
        // An empty box has no value to keep.
        foreach ((string field, string value) in details.Where(detail => detail.Key != "Message" && detail.Value.Length > 0))
        {
            Assert.Contains($"name=\"{field}\"", main, StringComparison.Ordinal);
            Assert.Contains($"value=\"{value}\"", main, StringComparison.Ordinal);
        }

        Assert.Contains($">{details["Message"].ReplaceLineEndings("\n")}</textarea>", main.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    // 64 + 1 + 63 + 1 + 63 + 1 + 61 = 254 characters, with the last label longer by one past that.
    private static string Email(int length) =>
        $"{new string('a', 64)}@{new string('b', 63)}.{new string('c', 63)}.{new string('d', length - 193)}";

    private static async Task<string> GetTokenAsync(HttpClient client)
    {
        string page = await client.GetStringAsync(new Uri("/quote", UriKind.Relative), TestContext.Current.CancellationToken);
        return TokenField().Match(page).Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string token, Dictionary<string, string> details)
    {
        using FormUrlEncodedContent content = Form(token, "enquiry", details);
        return await client.PostAsync(new Uri(EnquiryAddress, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static FormUrlEncodedContent Form(string token, string form, Dictionary<string, string> fields) =>
        new(fields.Append(KeyValuePair.Create("_handler", form)).Append(KeyValuePair.Create("__RequestVerificationToken", token)));

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return page[page.IndexOf("<main>", StringComparison.Ordinal)..page.IndexOf("</main>", StringComparison.Ordinal)];
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenField();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("<li><strong>")]
    private static partial Regex ProblemItem();
}
