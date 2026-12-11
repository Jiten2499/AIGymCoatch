using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Sms;

public sealed class SmsProviderConfiguration : BaseEntity
{
    private SmsProviderConfiguration()
    {
    }

    public string Provider { get; private set; } = SmsProviders.Msg91;

    public string DisplayName { get; private set; } = "MSG91";

    public bool IsEnabled { get; private set; }

    public bool IsActive { get; private set; }

    public string? ProtectedAuthKey { get; private set; }

    public string SenderId { get; private set; } = string.Empty;

    public string DltEntityId { get; private set; } = string.Empty;

    public string BaseUrl { get; private set; } = "https://control.msg91.com";

    public string DefaultCountryCode { get; private set; } = "91";

    public string AllowedCountryCodes { get; private set; } = "91";

    public int RequestTimeoutSeconds { get; private set; } = 15;

    public int MaxDeliveryAttempts { get; private set; } = 5;

    public int RetryBaseDelaySeconds { get; private set; } = 30;

    public string TemplateOtp { get; private set; } = string.Empty;

    public string TemplatePasswordReset { get; private set; } = string.Empty;

    public string TemplateMembershipActivated { get; private set; } = string.Empty;

    public string TemplatePaymentConfirmation { get; private set; } = string.Empty;

    public string TemplateMembershipExpiry { get; private set; } = string.Empty;

    public string TemplateAppointmentReminder { get; private set; } = string.Empty;

    public string TemplateTest { get; private set; } = string.Empty;

    public bool TemplateOtpEnabled { get; private set; }

    public bool TemplatePasswordResetEnabled { get; private set; }

    public bool TemplateMembershipActivatedEnabled { get; private set; }

    public bool TemplatePaymentConfirmationEnabled { get; private set; }

    public bool TemplateMembershipExpiryEnabled { get; private set; }

    public bool TemplateAppointmentReminderEnabled { get; private set; }

    public bool TemplateTestEnabled { get; private set; }

    public int ConfigVersion { get; private set; } = 1;

    public DateTime? LastTestedAt { get; private set; }

    public string? LastTestStatus { get; private set; }

    public string? LastTestMessage { get; private set; }

    public DateTime? LastSmsSentAt { get; private set; }

    public string? LastSmsStatus { get; private set; }

    public string HealthStatus { get; private set; } = "NotConfigured";

    public bool HasAuthKey => !string.IsNullOrEmpty(ProtectedAuthKey);

    public static SmsProviderConfiguration CreateDefaults(Guid id) =>
        new()
        {
            Id = id,
            Provider = SmsProviders.Msg91,
            DisplayName = "MSG91",
            IsEnabled = false,
            IsActive = true,
            BaseUrl = "https://control.msg91.com",
            DefaultCountryCode = "91",
            AllowedCountryCodes = "91",
            RequestTimeoutSeconds = 15,
            MaxDeliveryAttempts = 5,
            RetryBaseDelaySeconds = 30,
            HealthStatus = "NotConfigured",
            ConfigVersion = 1,
        };

    public void Update(
        string senderId,
        string dltEntityId,
        string baseUrl,
        string defaultCountryCode,
        string allowedCountryCodes,
        int requestTimeoutSeconds,
        int maxDeliveryAttempts,
        int retryBaseDelaySeconds,
        bool isEnabled,
        string templateOtp,
        string templatePasswordReset,
        string templateMembershipActivated,
        string templatePaymentConfirmation,
        string templateMembershipExpiry,
        string templateAppointmentReminder,
        string templateTest,
        bool templateOtpEnabled,
        bool templatePasswordResetEnabled,
        bool templateMembershipActivatedEnabled,
        bool templatePaymentConfirmationEnabled,
        bool templateMembershipExpiryEnabled,
        bool templateAppointmentReminderEnabled,
        bool templateTestEnabled)
    {
        SenderId = senderId.Trim();
        DltEntityId = dltEntityId.Trim();
        BaseUrl = NormalizeBaseUrl(baseUrl);
        DefaultCountryCode = defaultCountryCode.Trim().TrimStart('+');
        AllowedCountryCodes = string.IsNullOrWhiteSpace(allowedCountryCodes) ? DefaultCountryCode : allowedCountryCodes.Trim();
        RequestTimeoutSeconds = requestTimeoutSeconds;
        MaxDeliveryAttempts = maxDeliveryAttempts;
        RetryBaseDelaySeconds = retryBaseDelaySeconds;
        IsEnabled = isEnabled;
        TemplateOtp = Clean(templateOtp);
        TemplatePasswordReset = Clean(templatePasswordReset);
        TemplateMembershipActivated = Clean(templateMembershipActivated);
        TemplatePaymentConfirmation = Clean(templatePaymentConfirmation);
        TemplateMembershipExpiry = Clean(templateMembershipExpiry);
        TemplateAppointmentReminder = Clean(templateAppointmentReminder);
        TemplateTest = Clean(templateTest);
        TemplateOtpEnabled = templateOtpEnabled;
        TemplatePasswordResetEnabled = templatePasswordResetEnabled;
        TemplateMembershipActivatedEnabled = templateMembershipActivatedEnabled;
        TemplatePaymentConfirmationEnabled = templatePaymentConfirmationEnabled;
        TemplateMembershipExpiryEnabled = templateMembershipExpiryEnabled;
        TemplateAppointmentReminderEnabled = templateAppointmentReminderEnabled;
        TemplateTestEnabled = templateTestEnabled;
        HealthStatus = isEnabled
            ? (HasAuthKey && !string.IsNullOrWhiteSpace(SenderId) && !string.IsNullOrWhiteSpace(DltEntityId)
                ? (HealthStatus is "Healthy" or "Failed" ? HealthStatus : "NotTested")
                : "NotConfigured")
            : "Disabled";
        ConfigVersion++;
    }

    public void ReplaceAuthKey(string protectedAuthKey)
    {
        ProtectedAuthKey = protectedAuthKey;
        ConfigVersion++;
    }

    public void SetEnabled(bool enabled)
    {
        IsEnabled = enabled;
        HealthStatus = enabled
            ? (HasAuthKey ? (HealthStatus == "Disabled" ? "NotTested" : HealthStatus) : "NotConfigured")
            : "Disabled";
        ConfigVersion++;
    }

    public void Activate()
    {
        IsActive = true;
        ConfigVersion++;
    }

    public void Deactivate() => IsActive = false;

    public void RecordTest(bool succeeded, string message, DateTime utcNow)
    {
        LastTestedAt = utcNow;
        LastTestStatus = succeeded ? "Success" : "Failed";
        LastTestMessage = Truncate(message, 500);
        LastSmsSentAt = utcNow;
        LastSmsStatus = LastTestStatus;
        HealthStatus = succeeded ? "Healthy" : "Failed";
    }

    public string? ResolveTemplateId(string templateCode) =>
        templateCode switch
        {
            "OTP" when TemplateOtpEnabled => NullIfEmpty(TemplateOtp),
            "PASSWORD_RESET" when TemplatePasswordResetEnabled => NullIfEmpty(TemplatePasswordReset),
            "MEMBERSHIP_ACTIVATED" when TemplateMembershipActivatedEnabled => NullIfEmpty(TemplateMembershipActivated),
            "PAYMENT_CONFIRMATION" when TemplatePaymentConfirmationEnabled => NullIfEmpty(TemplatePaymentConfirmation),
            "MEMBERSHIP_EXPIRY" when TemplateMembershipExpiryEnabled => NullIfEmpty(TemplateMembershipExpiry),
            "APPOINTMENT_REMINDER" when TemplateAppointmentReminderEnabled => NullIfEmpty(TemplateAppointmentReminder),
            "TEST" when TemplateTestEnabled => NullIfEmpty(string.IsNullOrWhiteSpace(TemplateTest) ? TemplateOtp : TemplateTest),
            _ => null,
        };

    private static string NormalizeBaseUrl(string baseUrl)
    {
        var value = string.IsNullOrWhiteSpace(baseUrl) ? "https://control.msg91.com" : baseUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(uri.Host, "control.msg91.com", StringComparison.OrdinalIgnoreCase))
        {
            return "https://control.msg91.com";
        }

        return $"https://{uri.Host}";
    }

    private static string Clean(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
