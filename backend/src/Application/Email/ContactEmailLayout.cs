using System.Net;
using System.Text;

namespace LifeFitAI.Application.Email;

public static class ContactEmailLayout
{
    public static bool Handles(string templateKey) =>
        templateKey is EmailTemplateKeys.ContactNotification or EmailTemplateKeys.ContactAcknowledgement or EmailTemplateKeys.ContactTest;

    public static (string Subject, string HtmlBody, string TextBody) Render(string templateKey, IReadOnlyDictionary<string, string> values)
    {
        string Value(string key) => values.GetValueOrDefault(key) ?? "";
        var prefix = Value("subjectPrefix");

        if (templateKey == EmailTemplateKeys.ContactAcknowledgement)
        {
            var body = Value("body")
                .Replace("{name}", Value("name"), StringComparison.Ordinal)
                .Replace("{enquiryNumber}", Value("number"), StringComparison.Ordinal);
            return (
                SingleLine(Value("subject")),
                $"<div style=\"font-family:sans-serif;line-height:1.6;white-space:pre-wrap\">{Encode(body)}</div>",
                body);
        }

        var fields = new (string Label, string Value)[]
        {
            ("Enquiry number", Value("number")),
            ("Submitted", Value("submittedAt")),
            ("Name", Value("name")),
            ("Email", Value("email")),
            ("Phone", Value("phone")),
            ("Business", string.IsNullOrWhiteSpace(Value("business")) ? "Not provided" : Value("business")),
            ("Enquiry type", Value("type")),
        };
        var link = Value("link");
        var message = Value("message");
        var intro = templateKey == EmailTemplateKeys.ContactTest
            ? "This is a test of the Growventur contact enquiry notification. A real enquiry will look like this."
            : "A new enquiry was submitted through the Growventur Contact Us page.";
        var subject = templateKey == EmailTemplateKeys.ContactTest
            ? $"{prefix} Test notification"
            : $"{prefix} {Value("number")} · {Value("type")} from {Value("name")}";

        var html = new StringBuilder();
        html.Append("<div style=\"font-family:sans-serif;line-height:1.5;color:#1b1f1d\">");
        html.Append("<p>").Append(Encode(intro)).Append("</p>");
        html.Append("<table cellpadding=\"6\" style=\"border-collapse:collapse\">");
        foreach (var field in fields)
        {
            html.Append("<tr><td style=\"color:#5b6660;vertical-align:top\">").Append(Encode(field.Label))
                .Append("</td><td><strong>").Append(Encode(field.Value)).Append("</strong></td></tr>");
        }

        html.Append("</table>");
        html.Append("<p style=\"color:#5b6660;margin-bottom:4px\">Message</p>");
        html.Append("<div style=\"white-space:pre-wrap;border-left:3px solid #b5e853;padding-left:12px\">").Append(Encode(message)).Append("</div>");
        if (!string.IsNullOrWhiteSpace(link))
        {
            html.Append("<p><a href=\"").Append(Encode(link)).Append("\">Open this enquiry in Super Admin</a></p>");
        }

        html.Append("</div>");

        var text = new StringBuilder();
        text.AppendLine(intro).AppendLine();
        foreach (var field in fields)
        {
            text.Append(field.Label).Append(": ").AppendLine(field.Value);
        }

        text.AppendLine().AppendLine("Message:").AppendLine(message);
        if (!string.IsNullOrWhiteSpace(link))
        {
            text.AppendLine().Append("Open in Super Admin: ").AppendLine(link);
        }

        return (SingleLine(subject), html.ToString(), text.ToString());
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string SingleLine(string value) =>
        string.Join(' ', value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
}
