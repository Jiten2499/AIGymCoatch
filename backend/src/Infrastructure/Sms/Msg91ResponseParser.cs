using System.Text.Json;
using LifeFitAI.Application.Sms;

namespace LifeFitAI.Infrastructure.Sms;

public static class Msg91ResponseParser
{
    public static SmsProviderResult Parse(int statusCode, string? body)
    {
        if (statusCode == 401 || statusCode == 403)
        {
            return new SmsProviderResult(false, false, false, null, SmsErrors.AuthenticationFailed.Code, "Provider authentication failed.");
        }

        if (statusCode == 429)
        {
            return new SmsProviderResult(false, true, false, null, SmsErrors.RateLimited.Code, "Provider rate limited the request.");
        }

        if (statusCode >= 500)
        {
            return new SmsProviderResult(false, true, false, null, SmsErrors.ProviderUnavailable.Code, "Provider returned a server error.");
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return statusCode is >= 200 and < 300
                ? new SmsProviderResult(true, false, false, null, null, null)
                : new SmsProviderResult(false, statusCode >= 500, false, null, SmsErrors.SubmissionFailed.Code, "Empty provider response.");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var type = GetString(root, "type") ?? GetString(root, "status");
            var message = GetString(root, "message") ?? GetString(root, "msg");
            var requestId = GetString(root, "message_id")
                ?? GetString(root, "request_id")
                ?? GetString(root, "reqId")
                ?? GetNestedMessageId(root);

            if (statusCode is >= 200 and < 300)
            {
                if (IsFailureType(type) || LooksLikeTemplateError(message))
                {
                    var code = LooksLikeTemplateError(message)
                        ? SmsErrors.TemplateRejected.Code
                        : SmsErrors.SubmissionFailed.Code;
                    return new SmsProviderResult(false, false, false, requestId, code, Sanitize(message) ?? "Provider rejected the SMS.");
                }

                return new SmsProviderResult(true, false, false, requestId, null, null);
            }

            var failureCode = LooksLikeTemplateError(message)
                ? SmsErrors.TemplateRejected.Code
                : SmsErrors.SubmissionFailed.Code;
            return new SmsProviderResult(false, false, false, requestId, failureCode, Sanitize(message) ?? "SMS submission failed.");
        }
        catch (JsonException)
        {
            return statusCode is >= 200 and < 300
                ? new SmsProviderResult(true, false, true, null, SmsErrors.SubmissionUnknown.Code, "Unparseable provider response.")
                : new SmsProviderResult(false, false, false, null, SmsErrors.SubmissionFailed.Code, "Unparseable provider error.");
        }
    }

    public static string? ParseWebhookMessageId(JsonElement root) =>
        GetString(root, "requestId")
        ?? GetString(root, "request_id")
        ?? GetString(root, "messageId")
        ?? GetString(root, "message_id")
        ?? GetString(root, "reqId");

    public static string? ParseWebhookStatus(JsonElement root) =>
        GetString(root, "status")
        ?? GetString(root, "desc")
        ?? GetString(root, "deliveryStatus");

    private static bool IsFailureType(string? type) =>
        type is not null
        && (type.Equals("error", StringComparison.OrdinalIgnoreCase)
            || type.Equals("failed", StringComparison.OrdinalIgnoreCase)
            || type.Equals("failure", StringComparison.OrdinalIgnoreCase));

    private static bool LooksLikeTemplateError(string? message) =>
        message is not null
        && (message.Contains("template", StringComparison.OrdinalIgnoreCase)
            || message.Contains("dlt", StringComparison.OrdinalIgnoreCase));

    private static string? GetNestedMessageId(JsonElement root)
    {
        if (root.TryGetProperty("data", out var data))
        {
            return GetString(data, "message_id") ?? GetString(data, "request_id") ?? GetString(data, "id");
        }

        return null;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? Sanitize(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        return message.Length <= 200 ? message : message[..200];
    }
}
