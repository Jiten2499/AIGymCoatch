using System.Text;
using System.Text.Json;
using LifeFitAI.Application.Sms;

namespace LifeFitAI.Infrastructure.Sms;

public static class Msg91RequestBuilder
{
    public static string ResolveTemplateId(Msg91TemplateOptions templates, string templateCode) =>
        templateCode switch
        {
            SmsTemplateCodes.Otp => templates.Otp,
            SmsTemplateCodes.PasswordReset => templates.PasswordReset,
            SmsTemplateCodes.MembershipActivated => templates.MembershipActivated,
            SmsTemplateCodes.PaymentConfirmation => templates.PaymentConfirmation,
            SmsTemplateCodes.MembershipExpiry => templates.MembershipExpiry,
            SmsTemplateCodes.AppointmentReminder => templates.AppointmentReminder,
            SmsTemplateCodes.Test => string.IsNullOrWhiteSpace(templates.Test) ? templates.Otp : templates.Test,
            _ => string.Empty,
        };

    /// <summary>MSG91 Flow expects mobiles without '+' (e.g. 919876543210).</summary>
    public static string ToMsg91Mobile(string e164) => e164.TrimStart('+');

    public static string BuildFlowBody(string templateId, string e164, IReadOnlyDictionary<string, string> variables, string? shortUrl = null)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("template_id", templateId);
            if (!string.IsNullOrWhiteSpace(shortUrl))
            {
                writer.WriteString("short_url", shortUrl);
            }

            writer.WritePropertyName("recipients");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteString("mobiles", ToMsg91Mobile(e164));
            foreach (var pair in variables)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    continue;
                }

                writer.WriteString(pair.Key, pair.Value ?? string.Empty);
            }

            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
