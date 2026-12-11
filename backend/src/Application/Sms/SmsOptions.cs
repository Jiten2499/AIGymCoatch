namespace LifeFitAI.Application.Sms;

public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    public bool Enabled { get; set; }

    public string Provider { get; set; } = "MSG91";

    public string DefaultCountryCode { get; set; } = "91";

    public int RequestTimeoutSeconds { get; set; } = 15;

    public int MaxDeliveryAttempts { get; set; } = 5;

    public int RetryBaseDelaySeconds { get; set; } = 30;

    /// <summary>Comma-separated country calling codes allowed for SMS (e.g. "91").</summary>
    public string AllowedCountryCodes { get; set; } = "91";

    public Msg91Options Msg91 { get; set; } = new();
}

public sealed class Msg91Options
{
    public bool Enabled { get; set; }

    public string BaseUrl { get; set; } = "https://control.msg91.com";

    public string AuthKey { get; set; } = string.Empty;

    public string SenderId { get; set; } = string.Empty;

    public string DltEntityId { get; set; } = string.Empty;

    public bool UseFlowApi { get; set; } = true;

    /// <summary>Optional shared secret compared to the Authorization or X-Msg91-Webhook-Token header.</summary>
    public string WebhookAuthToken { get; set; } = string.Empty;

    public Msg91TemplateOptions Templates { get; set; } = new();
}

public sealed class Msg91TemplateOptions
{
    public string Otp { get; set; } = string.Empty;

    public string PasswordReset { get; set; } = string.Empty;

    public string MembershipActivated { get; set; } = string.Empty;

    public string PaymentConfirmation { get; set; } = string.Empty;

    public string MembershipExpiry { get; set; } = string.Empty;

    public string AppointmentReminder { get; set; } = string.Empty;

    public string Test { get; set; } = string.Empty;
}
