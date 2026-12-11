using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Sms;

public static class SmsTemplateCodes
{
    public const string Otp = "OTP";
    public const string PasswordReset = "PASSWORD_RESET";
    public const string MembershipActivated = "MEMBERSHIP_ACTIVATED";
    public const string PaymentConfirmation = "PAYMENT_CONFIRMATION";
    public const string MembershipExpiry = "MEMBERSHIP_EXPIRY";
    public const string AppointmentReminder = "APPOINTMENT_REMINDER";
    public const string Test = "TEST";
}

public static class SmsErrors
{
    public static readonly Error Disabled = new("sms.disabled", "SMS notifications are disabled.");
    public static readonly Error ProviderUnavailable = new("sms.provider_unavailable", "The SMS provider is unavailable.");
    public static readonly Error AuthenticationFailed = new("sms.authentication_failed", "SMS provider authentication failed.");
    public static readonly Error InvalidRecipient = Error.Validation("sms.invalid_recipient", "The recipient phone number is invalid.");
    public static readonly Error TemplateNotConfigured = new("sms.template_not_configured", "The SMS template is not configured.");
    public static readonly Error TemplateRejected = new("sms.template_rejected", "The SMS template was rejected by the provider.");
    public static readonly Error DltConfigurationMissing = new("sms.dlt_configuration_missing", "DLT configuration is incomplete.");
    public static readonly Error RateLimited = new("sms.rate_limited", "SMS sending is rate limited. Try again later.");
    public static readonly Error SubmissionFailed = new("sms.submission_failed", "The SMS could not be submitted.");
    public static readonly Error DeliveryFailed = new("sms.delivery_failed", "The SMS could not be delivered.");
    public static readonly Error SubmissionUnknown = new("sms.submission_unknown", "SMS submission status is unknown.");
    public static readonly Error UnsupportedCountry = Error.Validation("sms.unsupported_country", "SMS is not enabled for this destination country.");
}

public sealed record SmsMessage(
    string TemplateCode,
    string RecipientE164,
    IReadOnlyDictionary<string, string> Variables,
    Guid? TenantId = null,
    Guid? RelatedTenantId = null,
    Guid? RecipientUserId = null,
    string Classification = SmsClassificationsApp.Transactional,
    string? IdempotencyKey = null,
    string? CorrelationId = null);

public static class SmsClassificationsApp
{
    public const string Security = "Security";
    public const string Transactional = "Transactional";
    public const string Test = "Test";
}

public sealed record SmsSendResult(
    bool Succeeded,
    string Status,
    string? ProviderMessageId,
    string? FailureCode,
    string? FailureReason,
    Guid? DeliveryLogId = null)
{
    public static SmsSendResult Queued(Guid deliveryLogId) =>
        new(true, "Queued", null, null, null, deliveryLogId);

    public static SmsSendResult Disabled() =>
        new(false, "Disabled", null, SmsErrors.Disabled.Code, SmsErrors.Disabled.Description);

    public static SmsSendResult Failed(string code, string reason) =>
        new(false, "Failed", null, code, reason);
}

public interface ISmsService
{
    Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}

public interface ISmsProvider
{
    string Name { get; }

    Task<SmsProviderResult> SendTemplateAsync(
        string templateCode,
        string recipientE164,
        IReadOnlyDictionary<string, string> variables,
        CancellationToken cancellationToken = default);
}

public sealed record SmsProviderResult(
    bool Succeeded,
    bool Transient,
    bool Ambiguous,
    string? ProviderMessageId,
    string? FailureCode,
    string? FailureReason);

public interface IPhoneNumberNormalizer
{
    bool TryNormalize(string? raw, string defaultCountryCode, out string e164);

    string Mask(string e164);

    string Hash(string e164);

    string CountryCode(string e164);
}
