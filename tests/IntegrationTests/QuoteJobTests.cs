using System.Net;
using System.Text.RegularExpressions;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Xunit;

namespace IntegrationTests;

/// <summary>The questions about the job and the estimate, on a database of their own so that the VAT setting can change.</summary>
public sealed partial class QuoteJobTests(RunningApp app) : IAsyncLifetime
{
    private const string JobStep = "/quote?step=job";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";
    private const string FinalPrice = "Estimate. We agree the final price with you before work starts.";

    /// <summary>Only in this test database: 25 minutes from the base, for case Q2.</summary>
    private const string TestOnlyPostcode = "ZZ1 1AH";

    private readonly AppDbContext _database = app.OpenDatabase("QuoteJobTests");

    public static TheoryData<string> DangerSignsAndUnanswered => [.. SafetyCheck.DangerSigns, ""];

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        if (!await _database.Postcodes.AnyAsync(row => row.Postcode == TestOnlyPostcode, cancellationToken))
        {
            _database.Postcodes.Add(new PostcodeLocation { Postcode = TestOnlyPostcode, Latitude = 53.90000, Longitude = -1.55000 });
            await _database.SaveChangesAsync(cancellationToken);
        }

        await _database.PriceLists.Where(list => list.Version > 1).ExecuteDeleteAsync(cancellationToken);
        await SetVatRegisteredAsync(false);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // S3.1 and S3.2: the cases from PriceEstimatorTests, through the page, the stored price list and the postcode table.
    [Theory]
    [InlineData("Q1", "J1", "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB", false, "£60 to £90", "1 hour")]
    [InlineData("Q2", "J2", "Units=3&Bathroom=no&Age=before-1970&Postcode=ZZ1 1AH", false, "£225 to £615", "4 hours")]
    [InlineData("Q3", "J1", "Units=2&Bathroom=no&HighCeiling=yes&Postcode=ZZ1 1AD", false, "£120 to £210", "2 hours")]
    [InlineData("Q4", "J5", "Age=not-known&Postcode=ZZ1 1AB", false, "£450 to £960", "8 hours")]
    [InlineData("Q5", "J4", "Units=3&Postcode=zz11af", false, "£200 to £265", "5 hours")]
    [InlineData("Q6", "J3", "Units=3&Bathroom=no&Postcode=ZZ1 1AB", true, "£80 to £140, including VAT", "1 hour 30 minutes")]
    [InlineData("Q7", "J3", "Units=1&Bathroom=no&Postcode=ZZ1 1AB", false, "£60 to £75", "1 hour")]
    public async Task Estimate_StartingPriceList_MatchesExample(string example, string job, string answers, bool vatRegistered, string price, string visit)
    {
        await SetVatRegisteredAsync(vatRegistered);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage response = await SendJobAsync(client, job, token, answers);
        string main = await ReadMainAsync(response);

        Assert.True(response.StatusCode == HttpStatusCode.OK, example);
        Assert.Contains($"<dd>{price}</dd>", main, StringComparison.Ordinal);
        Assert.Contains($"<dd>About {visit}</dd>", main, StringComparison.Ordinal);
        Assert.Contains(FinalPrice, main, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/quote?step=time\">Choose a time</a>", main, StringComparison.Ordinal);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
    }

    // S3.3
    [Fact]
    public async Task Estimate_WhenVatRegistered_IncludesVatAndSaysSo()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);
        const string q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";

        using HttpResponseMessage before = await SendJobAsync(client, "J1", token, q1);
        await SetVatRegisteredAsync(true);
        using HttpResponseMessage after = await SendJobAsync(client, "J1", token, q1);
        string without = await ReadMainAsync(before);
        string with = await ReadMainAsync(after);

        Assert.Contains("<dd>£60 to £90</dd>", without, StringComparison.Ordinal);
        Assert.DoesNotContain("VAT", without, StringComparison.Ordinal);
        Assert.Contains("<dd>£70 to £110, including VAT</dd>", with, StringComparison.Ordinal);
        Assert.Contains(FinalPrice, with, StringComparison.Ordinal);
    }

    // I44.1: both job forms and the address of the questions are refused.
    [Theory]
    [MemberData(nameof(DangerSignsAndUnanswered))]
    public async Task JobForms_WithoutPassingSafety_AreForbidden(string sign)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await GetTokenAsync(client, "/quote");
        if (sign.Length > 0)
        {
            using HttpResponseMessage danger = await SendAsync(client, "/quote", token, "safety", $"Signs={sign}");
        }

        using HttpResponseMessage questions = await client.GetAsync(new Uri($"{JobStep}&job=J1", UriKind.Relative), TestContext.Current.CancellationToken);
        using HttpResponseMessage choose = await SendAsync(client, JobStep, token, "choose", "Job=J1");
        using HttpResponseMessage job = await SendJobAsync(client, "J1", token, "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB");

        foreach (HttpResponseMessage response in new[] { questions, choose, job })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.DoesNotContain("£", await ReadPageAsync(response), StringComparison.Ordinal);
        }
    }

    // I44.2. S3.4 and S3.5 check the enquiry form that now opens as well.
    [Theory]
    [InlineData("J3", "Units=11&Bathroom=no&Postcode=ZZ1 1AB", "We can price up to 10 fronts online.")]
    [InlineData("J1", "Units=1&Bathroom=yes&HighCeiling=no&Postcode=ZZ1 1AB", "Work in a room with a bath or shower has extra safety rules")]
    [InlineData("J7", "Postcode=ZZ1 1AG", "That postcode is further away than we can price online")]
    public async Task Job_ThatCannotBeEstimated_GivesTheReasonAndPhoneNumberButNoPrice(string job, string answers, string reason)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage response = await SendJobAsync(client, job, token, answers);
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(reason, main, StringComparison.Ordinal);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
        Assert.DoesNotContain("£", main, StringComparison.Ordinal);
    }

    // S3.4
    [Theory]
    [InlineData("J3", "Units=11&Bathroom=no&Postcode=zz11ab", "UnitsOutOfRange", "QuoteUnits=11|QuoteBathroom=no", "How many fronts?|11")]
    [InlineData("J1", "Units=2&Bathroom=yes&HighCeiling=no&Postcode=zz11ab", "BathOrShowerRoom", "QuoteUnits=2|QuoteBathroom=yes|QuoteHighCeiling=no", "Is the work in a room with a bath or shower?|Yes")]
    public async Task Job_OverTheLimitOrInABathroom_OpensTheEnquiryFormWithTheAnswers(string job, string answers, string reason, string hidden, string shown)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage response = await SendJobAsync(client, job, token, answers);
        string main = await ReadMainAsync(response);

        AssertEnquiryFormOpened(main, job, reason, "ZZ1 1AB");
        Assert.All(hidden.Split('|'), field => Assert.Equal(field.Split('=')[1], HiddenFields(main)[field.Split('=')[0]]));
        string[] question = shown.Split('|');
        Assert.Contains($"<dt>{question[0]}</dt>", main, StringComparison.Ordinal);
        Assert.Contains($"<dd>{question[1]}</dd>", main, StringComparison.Ordinal);
    }

    // S3.5: P4 is 40 minutes from the base and P5 is 45.
    [Fact]
    public async Task Postcode_At40Minutes_IsPriced_ButAt45Minutes_OpensTheEnquiryForm()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage atP4 = await SendJobAsync(client, "J7", token, "Postcode=ZZ1 1AF");
        using HttpResponseMessage atP5 = await SendJobAsync(client, "J7", token, "Postcode=ZZ1 1AG");
        string priced = await ReadMainAsync(atP4);
        string refused = await ReadMainAsync(atP5);

        Assert.Contains("<h1>Your estimate</h1>", priced, StringComparison.Ordinal);
        Assert.Contains(FinalPrice, priced, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"/enquiry\"", priced, StringComparison.Ordinal);
        AssertEnquiryFormOpened(refused, "J7", "OutsideServiceArea", "ZZ1 1AG");
        Assert.Contains("That postcode is further away than we can price online", refused, StringComparison.Ordinal);
    }

    // S3.6
    [Fact]
    public async Task Postcode_NotInTheTable_SaysSoAndOffersACorrectionOrTheEnquiryForm()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);
        const string answers = "Units=2&Bathroom=no&Age=1970-or-later&Postcode=ZZ9 9ZZ";

        using HttpResponseMessage unknown = await SendJobAsync(client, "J2", token, answers);
        using HttpResponseMessage corrected = await SendJobAsync(client, "J2", token, answers.Replace("ZZ9 9ZZ", "ZZ1 1AB", StringComparison.Ordinal));
        using HttpResponseMessage enquiry = await SendJobAsync(client, "J2", token, $"{answers}&Next=enquiry");
        string choice = await ReadMainAsync(unknown);
        string enquiryForm = await ReadMainAsync(enquiry);

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Contains("We could not find that postcode", choice, StringComparison.Ordinal);
        Assert.Contains("Check it and try again, or send an enquiry instead.", choice, StringComparison.Ordinal);
        Assert.Contains("value=\"ZZ9 9ZZ\"", choice, StringComparison.Ordinal);
        Assert.Contains("value=\"1970-or-later\" checked", choice, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\">Get an estimate</button>", choice, StringComparison.Ordinal);
        Assert.Contains("<button type=\"submit\" name=\"Next\" value=\"enquiry\">Send an enquiry instead</button>", choice, StringComparison.Ordinal);
        Assert.DoesNotContain("£", choice, StringComparison.Ordinal);
        Assert.Contains("<h1>Your estimate</h1>", await ReadMainAsync(corrected), StringComparison.Ordinal);
        AssertEnquiryFormOpened(enquiryForm, "J2", "UnknownPostcode", "ZZ9 9ZZ");
    }

    // I46.2
    [Fact]
    public async Task AnythingElse_WhenChosen_OpensTheEnquiryFormWithNoPrice()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);
        string list = await ReadMainAsync(await client.GetAsync(new Uri(JobStep, UriKind.Relative), TestContext.Current.CancellationToken));

        using HttpResponseMessage response = await SendAsync(client, JobStep, token, "choose", "Job=anything-else");
        string main = await ReadMainAsync(response);

        Assert.Contains("value=\"anything-else\" /> Anything else</label>", list, StringComparison.Ordinal);
        Assert.Equal("/enquiry", response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("<h1>Send an enquiry</h1>", main, StringComparison.Ordinal);
        Assert.Contains("name=\"Message\"", main, StringComparison.Ordinal);
        Assert.DoesNotContain("£", main, StringComparison.Ordinal);
    }

    // I46.1. The customer changes the postcode on the enquiry form, as S3.4 allows.
    [Theory]
    [InlineData("J2", "Units=5&Bathroom=no&Age=before-1970&Postcode=ZZ1 1AB", 5, false, null, PropertyAge.BuiltBefore1970)]
    [InlineData("J1", "Units=2&Bathroom=yes&HighCeiling=yes&Postcode=ZZ1 1AB", 2, true, true, null)]
    [InlineData("J7", "Postcode=ZZ1 1AG", 1, null, null, null)]
    public async Task EnquiryFromAQuote_WhenSent_StoresTheJobQuantityAnswersAndPostcode(
        string job, string answers, int units, bool? bathroom, bool? highCeiling, PropertyAge? age)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);
        string marker = Guid.NewGuid().ToString("N");

        using HttpResponseMessage quote = await SendJobAsync(client, job, token, answers);
        using HttpResponseMessage sent = await SendEnquiryAsync(client, token, HiddenFields(await ReadMainAsync(quote)), marker, "ZZ1 1AD");

        Assert.Equal("/enquiry?step=received", sent.RequestMessage!.RequestUri!.PathAndQuery);
        Enquiry stored = await _database.Enquiries.AsNoTracking().SingleAsync(enquiry => enquiry.Message.Contains(marker), TestContext.Current.CancellationToken);
        Assert.Equal(job, stored.JobCode);
        Assert.Equal(units, stored.Units);
        Assert.Equal(bathroom, stored.InBathOrShowerRoom);
        Assert.Equal(highCeiling, stored.CeilingOver3Metres);
        Assert.Equal(age, stored.PropertyAge);
        Assert.Equal("ZZ1 1AD", stored.Postcode);
    }

    // I46.3: every address the browser is sent to, including each redirect, and every log line at the normal level.
    [Fact]
    public async Task EnquiryFromAQuote_NeverPutsThePostcodeOrAnswersInAnAddressOrALog()
    {
        using LogRecorder logs = new();
        AddressRecorder addresses = new();
        await using WebApplicationFactory<Program> factory = CreateFactory().WithWebHostBuilder(
            host => host.ConfigureServices(services => services.AddLogging(logging => logging.AddProvider(logs))));
        using HttpClient client = factory.CreateDefaultClient(new RedirectHandler(), new CookieContainerHandler(), addresses);
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage quote = await SendJobAsync(client, "J2", token, "Units=5&Bathroom=no&Age=before-1970&Postcode=zz1 1ag");
        Dictionary<string, string> fields = HiddenFields(await ReadMainAsync(quote));
        using HttpResponseMessage refused = await SendEnquiryAsync(client, token, fields, "", "ZZ1 1AG");
        using HttpResponseMessage sent = await SendEnquiryAsync(client, token, fields, Guid.NewGuid().ToString("N"), "ZZ1 1AG");

        Assert.Equal("/enquiry?step=received", sent.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains(addresses.Seen, address => address.Contains("/enquiry", StringComparison.Ordinal));
        string[] values = ["ZZ1 1AG", "ZZ11AG", "ZZ1+1AG", "ZZ1%201AG", "before-1970", "BuiltBefore1970", "QuoteUnits", "QuoteBathroom", "QuoteAge"];
        string[] questions = ["Units", "Bathroom", "Age", "Postcode"];
        Assert.All([.. values, .. questions], secret => Assert.DoesNotContain(addresses.Seen, address => address.Contains(secret, StringComparison.OrdinalIgnoreCase)));
        Assert.All(values, secret => Assert.DoesNotContain(logs.Lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase)));
    }

    // I46.4: each carried answer changed to something the job form does not offer.
    [Theory]
    [InlineData("QuoteUnits", "lots")]
    [InlineData("QuoteUnits", "0")]
    [InlineData("QuoteBathroom", "maybe")]
    [InlineData("QuoteAge", "1850")]
    [InlineData("QuoteHighCeiling", "yes")]
    [InlineData("QuoteJob", "J99")]
    [InlineData("QuoteJob", "J7")]
    [InlineData("QuoteReason", "Cheap")]
    [InlineData("QuoteReason", "0")]
    public async Task EnquiryFromAQuote_WithAnAnswerChanged_IsRefusedAndStoresNothing(string field, string value)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);
        string marker = Guid.NewGuid().ToString("N");
        using HttpResponseMessage quote = await SendJobAsync(client, "J2", token, "Units=5&Bathroom=no&Age=before-1970&Postcode=ZZ1 1AB");
        Dictionary<string, string> fields = HiddenFields(await ReadMainAsync(quote));
        fields[field] = value;

        using HttpResponseMessage sent = await SendEnquiryAsync(client, token, fields, marker, "ZZ1 1AB");
        string main = await ReadMainAsync(sent);

        Assert.Equal(HttpStatusCode.BadRequest, sent.StatusCode);
        Assert.Contains("We could not read your answers about the job, so nothing was sent.", main, StringComparison.Ordinal);
        Assert.False(await _database.Enquiries.AnyAsync(enquiry => enquiry.Message.Contains(marker), TestContext.Current.CancellationToken));
    }

    // I44.3
    [Theory]
    [InlineData("J2", "Units=3&Age=before-1970&Postcode=ZZ1 1AB", "Is the work in a room with a bath or shower? Choose yes or no.", "value=\"3\"|value=\"before-1970\" checked|value=\"ZZ1 1AB\"")]
    [InlineData("J2", "Units=lots&Bathroom=no&Age=before-1970&Postcode=ZZ1 1AB", "How many sockets? Enter a whole number", "value=\"lots\"|value=\"no\" checked|value=\"before-1970\" checked")]
    [InlineData("J2", "Units=0&Bathroom=no&Age=before-1970&Postcode=ZZ1 1AB", "How many sockets? Enter a whole number", "value=\"0\"|value=\"no\" checked")]
    [InlineData("J2", "Units=3&Bathroom=no&Age=1850&Postcode=ZZ1 1AB", "When was the property built? Choose one of the answers.", "value=\"3\"|value=\"no\" checked")]
    [InlineData("J1", "Units=2&Bathroom=no&HighCeiling=maybe&Postcode=ZZ1 1AB", "Is the ceiling over 3 metres high? Choose yes or no.", "value=\"2\"|value=\"ZZ1 1AB\"")]
    [InlineData("J1", "Units=2&Bathroom=no&HighCeiling=no&Postcode=not a postcode", "What is the postcode where the work is? Enter the whole postcode", "value=\"2\"|value=\"not a postcode\"")]
    [InlineData("J1", "Units=2&Bathroom=no&HighCeiling=no", "What is the postcode where the work is?", "value=\"2\"|value=\"no\" checked")]
    public async Task Answer_MissingOrNotAChoice_NamesTheQuestionAndKeepsTheOthers(string job, string answers, string message, string kept)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage response = await SendJobAsync(client, job, token, answers);
        string main = await ReadMainAsync(response);

        Assert.Contains(message, main, StringComparison.Ordinal);
        Assert.All(kept.Split('|'), answer => Assert.Contains(answer, main, StringComparison.Ordinal));
        Assert.DoesNotContain("£", main, StringComparison.Ordinal);
        Assert.DoesNotContain(FinalPrice, main, StringComparison.Ordinal);
    }

    // I44.3 for the first question, which job.
    [Theory]
    [InlineData("")]
    [InlineData("Job=J99")]
    public async Task Job_NotChosenOrNotOnTheList_NamesTheQuestion(string answer)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage chosen = await SendAsync(client, JobStep, token, "choose", answer);
        using HttpResponseMessage address = await client.GetAsync(new Uri($"{JobStep}&job=J99", UriKind.Relative), TestContext.Current.CancellationToken);

        foreach (HttpResponseMessage response in new[] { chosen, address })
        {
            string main = await ReadMainAsync(response);
            Assert.Contains("What job do you need? Choose one of the jobs.", main, StringComparison.Ordinal);
            Assert.Contains("value=\"J7\"", main, StringComparison.Ordinal);
        }
    }

    // The job is chosen first and only its own questions follow, without JavaScript.
    [Fact]
    public async Task Job_WhenChosen_AsksOnlyItsOwnQuestions()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage response = await SendAsync(client, JobStep, token, "choose", "Job=J5");
        string main = await ReadMainAsync(response);

        Assert.Equal($"{JobStep}&job=J5", response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains("When was the property built?", main, StringComparison.Ordinal);
        Assert.Contains("What is the postcode where the work is?", main, StringComparison.Ordinal);
        Assert.DoesNotContain("How many", main, StringComparison.Ordinal);
        Assert.DoesNotContain("bath or shower", main, StringComparison.Ordinal);
        Assert.DoesNotContain("ceiling", main, StringComparison.Ordinal);
    }

    // I44.4
    [Fact]
    public async Task JobForm_WithoutItsToken_IsRefused()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        await PassSafetyAsync(client);

        using HttpResponseMessage response = await SendJobAsync(client, "J7", "", "Postcode=ZZ1 1AB");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("£", await ReadPageAsync(response), StringComparison.Ordinal);
    }

    // I44.5. The last answer is refused whether or not a new minute starts part way, because 61 cannot fit in two minutes.
    [Fact]
    public async Task JobForm_SentTooOften_AsksToWaitOrPhone()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        string? refused = null;
        for (int count = 0; count < 61 && refused is null; count++)
        {
            using HttpResponseMessage answer = await SendJobAsync(client, "J7", token, "Postcode=ZZ1 1AB");
            Assert.True(count >= 30 || answer.IsSuccessStatusCode, $"Form {count + 1} was refused.");
            refused = answer.StatusCode == HttpStatusCode.TooManyRequests ? await ReadMainAsync(answer) : null;
        }

        Assert.NotNull(refused);
        Assert.Contains("Wait a minute and try again, or call 07700 900000.", refused, StringComparison.Ordinal);
        Assert.DoesNotContain("£", refused, StringComparison.Ordinal);
    }

    // Stored settings: version 1 holds the starting values from Domain.
    [Fact]
    public async Task StoredPriceList_Version1_IsTheStartingPriceList()
    {
        PriceList stored = await new StoredPriceLists(_database).CurrentAsync(TestContext.Current.CancellationToken);

        Assert.Equal(PriceList.Starting.Rules, stored.Rules);
        Assert.Equal(PriceList.Starting.Jobs.Count, stored.Jobs.Count);
        foreach ((PricedJob expected, PricedJob actual) in PriceList.Starting.Jobs.Zip(stored.Jobs))
        {
            Assert.True(expected.Asks.SetEquals(actual.Asks), expected.Code);
            Assert.Equal(expected, actual with { Asks = expected.Asks });
        }

        Assert.False(await _database.BusinessSettings.Select(settings => settings.VatRegistered).SingleAsync(TestContext.Current.CancellationToken));
    }

    // Stored settings: a new version of the price list, with new prices and a smaller service area, needs no new release.
    [Fact]
    public async Task StoredPriceList_NewVersion_IsUsedAtOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        PriceList changed = PriceList.Starting with
        {
            Rules = PriceList.Starting.Rules with { ServiceAreaLimit = TimeSpan.FromMinutes(15) },
            Jobs = [.. PriceList.Starting.Jobs.Select(job => job.Code == "J7"
                ? job with { FirstUnit = new PriceRange(Money.FromPounds(70), Money.FromPounds(120)) }
                : job)],
        };
        _database.PriceLists.Add(StoredPriceList.From(2, changed));
        _database.PricedJobs.AddRange(StoredPricedJob.From(2, changed));
        await _database.SaveChangesAsync(cancellationToken);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        using HttpClient client = factory.CreateClient();
        string token = await PassSafetyAsync(client);

        using HttpResponseMessage nearby = await SendJobAsync(client, "J7", token, "Postcode=ZZ1 1AB");
        using HttpResponseMessage further = await SendJobAsync(client, "J7", token, "Postcode=ZZ1 1AD");
        string near = await ReadMainAsync(nearby);
        string far = await ReadMainAsync(further);

        Assert.Contains("<dd>£70 to £120</dd>", near, StringComparison.Ordinal);
        Assert.Contains("further away than we can price online", far, StringComparison.Ordinal);
    }

    // I44.6: in Chrome on a small phone, using only the keyboard. The pages come from the built image.
    [Fact]
    public async Task SafetyAndJobQuestions_InABrowserWithAKeyboard_ReachTheEstimateWithoutScrollingSideways()
    {
        using IPlaywright playwright = await Playwright.CreateAsync();
        await using IBrowser browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
        IPage page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            BaseURL = app.Web.BaseAddress!.ToString(),
            ViewportSize = new ViewportSize { Width = 375, Height = 667 },
        });
        await page.GotoAsync("/quote");

        await page.GetByLabel("None of these apply").PressAsync("Space");
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue" }).PressAsync("Enter");
        await page.GetByLabel("Replace a light fitting the customer supplies").PressAsync("Space");
        await AssertNoSidewaysScrollingAsync(page);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue" }).PressAsync("Enter");
        await page.GetByLabel("How many lights?").PressSequentiallyAsync("1");
        await ChooseNoAsync(page, "Is the work in a room with a bath or shower?");
        await ChooseNoAsync(page, "Is the ceiling over 3 metres high?");
        await page.GetByLabel("What is the postcode where the work is?").PressSequentiallyAsync("ZZ1 1AB");
        await AssertNoSidewaysScrollingAsync(page);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Get an estimate" }).PressAsync("Enter");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = "Your estimate" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("£60 to £90");
        await AssertNoSidewaysScrollingAsync(page);
    }

    private static async Task ChooseNoAsync(IPage page, string question) =>
        await page.GetByRole(AriaRole.Group, new PageGetByRoleOptions { Name = question })
            .GetByLabel("No", new LocatorGetByLabelOptions { Exact = true }).PressAsync("Space");

    private static async Task AssertNoSidewaysScrollingAsync(IPage page) =>
        Assert.Equal(375, await page.EvaluateAsync<int>("document.documentElement.scrollWidth"));

    /// <summary>No price, and an enquiry form sent to the enquiry page with the job, reason and postcode filled in.</summary>
    private static void AssertEnquiryFormOpened(string main, string job, string reason, string postcode)
    {
        Assert.Contains("<h1>We cannot give a price online</h1>", main, StringComparison.Ordinal);
        Assert.Contains("<form method=\"post\" action=\"/enquiry\">", main, StringComparison.Ordinal);
        Assert.Contains("name=\"_handler\" value=\"enquiry\"", main, StringComparison.Ordinal);
        Assert.Contains($"name=\"Postcode\" autocomplete=\"postal-code\" size=\"8\" value=\"{postcode}\"", main, StringComparison.Ordinal);
        Assert.Contains("name=\"Name\"", main, StringComparison.Ordinal);
        Assert.Contains("name=\"Email\"", main, StringComparison.Ordinal);
        Assert.Contains("name=\"Message\"", main, StringComparison.Ordinal);
        Assert.Equal(job, HiddenFields(main)["QuoteJob"]);
        Assert.Equal(reason, HiddenFields(main)["QuoteReason"]);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
        Assert.DoesNotContain("£", main, StringComparison.Ordinal);
        Assert.DoesNotContain(FinalPrice, main, StringComparison.Ordinal);
    }

    /// <summary>The answers the enquiry form carries over from the quote.</summary>
    private static Dictionary<string, string> HiddenFields(string main) =>
        HiddenField().Matches(main).ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

    /// <summary>Sends the enquiry form with the carried answers. An empty marker leaves out the message, so the form is refused.</summary>
    private static Task<HttpResponseMessage> SendEnquiryAsync(HttpClient client, string token, Dictionary<string, string> carried, string marker, string postcode)
    {
        string details = $"Name=Testname Example&Email=quote-{marker}@example.com&Postcode={postcode}&Message={(marker.Length > 0 ? $"Ref {marker}" : "")}";
        string answers = string.Join('&', carried.Select(field => $"{field.Key}={field.Value}").Append(details));
        return SendAsync(client, "/enquiry", token, "enquiry", answers);
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(
            host => host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString()));

    private async Task SetVatRegisteredAsync(bool registered) =>
        await _database.BusinessSettings.ExecuteUpdateAsync(
            settings => settings.SetProperty(row => row.VatRegistered, registered), TestContext.Current.CancellationToken);

    /// <summary>Answers "none apply" and returns the form token.</summary>
    private static async Task<string> PassSafetyAsync(HttpClient client)
    {
        string token = await GetTokenAsync(client, "/quote");
        using HttpResponseMessage answer = await SendAsync(client, "/quote", token, "safety", "NoneApply=true");
        Assert.Equal(JobStep, answer.RequestMessage!.RequestUri!.PathAndQuery);
        return token;
    }

    private static async Task<string> GetTokenAsync(HttpClient client, string address)
    {
        string page = await client.GetStringAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);
        return TokenField().Match(page).Groups[1].Value;
    }

    private static Task<HttpResponseMessage> SendJobAsync(HttpClient client, string job, string token, string answers) =>
        SendAsync(client, $"{JobStep}&job={job}", token, "job", answers);

    /// <summary>Sends a form. The answers are written like "Units=3&amp;Postcode=ZZ1 1AB".</summary>
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string address, string token, string form, string answers)
    {
        IEnumerable<KeyValuePair<string, string>> fields = answers.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(answer => answer.Split('=', 2))
            .Select(parts => KeyValuePair.Create(parts[0], parts[1]))
            .Append(KeyValuePair.Create("_handler", form))
            .Append(KeyValuePair.Create("__RequestVerificationToken", token));
        using FormUrlEncodedContent content = new(fields);
        return await client.PostAsync(new Uri(address, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static async Task<string> ReadPageAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = await ReadPageAsync(response);
        int main = page.IndexOf("<main>", StringComparison.Ordinal);
        Assert.True(main >= 0, page);
        return page[main..];
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenField();

    [GeneratedRegex("<input type=\"hidden\" name=\"(Quote[A-Za-z]+)\" value=\"([^\"]*)\"")]
    private static partial Regex HiddenField();
}
