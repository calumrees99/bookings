using System.Net;
using System.Text.RegularExpressions;
using Domain;
using Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace IntegrationTests;

/// <summary>Sending a booking request for a held time, in a database of its own (story S5).</summary>
public sealed partial class QuoteBookingTests(RunningApp app) : IAsyncLifetime
{
    private const string TimeStep = "/quote?step=time";
    private const string DetailsStep = "/quote?step=details";
    private const string SentStep = "/quote?step=sent";
    private const string Q1 = "Units=1&Bathroom=no&HighCeiling=no&Postcode=ZZ1 1AB";
    private const string Sent = "<h1>Your request has been sent</h1>";
    private const string NoRequest = "<h1>No request found</h1>";
    private const string SendButton = "<button type=\"submit\">Send request</button>";
    private const string HoldEnded = "The hold on your time has ended";
    private const string TimeGone = "That time is no longer free";
    private const string PhoneLink = "<a href=\"tel:07700900000\">Call 07700 900000</a>";
    private const string EarlyStartBox = "<input type=\"checkbox\" name=\"EarlyStart\" value=\"true\"";
    private const string EarlyStartRefused = "Starting early: your visit is within your 14 days to cancel, so your request was not sent.";

    // Monday 11 January 2027 is the first day with free times. The UK is on GMT then, so UK and UTC times are the same.
    private const string Monday9 = "2027-01-11T09:00Z";
    private const string Monday11 = "2027-01-11T11:00Z";
    private const string Monday14 = "2027-01-11T14:00Z";

    // Thursday 7 January 2027, 10:00:00 in the UK, 4 days before Monday 11 January.
    private static readonly DateTimeOffset Start = new(2027, 1, 7, 10, 0, 0, TimeSpan.Zero);

    private readonly AppDbContext _database = app.OpenDatabase("QuoteBookingTests");
    private readonly MovableTime _time = new(Start);
    private readonly string _marker = Guid.NewGuid().ToString("N");

    public static TheoryData<string> DangerSigns => [.. SafetyCheck.DangerSigns];

    public static TheoryData<string, string, bool> FieldsAtAndPastTheirLimits => new()
    {
        { "Name", new string('a', 100), true },
        { "Name", new string('a', 101), false },
        { "Name", "", false },
        { "Email", "not an email", false },
        { "Email", "", false },
        { "Phone", "01632 96000", true },
        { "Phone", "01632 9600", false },
        { "Phone", "", false },
        { "Line1", new string('l', 100), true },
        { "Line1", new string('l', 101), false },
        { "Line1", "", false },
        { "Line2", "", true },
        { "Line2", new string('l', 101), false },
        { "Town", new string('t', 100), true },
        { "Town", new string('t', 101), false },
        { "Town", "", false },
        { "AccessNotes", new string('n', 1000), true },
        { "AccessNotes", new string('n', 1001), false },
        { "AccessNotes", "", true },
    };

    public async ValueTask InitializeAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.Database.MigrateAsync(cancellationToken);
        await ExampleData.AddPostcodesAsync(_database, cancellationToken);
        await DeleteBookingsAsync();
        await _database.Holds.ExecuteDeleteAsync(cancellationToken);
        await _database.Senders.ExecuteDeleteAsync(cancellationToken);
        await _database.Estimates.ExecuteDeleteAsync(cancellationToken);
        await _database.BlockedTimes.ExecuteDeleteAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    // S5.1. No email is promised, because emails are not built yet.
    [Fact]
    public async Task ValidDetails_WithALiveHold_MakeOneRequestedBooking_AndShowItsReference()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        StoredEstimate estimate = await _database.Estimates.SingleAsync(TestContext.Current.CancellationToken);
        Dictionary<string, string> details = Details();

        using HttpResponseMessage response = await customer.SendAsync(details);
        string main = await ReadMainAsync(response);

        StoredBooking booking = await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken);
        StoredAddress address = await _database.Addresses.SingleAsync(TestContext.Current.CancellationToken);
        StoredCustomer stored = await _database.Customers.SingleAsync(TestContext.Current.CancellationToken);
        StoredBookingChange change = await _database.BookingChanges.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(SentStep, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Contains(Sent, main, StringComparison.Ordinal);
        Assert.Contains($"<dd>{booking.Reference}</dd>", main, StringComparison.Ordinal);
        Assert.Matches(Reference(), booking.Reference);
        Assert.Contains("<dd>Monday 11 January at 09:00, UK time</dd>", main, StringComparison.Ordinal);
        Assert.Contains("This visit is not confirmed yet. The electrician will answer by Friday 8 January at 10:00, UK time.", main, StringComparison.Ordinal);
        Assert.DoesNotContain("email", main[..main.IndexOf("</main>", StringComparison.Ordinal)], StringComparison.OrdinalIgnoreCase);
        Assert.Equal(BookingState.Requested, booking.State);
        Assert.Equal(estimate.Id, booking.EstimateId);
        Assert.Equal(Utc(Monday9), booking.StartsAt);
        Assert.Equal(Utc(Monday9).AddHours(1), booking.EndsAt);
        Assert.Equal(Start, booking.RequestedAt);
        Assert.Equal(Start.AddHours(24), booking.AnswerBy);
        Assert.Equal(TimeSpan.Zero, booking.AnswerBy.Offset);
        Assert.Equal("Testname O'Example-Person", booking.Name);
        Assert.Equal("07700900123", booking.Phone);
        Assert.Equal($"Side gate {_marker}", booking.AccessNotes);
        Assert.Equal((stored.Id, address.Id), (booking.CustomerId, booking.AddressId));
        Assert.Equal(("1 Example Road", null, "Exampletown", "ZZ1 1AB", stored.Id), (address.Line1, address.Line2, address.Town, address.Postcode, address.CustomerId));
        Assert.Equal(("Testname O'Example-Person", $"{_marker}@example.com", $"{_marker}@example.com", "07700900123"), (stored.Name, stored.Email, stored.EmailKey, stored.Phone));
        Assert.Equal((booking.Id, "Requested", "Customer", Start), (change.BookingId, change.Change, change.ChangedBy, change.ChangedAt));
        Assert.Equal(0, await _database.Holds.CountAsync(TestContext.Current.CancellationToken));
    }

    // S5.3. Two copies of the website share the customers, so a lock in the memory of one copy could not pass.
    [Fact]
    public async Task ClashingHolds_ForcedAndSentTogether_LeaveExactlyOneBooking()
    {
        await using WebApplicationFactory<Program> first = CreateFactory();
        await using WebApplicationFactory<Program> second = CreateFactory();
        for (int round = 0; round < 10; round++)
        {
            Customer[] customers = [await HoldAsync(first, Monday9), await HoldAsync(second, Monday11)];
            await _database.Holds.ExecuteUpdateAsync(
                update => update.SetProperty(hold => hold.StartsAt, Utc(Monday9)).SetProperty(hold => hold.EndsAt, Utc(Monday9).AddHours(1)),
                TestContext.Current.CancellationToken);

            HttpResponseMessage[] responses = await Task.WhenAll(customers.Select(customer => customer.SendAsync(Details())));

            Assert.Equal(1, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
            Assert.Single(responses, response => response.RequestMessage!.RequestUri!.PathAndQuery == SentStep);
            HttpResponseMessage lost = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            Assert.Contains(TimeGone, await ReadMainAsync(lost), StringComparison.Ordinal);
            Array.ForEach(responses, response => response.Dispose());
            await DeleteBookingsAsync();
            await _database.Holds.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }
    }

    // S5.4
    [Fact]
    public async Task Request_SentTwiceTogetherAndAgainAfterALostReply_MakesOneBooking()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);

        HttpResponseMessage[] together = await Task.WhenAll(customer.SendAsync(Details()), customer.SendAsync(Details()));
        string reference = (await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken)).Reference;
        using HttpResponseMessage again = await customer.SendAsync(Details());
        customer.Browser.Cookies.GetCookies(QuoteBrowser.Site)["quote-booking"]!.Expired = true;
        string afterLostReply = await customer.ReadAsync(SentStep);
        using HttpResponseMessage retried = await customer.SendAsync(Details());

        foreach (HttpResponseMessage response in together.Append(again).Append(retried))
        {
            Assert.Equal(SentStep, response.RequestMessage!.RequestUri!.PathAndQuery);
            Assert.Contains($"<dd>{reference}</dd>", await ReadMainAsync(response), StringComparison.Ordinal);
        }

        Assert.Contains(NoRequest, afterLostReply, StringComparison.Ordinal);
        Assert.Equal(1, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await _database.BookingChanges.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await _database.Customers.CountAsync(TestContext.Current.CancellationToken));
        List<MessageCode> messages = await _database.Messages.Select(message => message.Code).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([MessageCode.N2, MessageCode.N12], messages.Order());
        Array.ForEach(together, response => response.Dispose());
    }

    // S5.5
    [Theory]
    [InlineData(599, true)]
    [InlineData(600, false)]
    public async Task Request_UntilExactly10MinutesAfterTheHold_IsBooked_ThenKeepsTheDetailsAndShowsFreshTimes(int secondsLater, bool booked)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        Dictionary<string, string> details = Details();

        _time.Now += TimeSpan.FromSeconds(secondsLater);
        using HttpResponseMessage response = await customer.SendAsync(details);
        string main = await ReadMainAsync(response);

        Assert.Equal(booked ? 1 : 0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(booked, main.Contains(Sent, StringComparison.Ordinal));
        if (!booked)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains(HoldEnded, main, StringComparison.Ordinal);
            Assert.Contains("09:00", StartsOn(main, "Monday 11 January"));
            Assert.DoesNotContain(SendButton, main, StringComparison.Ordinal);
            AssertKept(main, details);
        }
    }

    // S5.5: after the hold ends, choosing a fresh time holds it with every answer kept, ready to send.
    [Fact]
    public async Task AfterTheHoldEnds_ChoosingAFreshTime_KeepsTheDetails_AndThenBooks()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        Dictionary<string, string> details = Details();
        _time.Now += HoldExpiry.Lifetime;
        using HttpResponseMessage ended = await customer.SendAsync(details);

        Dictionary<string, string> chosen = new(details) { ["Start"] = Monday11 };
        using HttpResponseMessage held = await customer.SendAsync(chosen);
        string main = await ReadMainAsync(held);
        using HttpResponseMessage sent = await customer.SendAsync(details);

        Assert.Equal(HttpStatusCode.OK, held.StatusCode);
        Assert.Contains("<h1>Your time is held</h1>", main, StringComparison.Ordinal);
        Assert.Contains("<dd>Monday 11 January at 11:00, UK time</dd>", main, StringComparison.Ordinal);
        Assert.Contains(SendButton, main, StringComparison.Ordinal);
        AssertKept(main, details);
        Assert.Contains(Sent, await ReadMainAsync(sent), StringComparison.Ordinal);
        Assert.Equal(Utc(Monday11), (await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken)).StartsAt);
    }

    // S5.8
    [Theory]
    [MemberData(nameof(FieldsAtAndPastTheirLimits))]
    public async Task Field_AtAndJustPastItsLimit_IsBookedOrNamedWithNothingLost(string field, string value, bool allowed)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        Dictionary<string, string> details = Details();
        details[field] = value;

        using HttpResponseMessage response = await customer.SendAsync(details);
        string main = await ReadMainAsync(response);

        Assert.Equal(allowed ? 1 : 0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(allowed, main.Contains(Sent, StringComparison.Ordinal));
        if (!allowed)
        {
            string problems = main[main.IndexOf("role=\"alert\"", StringComparison.Ordinal)..main.IndexOf("<form", StringComparison.Ordinal)];
            Assert.Equal(1, ProblemItem().Count(problems));
            Assert.Contains($"<li><strong>{Label(field)}:", problems, StringComparison.Ordinal);
            Assert.Contains(SendButton, main, StringComparison.Ordinal);
            AssertKept(main, details);
        }
    }

    // S5.10
    [Fact]
    public async Task DiaryChangedAfterTheHold_SoTheTimeBreaksARule_IsRefusedWithFreshTimes()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        _database.BlockedTimes.Add(new BlockedTime { StartsAt = Utc(Monday9), EndsAt = Utc(Monday9).AddMinutes(30) });
        await _database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Dictionary<string, string> details = Details();

        using HttpResponseMessage response = await customer.SendAsync(details);
        string main = await ReadMainAsync(response);
        List<string> monday = StartsOn(main, "Monday 11 January");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(TimeGone, main, StringComparison.Ordinal);
        Assert.DoesNotContain("09:00", monday);
        Assert.Contains("11:00", monday);
        AssertKept(main, details);
        Assert.Equal(0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
    }

    // S3.7
    [Fact]
    public async Task PriceAndTimeSentByTheBrowser_AreIgnored()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        StoredEstimate estimate = await _database.Estimates.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        Dictionary<string, string> forged = new(Details())
        {
            ["LowPence"] = "1",
            ["HighPence"] = "1",
            ["Price"] = "1",
            ["EstimateId"] = Guid.NewGuid().ToString(),
            ["StartsAt"] = Monday14,
            ["VisitMinutes"] = "5",
        };

        using HttpResponseMessage response = await customer.SendAsync(forged);

        StoredBooking booking = await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken);
        StoredEstimate after = await _database.Estimates.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(SentStep, response.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Equal(estimate.Id, booking.EstimateId);
        Assert.Equal((estimate.LowPence, estimate.HighPence, estimate.VisitMinutes), (after.LowPence, after.HighPence, after.VisitMinutes));
        Assert.Equal((Utc(Monday9), Utc(Monday9).AddHours(1)), (booking.StartsAt, booking.EndsAt));
    }

    // S3.8
    [Fact]
    public async Task EstimateOlderThan24Hours_AsksToRecalculate_AndBooksNothing()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await GetEstimateAsync(factory);
        _time.Now += EstimateExpiry.Lifetime - TimeSpan.FromMinutes(5);
        using HttpResponseMessage held = await customer.HoldAsync(Monday9);
        Assert.Equal(DetailsStep, held.RequestMessage!.RequestUri!.PathAndQuery);

        _time.Now += TimeSpan.FromMinutes(6);
        using HttpResponseMessage response = await customer.SendAsync(Details());
        string main = await ReadMainAsync(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("<h1>Your estimate is out of date</h1>", main, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/quote?step=job\">Answer the questions about the job again</a>", main, StringComparison.Ordinal);
        Assert.Equal(0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
    }

    // S12.3
    [Fact]
    public async Task RepeatEmail_RevealsNothingThatANewEmailWouldNot()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer first = await HoldAsync(factory, Monday9);
        using HttpResponseMessage firstSent = await first.SendAsync(Details());
        Customer newEmail = await HoldAsync(factory, Monday11);
        Customer repeatEmail = await HoldAsync(factory, Monday14);
        Dictionary<string, string> fresh = new(Details()) { ["Email"] = $"new-{_marker}@example.com", ["Name"] = "Testname Another" };
        Dictionary<string, string> repeat = new(Details()) { ["Email"] = $"{_marker.ToUpperInvariant()}@Example.com", ["Name"] = "Testname Another" };

        using HttpResponseMessage freshSent = await newEmail.SendAsync(fresh);
        using HttpResponseMessage repeatSent = await repeatEmail.SendAsync(repeat);

        Assert.Equal(freshSent.StatusCode, repeatSent.StatusCode);
        Assert.Equal(SentStep, repeatSent.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Equal(Comparable(await ReadMainAsync(freshSent), "11:00"), Comparable(await ReadMainAsync(repeatSent), "14:00"));
        Assert.DoesNotContain("O'Example", await ReadMainAsync(repeatSent), StringComparison.Ordinal);
    }

    // I51.1
    [Theory]
    [MemberData(nameof(DangerSigns))]
    public async Task RequestSentDirectly_AfterADangerSign_IsRefusedAndSavesNothing(string sign)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        using HttpResponseMessage danger = await customer.Browser.SendAsync("/quote", customer.Token, "safety", $"Signs={sign}");

        using HttpResponseMessage response = await customer.SendAsync(Details());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await _database.Customers.CountAsync(TestContext.Current.CancellationToken));
    }

    // I51.2
    [Fact]
    public async Task RequestedBooking_IsNotOfferedOrHeldByOthers_UntilExactly24HoursLater()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer booker = await HoldAsync(factory, Monday9);
        using HttpResponseMessage sent = await booker.SendAsync(Details());
        Customer other = await GetEstimateAsync(factory);

        List<string> offered = StartsOn(await other.ReadAsync(TimeStep), "Monday 11 January");
        using HttpResponseMessage clash = await other.HoldAsync(Monday9);
        _time.Now = Start + AnswerDeadline.Lifetime - TimeSpan.FromSeconds(1);
        Customer later = await GetEstimateAsync(factory);
        using HttpResponseMessage lastSecond = await later.HoldAsync(Monday9);
        _time.Now = Start + AnswerDeadline.Lifetime;
        List<string> offeredAfter = StartsOn(await later.ReadAsync(TimeStep), "Monday 11 January");
        using HttpResponseMessage atDeadline = await later.HoldAsync(Monday9);

        Assert.Contains(Sent, await ReadMainAsync(sent), StringComparison.Ordinal);
        Assert.DoesNotContain("08:30", offered);
        Assert.DoesNotContain("09:00", offered);
        Assert.DoesNotContain("09:30", offered);
        Assert.Contains("11:00", offered);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, lastSecond.StatusCode);
        Assert.Contains("09:00", offeredAfter);
        Assert.Equal(DetailsStep, atDeadline.RequestMessage!.RequestUri!.PathAndQuery);
    }

    // I51.3
    [Fact]
    public async Task SameEmailInOtherCapitals_JoinsOneCustomer_WhoseNameAndPhoneStay()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer first = await HoldAsync(factory, Monday9);
        using HttpResponseMessage firstSent = await first.SendAsync(Details());
        Customer second = await HoldAsync(factory, Monday14);
        Dictionary<string, string> changed = new(Details())
        {
            ["Email"] = $"  {_marker.ToUpperInvariant()}@EXAMPLE.COM ",
            ["Name"] = "Testname Second",
            ["Phone"] = "07700 900456",
        };

        using HttpResponseMessage secondSent = await second.SendAsync(changed);

        StoredCustomer stored = await _database.Customers.SingleAsync(TestContext.Current.CancellationToken);
        List<StoredBooking> bookings = await _database.Bookings.OrderBy(booking => booking.StartsAt).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("Testname O'Example-Person", "07700900123", $"{_marker}@example.com"), (stored.Name, stored.Phone, stored.Email));
        Assert.Equal(2, bookings.Count);
        Assert.All(bookings, booking => Assert.Equal(stored.Id, booking.CustomerId));
        Assert.Equal(("Testname O'Example-Person", "07700900123"), (bookings[0].Name, bookings[0].Phone));
        Assert.Equal(("Testname Second", "07700900456"), (bookings[1].Name, bookings[1].Phone));
    }

    // I51.4
    [Fact]
    public async Task SentStep_InAnotherBrowserOrWithTheReferenceInTheAddress_ShowsNoBooking()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer sender = await HoldAsync(factory, Monday9);
        using HttpResponseMessage sent = await sender.SendAsync(Details());
        StoredBooking booking = await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken);
        Customer other = await GetEstimateAsync(factory);
        QuoteBrowser stranger = new(factory);

        string[] seen =
        [
            await other.ReadAsync(SentStep),
            await other.ReadAsync($"{SentStep}&reference={booking.Reference}"),
            await other.ReadAsync($"{SentStep}&id={booking.Id}"),
            await other.ReadAsync($"/quote?reference={booking.Reference}"),
            await ReadAsync(stranger, $"{SentStep}&reference={booking.Reference}"),
        ];

        Assert.Contains(booking.Reference, await ReadMainAsync(sent), StringComparison.Ordinal);
        Assert.All(seen, main => Assert.DoesNotContain(booking.Reference, main, StringComparison.Ordinal));
        Assert.All(seen, main => Assert.DoesNotContain("Monday 11 January", main, StringComparison.Ordinal));
        Assert.Contains(NoRequest, seen[1], StringComparison.Ordinal);
    }

    // I51.5
    [Fact]
    public async Task DetailsForm_HasWorkingLinksToThePrivacyNoticeAndBookingTerms_AndTheCancellationSentence()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);

        string main = await customer.ReadAsync(DetailsStep);
        string form = main[main.IndexOf("<form", StringComparison.Ordinal)..main.IndexOf("</form>", StringComparison.Ordinal)];

        Assert.Contains("<a href=\"/privacy\">privacy notice</a>", form, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/booking-terms\">booking terms</a>", form, StringComparison.Ordinal);
        Assert.Contains("You can cancel at any time before the visit starts, free of charge.", form, StringComparison.Ordinal);
        Assert.Contains("<h1>Privacy notice</h1>", await customer.ReadAsync("/privacy"), StringComparison.Ordinal);
        Assert.Contains("<h1>Booking terms</h1>", await customer.ReadAsync("/booking-terms"), StringComparison.Ordinal);
    }

    // I51.6
    [Fact]
    public async Task Request_WithKnownDetails_NeverAppearsInTheLogs()
    {
        using LogRecorder logs = new();
        await using WebApplicationFactory<Program> factory = CreateFactory().WithWebHostBuilder(
            host => host.ConfigureServices(services => services.AddLogging(logging => logging.AddProvider(logs))));
        Customer customer = await HoldAsync(factory, Monday9);
        Dictionary<string, string> details = Details();
        Dictionary<string, string> wrong = new(details) { ["Phone"] = "12345" };

        using HttpResponseMessage refused = await customer.SendAsync(wrong);
        using HttpResponseMessage sent = await customer.SendAsync(details);
        string main = await customer.ReadAsync(SentStep);

        StoredBooking booking = await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken);
        string[] known = [.. details.Values.Where(value => value.Length > 0), booking.Phone, booking.Reference, "Testname", "Example Road", "Exampletown", _marker, "900123"];
        Assert.Contains(booking.Reference, main, StringComparison.Ordinal);
        Assert.Contains(logs.Lines, line => line.Contains($"Booking {booking.Id} requested", StringComparison.Ordinal));
        Assert.All(known, detail => Assert.DoesNotContain(logs.Lines, line => line.Contains(detail, StringComparison.OrdinalIgnoreCase)));
    }

    // I51.7
    [Theory]
    [InlineData("")]
    [InlineData("CfDJ8NotARealTokenFromThisWebsite")]
    public async Task Request_WithoutItsToken_IsRefusedAndSavesNothing(string token)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);

        using HttpResponseMessage response = await customer.Browser.SendAsync(DetailsStep, token, "request", Form(Details()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await _database.Customers.CountAsync(TestContext.Current.CancellationToken));
    }

    // S5.7. Sunday 27 December 2026 is 15 days before Monday 11 January, and Saturday 26 December is 16 days before.
    [Theory]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public async Task EarlyStartBox_IsShownUntickedAndRefusesAnUntickedRequest_OnlyFor15DaysOrFewer(int daysBeforeTheVisit, bool needed)
    {
        _time.Now = DaysBeforeMonday(daysBeforeTheVisit);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        Dictionary<string, string> unticked = Details();
        unticked.Remove("EarlyStart");

        string form = await customer.ReadAsync(DetailsStep);
        using HttpResponseMessage response = await customer.SendAsync(unticked);
        string main = await ReadMainAsync(response);

        Assert.Equal(needed, form.Contains(EarlyStartBox, StringComparison.Ordinal));
        Assert.Equal(needed ? 0 : 1, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        if (needed)
        {
            Assert.Contains($"{EarlyStartBox} /> {EarlyStart.Wording}</label>", form, StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(EarlyStartRefused, main, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(Sent, main, StringComparison.Ordinal);
        }
    }

    // I53.1. The tick is a few minutes after the hold, so its time is the time it was sent.
    [Fact]
    public async Task EarlyStartTicked_StoresTheTickItsTimeInUtcAndTheExactWording()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        _time.Now += TimeSpan.FromMinutes(3);

        using HttpResponseMessage response = await customer.SendAsync(Details());

        StoredBooking booking = await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Contains(Sent, await ReadMainAsync(response), StringComparison.Ordinal);
        Assert.Equal(Start.AddMinutes(3), booking.EarlyStartAgreedAt);
        Assert.Equal(TimeSpan.Zero, booking.EarlyStartAgreedAt!.Value.Offset);
        Assert.Equal(EarlyStart.Wording, booking.EarlyStartWording);
    }

    // I53.2. The box is left out, or sent as not ticked, by a form made without the page.
    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public async Task EarlyStartNeeded_SentDirectlyWithoutIt_BooksNothing_AndKeepsTheHoldAndDetails(string? earlyStart)
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        Dictionary<string, string> details = Details();
        details.Remove("EarlyStart");
        if (earlyStart is not null)
        {
            details["EarlyStart"] = earlyStart;
        }

        using HttpResponseMessage refused = await customer.SendAsync(details);
        string main = await ReadMainAsync(refused);
        int bookingsAfterRefusal = await _database.Bookings.CountAsync(TestContext.Current.CancellationToken);
        int customersAfterRefusal = await _database.Customers.CountAsync(TestContext.Current.CancellationToken);
        using HttpResponseMessage ticked = await customer.SendAsync(Details());

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains(EarlyStartRefused, main, StringComparison.Ordinal);
        Assert.Contains("<h1>Your time is held</h1>", main, StringComparison.Ordinal);
        Assert.Contains(SendButton, main, StringComparison.Ordinal);
        Assert.Contains($"{EarlyStartBox} /> {EarlyStart.Wording}</label>", main, StringComparison.Ordinal);
        AssertKept(main, details);
        Assert.Equal((0, 0), (bookingsAfterRefusal, customersAfterRefusal));
        Assert.Contains(Sent, await ReadMainAsync(ticked), StringComparison.Ordinal);
        Assert.Equal(Utc(Monday9), (await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken)).StartsAt);
    }

    // I53.2. The database step decides by itself too, so a page that forgot to ask could not book without the tick.
    [Fact]
    public async Task EarlyStartNeeded_AndNotTicked_IsRefusedByTheBookingStore_WhichKeepsTheHold()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        await HoldAsync(factory, Monday9);
        StoredEstimate estimate = await _database.Estimates.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        StoredHold hold = await _database.Holds.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        BookingDetails details = new(
            PersonName.FromText("Testname Store")!,
            EmailAddress.FromText($"{_marker}@example.com")!,
            PhoneNumber.FromText("07700 900123")!,
            AddressLine.FromText("1 Example Road")!,
            null,
            AddressLine.FromText("Exampletown")!,
            null,
            EarlyStartTicked: false);
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();

        BookingResult result = await scope.ServiceProvider.GetRequiredService<StoredBookings>()
            .RequestAsync(estimate, hold.Id, details, new BookingSender("192.0.2.1", new RequestLimits(10, 10)), TestContext.Current.CancellationToken);

        Assert.Equal(new BookingResult(BookingOutcome.EarlyStartNeeded, null), result);
        Assert.Equal(0, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(hold.Id, (await _database.Holds.SingleAsync(TestContext.Current.CancellationToken)).Id);
    }

    // I53.4. A browser that sends the box ticked anyway stores no tick.
    [Fact]
    public async Task Visit16DaysAway_SentWithTheBoxTicked_StoresNoEarlyStartTick()
    {
        _time.Now = DaysBeforeMonday(16);
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);

        using HttpResponseMessage response = await customer.SendAsync(Details());

        StoredBooking booking = await _database.Bookings.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Contains(Sent, await ReadMainAsync(response), StringComparison.Ordinal);
        Assert.Equal("true", Details()["EarlyStart"]);
        Assert.Null(booking.EarlyStartAgreedAt);
        Assert.Null(booking.EarlyStartWording);
    }

    // Public forms have rate limits: the 31st request in a minute from one address is refused with the phone number.
    [Fact]
    public async Task Requests_After30InAMinute_AreRefusedWithThePhoneNumber()
    {
        await using WebApplicationFactory<Program> factory = CreateFactory();
        Customer customer = await HoldAsync(factory, Monday9);
        for (int count = 0; count < 30; count++)
        {
            using HttpResponseMessage allowed = await customer.SendAsync(Details());
            Assert.Equal(SentStep, allowed.RequestMessage!.RequestUri!.PathAndQuery);
        }

        using HttpResponseMessage refused = await customer.SendAsync(Details());
        string main = await ReadMainAsync(refused);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("please call us", main, StringComparison.Ordinal);
        Assert.Contains(PhoneLink, main, StringComparison.Ordinal);
        Assert.Equal(1, await _database.Bookings.CountAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>10:00 in the UK, which is on GMT then, this many UK dates before Monday 11 January 2027.</summary>
    private static DateTimeOffset DaysBeforeMonday(int days) => new DateTimeOffset(2027, 1, 11, 10, 0, 0, TimeSpan.Zero).AddDays(-days);

    private static DateTimeOffset Utc(string start) =>
        DateTimeOffset.ParseExact(start, "yyyy-MM-dd'T'HH:mm'Z'", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);

    /// <summary>The sent page with its reference and time taken out, which are the only things that should differ.</summary>
    private static string Comparable(string main, string time) =>
        Reference().Replace(main, "TR-XXXXXX").Replace($"Monday 11 January at {time}", "the time", StringComparison.Ordinal);

    private static string Label(string field) => field switch
    {
        "Name" => "Your name",
        "Email" => "Email address",
        "Phone" => "Phone number",
        "Line1" => "Address line 1",
        "Line2" => "Address line 2 (optional)",
        "Town" => "Town or city",
        _ => "Anything we need to know to get in (optional)",
    };

    /// <summary>Each answer is back in its box, exactly as typed.</summary>
    private static void AssertKept(string main, Dictionary<string, string> details)
    {
        // An empty box has no value to keep.
        foreach ((string field, string value) in details.Where(detail => detail.Key is not "AccessNotes" and not "Start" and not "EarlyStart" && detail.Value.Length > 0))
        {
            Assert.Contains($"name=\"{field}\"", main, StringComparison.Ordinal);
            Assert.Contains($"value=\"{value}\"", main, StringComparison.Ordinal);
        }

        Assert.Contains($">{details["AccessNotes"]}</textarea>", main, StringComparison.Ordinal);
    }

    private static string Form(Dictionary<string, string> details) => string.Join('&', details.Select(detail => $"{detail.Key}={detail.Value}"));

    private static async Task<Customer> GetEstimateAsync(WebApplicationFactory<Program> factory)
    {
        QuoteBrowser browser = new(factory);
        string token = await browser.PassSafetyAsync();
        using HttpResponseMessage made = await browser.SendJobAsync("J1", token, Q1);
        Assert.Contains("<dd>About 1 hour</dd>", await ReadMainAsync(made), StringComparison.Ordinal);
        return new Customer(browser, token);
    }

    private static async Task<Customer> HoldAsync(WebApplicationFactory<Program> factory, string start)
    {
        Customer customer = await GetEstimateAsync(factory);
        using HttpResponseMessage held = await customer.HoldAsync(start);
        Assert.Equal(DetailsStep, held.RequestMessage!.RequestUri!.PathAndQuery);
        return customer;
    }

    /// <summary>The start times listed under a day's heading.</summary>
    private static List<string> StartsOn(string main, string day)
    {
        int heading = main.IndexOf($"<h3>{day}</h3>", StringComparison.Ordinal);
        Assert.True(heading >= 0, $"{day} is not shown.");
        int end = main.IndexOf("</ul>", heading, StringComparison.Ordinal);
        return [.. main[heading..end].Split("</button>").SkipLast(1).Select(item => item[(item.LastIndexOf('>') + 1)..])];
    }

    private static async Task<string> ReadAsync(QuoteBrowser browser, string address)
    {
        using HttpResponseMessage response = await browser.GetAsync(address);
        return await ReadMainAsync(response);
    }

    private static async Task<string> ReadMainAsync(HttpResponseMessage response)
    {
        string page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int main = page.IndexOf("<main>", StringComparison.Ordinal);
        Assert.True(main >= 0, page);
        return page[main..];
    }

    [GeneratedRegex("TR-[234679ACDEFGHJKMNPQRTUVWXY]{6}")]
    private static partial Regex Reference();

    [GeneratedRegex("<li><strong>")]
    private static partial Regex ProblemItem();

    /// <summary>
    /// Valid details, invented for each test. The email and access notes hold the marker that finds them in the logs.
    /// The early-start box is ticked, because Monday 11 January is 4 days after <see cref="Start"/>.
    /// </summary>
    private Dictionary<string, string> Details() => new()
    {
        ["Name"] = "Testname O'Example-Person",
        ["Email"] = $"{_marker}@example.com",
        ["Phone"] = "07700 900123",
        ["Line1"] = "1 Example Road",
        ["Line2"] = "",
        ["Town"] = "Exampletown",
        ["AccessNotes"] = $"Side gate {_marker}",
        ["EarlyStart"] = "true",
    };

    private async Task DeleteBookingsAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await _database.BookingChanges.ExecuteDeleteAsync(cancellationToken);
        await _database.Messages.ExecuteDeleteAsync(cancellationToken);
        await _database.Bookings.ExecuteDeleteAsync(cancellationToken);
        await _database.Addresses.ExecuteDeleteAsync(cancellationToken);
        await _database.Customers.ExecuteDeleteAsync(cancellationToken);
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Bookings", _database.Database.GetConnectionString());
            host.UseSetting("Holds:PerHour", "1000");

            // These tests send many requests from one place. QuoteLimitTests tests the limits.
            host.UseSetting("BookingLimits:PerEmail", "1000");
            host.UseSetting("BookingLimits:PerInternetAddress", "1000");
            host.ConfigureServices(services => services.AddSingleton<TimeProvider>(_time));
        });

    /// <summary>A browser with a saved estimate, and its form token.</summary>
    private sealed record Customer(QuoteBrowser Browser, string Token)
    {
        public Task<HttpResponseMessage> HoldAsync(string start) => Browser.SendAsync(TimeStep, Token, "hold", $"Start={start}");

        public Task<HttpResponseMessage> SendAsync(Dictionary<string, string> details) => Browser.SendAsync(DetailsStep, Token, "request", Form(details));

        public Task<string> ReadAsync(string address) => QuoteBookingTests.ReadAsync(Browser, address);
    }
}
