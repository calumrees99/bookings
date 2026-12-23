using System.Net;
using System.Text;

namespace Domain;

/// <summary>
/// Writes the same words as plain text and as simple HTML. Every value is HTML-encoded, so that anything a customer
/// typed is shown as plain text in both.
/// </summary>
internal sealed class EmailWriter
{
    private readonly StringBuilder _text = new();
    private readonly StringBuilder _html = new();
    private bool _inDetails;

    public void Paragraph(string words)
    {
        EndDetails();
        _text.Append(words).Append("\n\n");
        _html.Append("<p>").Append(Encode(words)).Append("</p>\n");
    }

    /// <summary>A labelled value. A value of several lines keeps its line breaks.</summary>
    public void Detail(string label, string value)
    {
        if (!_inDetails)
        {
            _html.Append("<table>\n");
            _inDetails = true;
        }

        string[] lines = value.Split('\n');
        _text.Append(label).Append(':');
        if (lines.Length == 1)
        {
            _text.Append(' ').Append(value).Append('\n');
        }
        else
        {
            _text.Append('\n');
            Array.ForEach(lines, line => _text.Append("  ").Append(line).Append('\n'));
        }

        _html.Append("<tr><th style=\"text-align: left; vertical-align: top; padding-right: 1em\">").Append(Encode(label)).Append("</th><td>")
            .AppendJoin("<br>", lines.Select(Encode)).Append("</td></tr>\n");
    }

    public Email Finish(EmailAddress to, string subject)
    {
        EndDetails();
        string html =
            $"<!DOCTYPE html>\n<html lang=\"en-GB\">\n<head>\n<meta charset=\"utf-8\">\n<title>{Encode(subject)}</title>\n</head>\n" +
            $"<body style=\"font-family: Arial, sans-serif; line-height: 1.5\">\n{_html}</body>\n</html>\n";
        return new Email(to, subject, _text.ToString().TrimEnd() + "\n", html);
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private void EndDetails()
    {
        if (_inDetails)
        {
            _html.Append("</table>\n");
            _text.Append('\n');
            _inDetails = false;
        }
    }
}
