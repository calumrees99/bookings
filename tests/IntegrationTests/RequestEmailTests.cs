using System.Diagnostics;
using System.Net;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace IntegrationTests;

/// <summary>The emails N12 and N2 about a new booking request, and how waiting messages are sent (story S9).</summary>
public sealed class RequestEmailTests(RunningApp app) : IAsyncLifetime
{
    private const string Q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";
    private const string NotConfirmed = "This visit is not confirmed yet. The electrician will answer by Friday 8 January at 10:00, UK time.";

    // Thursday 7 January 2027, 10:00 in the UK, which is on GMT then. The visit is Monday 11 January at 09:00.
    private static readonly DateTimeOffset Start = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan SendLimit = TimeSpan.FromSeconds(60);

    private readonly AppDbContext _database = app.OpenDatabase("RequestEmailTests");
    private readonly MovableTime _time = new(Start);
    private readonly string _marker = Guid.NewGuid().ToString("N");
    private readonly Mailbox _mailbox = new(app.Mailpit);

    private string CustomerEmail => $"{_marker}@example.com";

    private string ElectricianEmail => $"electrician.{_marker}@example.com";

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        await _database.Database.ExecuteSqlAsync(
            $"IF OBJECT_ID('CK_Test_RefuseMessages') IS NOT NULL ALTER TABLE [Messages] DROP CONSTRAINT [CK_Test_RefuseMessages]", cancellationToken);
        await _database.BookingChanges.ExecuteDeleteAsync(cancellationToken);
        await _database.Messages.ExecuteDeleteAsync(cancellationToken);
        await _database.Bookings.ExecuteDeleteAsync(cancellationToken);
        await _database.Addresses.ExecuteDeleteAsync(cancellationToken);
        await _database.Customers.ExecuteDeleteAsync(cancellationToken);
        await _database.Holds.ExecuteDeleteAsync(cancellationToken);
        await _database.Senders.ExecuteDeleteAsync(cancellationToken);
        await _database.Estimates.ExecuteDeleteAsync(cancellationToken);
        await _database.BlockedTimes.ExecuteDeleteAsync(cancellationToken);
        await _database.BusinessSettings.ExecuteUpdateAsync(update => update.SetProperty(settings => settings.ElectricianEmail, ElectricianEmail), cancellationToken);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // S9.1, S16.7, S9.12. The website checks for waiting messages at its usual pace.
    [Fact]
    public async Task Request_SendsN12AndN2Once_Within60Seconds_WithTheTimeAddressAndJob()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Stopwatch sinceSent = Stopwatch.StartNew();
        string page = await RequestAsync(factory, Details());

        MailboxEmail customer = Assert.Single(await _mailbox.WaitForAsync(CustomerEmail, 1, SendLimit - sinceSent.Elapsed));
        MailboxEmail electrician = Assert.Single(await _mailbox.WaitForAsync(ElectricianEmail, 1, SendLimit - sinceSent.Elapsed));
        await WaitUntilSentAsync(2);

        StoredBooking booking = await _database.Bookings.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        Assert.Contains(NotConfirmed, page, StringComparison.Ordinal);
        foreach (MailboxEmail email in new[] { customer, electrician })
        {
            foreach (string body in new[] { email.Text, WebUtility.HtmlDecode(email.Html) })
            {
                Assert.Contains("Monday 11 January at 09:00, UK time", body, StringComparison.Ordinal);
                Assert.Contains("Replace a light fitting the customer supplies (1 lights)", body, StringComparison.Ordinal);
                Assert.Contains(booking.Reference, body, StringComparison.Ordinal);
                Assert.Contains("£55 to £90", body, StringComparison.Ordinal);
            }

            string[] personal = ["Testname", "Example Road", "Exampletown", "ZZ1", "07700", "900123", _marker];
            Assert.All(personal, detail => Assert.DoesNotContain(detail, email.Subject, StringComparison.OrdinalIgnoreCase));
        }

        Assert.Contains(NotConfirmed, customer.Text, StringComparison.Ordinal);
        Assert.Contains(NotConfirmed, WebUtility.HtmlDecode(customer.Html), StringComparison.Ordinal);
        Assert.Contains("Address:\n  1 Example Road\n  Exampletown\n  ZZ1 1AB\n", electrician.Text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("Name: Testname O'Example-Person", electrician.Text, StringComparison.Ordinal);
        Assert.Contains("Phone: 07700900123", electrician.Text, StringComparison.Ordinal);
        Assert.Contains($"Access notes: Side gate {_marker}", electrician.Text, StringComparison.Ordinal);
        Assert.Contains("Answer by: Friday 8 January at 10:00, UK time", electrician.Text, StringComparison.Ordinal);
        Assert.Equal((1, 1), (await _mailbox.CountAsync(CustomerEmail), await _mailbox.CountAsync(ElectricianEmail)));
    }

    // I96.3
    [Fact]
    public async Task SentMessage_KeepsItsCodeBookingStateAttemptsAndTime_AndNotItsText()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(checkEverySeconds: 1);
        await RequestAsync(factory, Details());

        await WaitUntilSentAsync(2);

        StoredBooking booking = await _database.Bookings.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        List<StoredMessage> messages = await _database.Messages.AsNoTracking().OrderBy(message => message.Code).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([MessageCode.N2, MessageCode.N12], messages.Select(message => message.Code));
        Assert.All(messages, message =>
        {
            Assert.Equal((booking.Id, MessageState.Sent, 1, Start), (message.BookingId, message.State, message.Attempts, message.SentAt));
            Assert.Equal((null, null, null, null), (message.To, message.Subject, message.Text, message.Html));
            Assert.Equal((null, null), (message.ClaimedBy, message.ClaimedUntil));
        });
    }

    // I96.4
    [Fact]
    public async Task AccessNotes_WithHtmlOrScript_AppearInN2AsPlainText()
    {
        const string notes = "<script>alert('x')</script><b>bold</b>";
        await using WebApplicationFactory<Program> factory = CreateFactory(checkEverySeconds: 1);
        await RequestAsync(factory, new Dictionary<string, string>(Details()) { ["AccessNotes"] = notes });

        MailboxEmail electrician = Assert.Single(await _mailbox.WaitForAsync(ElectricianEmail, 1, SendLimit));

        Assert.Contains($"Access notes: {notes}", electrician.Text, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;&lt;b&gt;bold&lt;/b&gt;", electrician.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", electrician.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>", electrician.Html, StringComparison.Ordinal);
    }

    // I96.1
    [Fact]
    public async Task MessageThatCannotBeSaved_SavesNoBookingEither()
    {
        await _database.Database.ExecuteSqlAsync(
            $"ALTER TABLE [Messages] WITH NOCHECK ADD CONSTRAINT [CK_Test_RefuseMessages] CHECK ([Code] = 'None')", TestContext.Current.CancellationToken);
        try
        {
            await using WebApplicationFactory<Program> factory = CreateFactory();
            Customer customer = await HoldAsync(factory);

            using HttpResponseMessage response = await customer.SendAsync(Details());

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal(0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await _database.Customers.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await _database.BookingChanges.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await _database.Messages.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(1, await _database.Holds.CountAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            await _database.Database.ExecuteSqlAsync($"ALTER TABLE [Messages] DROP CONSTRAINT [CK_Test_RefuseMessages]", CancellationToken.None);
        }
    }

    // I96.2
    [Fact]
    public async Task TwoCopiesOfTheWebsite_SendEachOfTenWaitingMessagesExactlyOnce()
    {
        List<string> subjects = await AddWaitingAsync(bookings: 5);
        RecordingSender firstSender = new();
        RecordingSender secondSender = new();

        await using (WebApplicationFactory<Program> first = CreateFactory(checkEverySeconds: 1, sender: firstSender))
        await using (WebApplicationFactory<Program> second = CreateFactory(checkEverySeconds: 1, sender: secondSender))
        {
            _ = (first.Services, second.Services);
            await WaitUntilSentAsync(10);
        }

        Assert.Equal(subjects.Order(), firstSender.Sent.Concat(secondSender.Sent).Select(email => email.Subject).Order());
    }

    // S9.10. The first copy stops part way through a send, and starts again once its claim has run out.
    [Fact]
    public async Task SenderThatRestartsWithMessagesWaiting_SendsEachOnce_AndLosesNone()
    {
        List<string> subjects = await AddWaitingAsync(bookings: 3);
        RecordingSender beforeRestart = new(sendsBeforeStopping: 2);
        RecordingSender afterRestart = new();

        await using (WebApplicationFactory<Program> stopping = CreateFactory(checkEverySeconds: 1, sender: beforeRestart))
        {
            _ = stopping.Services;
            await beforeRestart.Hanging.WaitAsync(SendLimit, TestContext.Current.CancellationToken);
        }

        int sentBeforeRestart = await _database.Messages.CountAsync(message => message.State == MessageState.Sent, TestContext.Current.CancellationToken);
        _time.Now += TimeSpan.FromSeconds(121);
        await using (WebApplicationFactory<Program> restarted = CreateFactory(checkEverySeconds: 1, sender: afterRestart))
        {
            _ = restarted.Services;
            await WaitUntilSentAsync(6);
        }

        Assert.Equal(2, sentBeforeRestart);
        Assert.Equal(subjects.Order(), beforeRestart.Sent.Concat(afterRestart.Sent).Select(email => email.Subject).Order());
    }

    // S5.4: the messages of a request sent again after a lost reply go once. QuoteBookingTests counts the stored set.
    [Fact]
    public async Task Request_SentAgainAfterALostReply_SendsOneSetOfMessages()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory(checkEverySeconds: 1);
        Customer customer = await HoldAsync(factory);
        using HttpResponseMessage first = await customer.SendAsync(Details());
        customer.Browser.Cookies.GetCookies(QuoteBrowser.Site)["quote-booking"]!.Expired = true;
        using HttpResponseMessage again = await customer.SendAsync(Details());

        await WaitUntilSentAsync(2);

        Assert.Equal(1, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, await _database.Messages.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal((1, 1), (await _mailbox.CountAsync(CustomerEmail), await _mailbox.CountAsync(ElectricianEmail)));
    }

    // I96.5. The first copy cannot reach the mail server, and the second sends both messages once the claims run out.
    [Fact]
    public async Task MessagesWithKnownDetails_FailedAndSent_NeverAppearInTheLogs()
    {
        using LogRecorder logs = new();
        await using (WebApplicationFactory<Program> unreachable = CreateFactory(checkEverySeconds: 1, smtpAddress: "127.0.0.1:1", logs: logs))
        {
            await RequestAsync(unreachable, Details());
            await WaitUntilAsync(async () => await _database.Messages.CountAsync(message => message.Attempts > 0, TestContext.Current.CancellationToken) == 2);
        }

        _time.Now += TimeSpan.FromSeconds(121);
        await using (WebApplicationFactory<Program> reachable = CreateFactory(checkEverySeconds: 1, logs: logs))
        {
            _ = reachable.Services;
            await _mailbox.WaitForAsync(CustomerEmail, 1, SendLimit);
            await _mailbox.WaitForAsync(ElectricianEmail, 1, SendLimit);
            await WaitUntilSentAsync(2);
        }

        StoredBooking booking = await _database.Bookings.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        string[] known =
            [.. Details().Values.Where(value => value is not "" and not "true"), booking.Phone, booking.Reference, "Testname", "Example Road", "Exampletown", "ZZ1 1AB", _marker, "900123", "Side gate"];
        Assert.Contains(logs.Lines, line => line.Contains("not sent, because of", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("sent, and marked as sent: True", StringComparison.Ordinal));
        Assert.All(known, detail => Assert.DoesNotContain(logs.Lines, line => line.Contains(detail, StringComparison.OrdinalIgnoreCase)));
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        waiting.CancelAfter(SendLimit);
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(250));
        while (!await condition())
        {
            await timer.WaitForNextTickAsync(waiting.Token);
        }
    }

    private static string Form(Dictionary<string, string> details) => string.Join('&', details.Select(detail => $"{detail.Key}={detail.Value}"));

    private static async Task<Customer> HoldAsync(WebApplicationFactory<Program> factory)
    {
        QuoteBrowser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
        using HttpResponseMessage held = await browser.SendAsync("/quote?step=time", token, "hold", "Start=2027-01-11T09:00Z");
        Assert.Equal("/quote?step=details", held.RequestMessage!.RequestUri!.PathAndQuery);
        return new Customer(browser, token);
    }

    /// <summary>Sends a request, and returns the page that says it was sent.</summary>
    private static async Task<string> RequestAsync(WebApplicationFactory<Program> factory, Dictionary<string, string> details)
    {
        Customer customer = await HoldAsync(factory);
        using HttpResponseMessage sent = await customer.SendAsync(details);
        Assert.Equal("/quote?step=sent", sent.RequestMessage!.RequestUri!.PathAndQuery);
        return WebUtility.HtmlDecode(await sent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private Task WaitUntilSentAsync(int count) =>
        WaitUntilAsync(async () => await _database.Messages.CountAsync(message => message.State == MessageState.Sent, TestContext.Current.CancellationToken) == count);

    /// <summary>Invented details. The email and access notes hold the marker that finds them in the mailbox and the logs.</summary>
    private Dictionary<string, string> Details() => new()
    {
        ["Name"] = "Testname O'Example-Person",
        ["Email"] = CustomerEmail,
        ["Phone"] = "07700 900123",
        ["Line1"] = "1 Example Road",
        ["Line2"] = "",
        ["Town"] = "Exampletown",
        ["AccessNotes"] = $"Side gate {_marker}",
        ["EarlyStart"] = "true",
    };

    /// <summary>Saves this many invented bookings straight to the database, each with N2 and N12 waiting, and returns their subjects.</summary>
    private async Task<List<string>> AddWaitingAsync(int bookings)
    {
        List<string> subjects = [];
        for (int index = 0; index < bookings; index++)
        {
            StoredBooking booking = AddBooking(index);
            foreach (MessageCode code in new[] { MessageCode.N2, MessageCode.N12 })
            {
                Email email = new(EmailAddress.FromText($"{code}.{index}.{_marker}@example.com")!, $"Test {code} {booking.Reference}", "Text", "<p>HTML</p>");
                _database.Messages.Add(StoredMessage.Waiting(code, booking.Id, email, Start));
                subjects.Add(email.Subject);
            }
        }

        await _database.SaveChangesAsync(TestContext.Current.CancellationToken);
        _database.ChangeTracker.Clear();
        return subjects;
    }

    private StoredBooking AddBooking(int index)
    {
        StoredEstimate estimate = new()
        {
            Id = Guid.NewGuid(),
            JobCode = "J1",
            JobDescription = "Test job",
            Units = 1,
            InBathOrShowerRoom = false,
            CeilingOver3Metres = false,
            PropertyAge = PropertyAge.NotKnown,
            Postcode = "ZZ1 1AB",
            LowPence = 5500,
            HighPence = 9000,
            VisitMinutes = 60,
            VatIncluded = false,
            PriceListVersion = 1,
            MadeAt = Start,
        };
        StoredCustomer customer = new()
        {
            Id = Guid.NewGuid(),
            Name = "Testname Waiting",
            Email = $"{index}.{_marker}@example.com",
            EmailKey = $"{index}.{_marker}@example.com",
            Phone = "07700900123",
            CreatedAt = Start,
        };
        StoredAddress address = new() { Id = Guid.NewGuid(), CustomerId = customer.Id, Line1 = "1 Example Road", Town = "Exampletown", Postcode = "ZZ1 1AB" };
        StoredBooking booking = new()
        {
            Id = Guid.NewGuid(),
            Reference = BookingReference.New(),
            State = BookingState.Requested,
            EstimateId = estimate.Id,
            CustomerId = customer.Id,
            AddressId = address.Id,
            StartsAt = Start.AddDays(7 + index),
            EndsAt = Start.AddDays(7 + index).AddHours(1),
            Name = customer.Name,
            Phone = customer.Phone,
            RequestedAt = Start,
            AnswerBy = AnswerDeadline.For(Start),
        };
        _database.AddRange(estimate, customer, address, booking);
        return booking;
    }

    /// <summary>
    /// A copy of the website on this database. It sends through the test mailbox unless <paramref name="sender"/> is
    /// given, and checks for waiting messages every <paramref name="checkEverySeconds"/>, or at its usual pace.
    /// </summary>
    private WebApplicationFactory<Program> CreateFactory(
        int? checkEverySeconds = null, RecordingSender? sender = null, string? smtpAddress = null, LogRecorder? logs = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            string[] smtp = (smtpAddress ?? app.SmtpAddress).Split(':');
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.UseSetting("Holds:PerHour", "1000");
            host.UseSetting("BookingLimits:PerEmail", "1000");
            host.UseSetting("BookingLimits:PerInternetAddress", "1000");
            host.UseSetting("Email:SmtpHost", smtp[0]);
            host.UseSetting("Email:SmtpPort", smtp[1]);
            host.UseSetting("Email:RequireTls", "false");
            if (checkEverySeconds is { } seconds)
            {
                host.UseSetting("Email:CheckEverySeconds", $"{seconds}");
            }

            host.ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(_time);
                if (sender is not null)
                {
                    services.AddSingleton<IEmailSender>(sender);
                }

                if (logs is not null)
                {
                    services.AddLogging(logging => logging.AddProvider(logs));
                }
            });
        });

    /// <summary>A browser with a saved estimate and a held time, and its form token.</summary>
    private sealed record Customer(QuoteBrowser Browser, string Token)
    {
        public Task<HttpResponseMessage> SendAsync(Dictionary<string, string> details) => Browser.SendAsync("/quote?step=details", Token, "request", Form(details));
    }
}
