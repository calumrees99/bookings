using Domain;
using Xunit;

namespace UnitTests;

public sealed class RequestEmailsTests
{
    private const string Script = "<script>alert('x')</script> & <b>bold</b>";

    private static readonly EmailAddress Customer = EmailAddress.FromText("customer@example.com")!;
    private static readonly EmailAddress Electrician = EmailAddress.FromText("electrician@example.com")!;

    // Monday 12 July 2027, 09:00 in the UK, which is an hour ahead of UTC then.
    private static readonly VisitRequest Request = new()
    {
        Reference = "TR-ACDEFG",
        StartsAt = new DateTimeOffset(2027, 7, 12, 8, 0, 0, TimeSpan.Zero),
        AnswerBy = new DateTimeOffset(2027, 7, 9, 9, 0, 0, TimeSpan.Zero),
        Job = "Replace light fittings (3 lights)",
        Low = Money.FromPounds(120),
        High = Money.FromPounds(180),
        VatIncluded = true,
        Name = PersonName.FromText("Testname Example")!,
        Phone = PhoneNumber.FromText("07700 900123")!,
        Address = ["1 Example Road", "Flat 2", "Exampletown", "ZZ1 1AB"],
        AccessNotes = MessageText.FromText("Side gate.\nDog is friendly."),
        BusinessName = "Example Electrical",
        BusinessPhone = "07700 900000",
    };

    public static TheoryData<string> Emails => ["N2", "N12"];

    // S9.1, S16.7
    [Fact]
    public void ForCustomer_SaysWhatWasAskedForInUkTime_AndThatItIsNotConfirmedYet()
    {
        Email email = RequestEmails.ForCustomer(Request, Customer);

        Assert.Equal(Customer, email.To);
        foreach (string body in new[] { email.Text, System.Net.WebUtility.HtmlDecode(email.Html) })
        {
            Assert.Contains("This visit is not confirmed yet. The electrician will answer by Friday 9 July at 10:00, UK time.", body, StringComparison.Ordinal);
            Assert.Contains("TR-ACDEFG", body, StringComparison.Ordinal);
            Assert.Contains("Replace light fittings (3 lights)", body, StringComparison.Ordinal);
            Assert.Contains("Monday 12 July at 09:00, UK time", body, StringComparison.Ordinal);
            Assert.Contains("£120 to £180, including VAT", body, StringComparison.Ordinal);
        }

        Assert.Contains("Time: Monday 12 July at 09:00, UK time\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("not confirmed yet", email.Subject, StringComparison.Ordinal);
    }

    // S9.1
    [Fact]
    public void ForElectrician_HasEverythingNeededToAnswer()
    {
        Email email = RequestEmails.ForElectrician(Request, Electrician);

        Assert.Equal(Electrician, email.To);
        Assert.Contains("Name: Testname Example\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Phone: 07700900123\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Address:\n  1 Example Road\n  Flat 2\n  Exampletown\n  ZZ1 1AB\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Job: Replace light fittings (3 lights)\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Time: Monday 12 July at 09:00, UK time\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Estimate: £120 to £180, including VAT\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Access notes:\n  Side gate.\n  Dog is friendly.\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("Answer by: Friday 9 July at 10:00, UK time\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("<td>1 Example Road<br>Flat 2<br>Exampletown<br>ZZ1 1AB</td>", email.Html, StringComparison.Ordinal);
        Assert.Contains("<td>Side gate.<br>Dog is friendly.</td>", email.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void ForElectrician_WithoutAccessNotes_SaysNone()
    {
        Email email = RequestEmails.ForElectrician(Request with { AccessNotes = null }, Electrician);

        Assert.Contains("Access notes: None\n", email.Text, StringComparison.Ordinal);
    }

    // I96.4
    [Fact]
    public void TypedText_ThatHoldsHtmlOrScript_IsPlainTextInBothVersions()
    {
        VisitRequest typed = Request with
        {
            Name = PersonName.FromText("Testname <b>Bold</b>") ?? Request.Name,
            AccessNotes = MessageText.FromText(Script),
            Address = [Script, "Exampletown", "ZZ1 1AB"],
        };

        Email email = RequestEmails.ForElectrician(typed, Electrician);

        Assert.Contains($"Access notes: {Script}\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt; &amp; &lt;b&gt;bold&lt;/b&gt;", email.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", email.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>", email.Html, StringComparison.Ordinal);
    }

    // S9.12
    [Theory]
    [MemberData(nameof(Emails))]
    public void Subject_HasNoNameAddressOrPhoneNumber(string code)
    {
        Email email = code == "N2" ? RequestEmails.ForElectrician(Request, Electrician) : RequestEmails.ForCustomer(Request, Customer);
        string[] personal = ["Testname", "Example Road", "Flat", "Exampletown", "ZZ1", "07700", "900123", "@"];

        Assert.All(personal, detail => Assert.DoesNotContain(detail, email.Subject, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(Request.Reference, email.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void Html_IsOneSimpleDocument_WithTheSubjectAsItsTitle()
    {
        Email email = RequestEmails.ForCustomer(Request, Customer);

        Assert.StartsWith("<!DOCTYPE html>", email.Html, StringComparison.Ordinal);
        Assert.Contains($"<title>{email.Subject}</title>", email.Html, StringComparison.Ordinal);
        Assert.Equal(1, email.Html.Split("<table>").Length - 1);
        Assert.EndsWith("Example Electrical, 07700 900000\n", email.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void EmailNotSent_KeepsOnlyItsReason()
    {
        Assert.Equal("Unknown", new EmailNotSentException().Reason);
        Assert.Equal("IOException", new EmailNotSentException("IOException").Reason);
        Assert.Equal("The email was not sent: IOException.", new EmailNotSentException("IOException").Message);
    }
}
