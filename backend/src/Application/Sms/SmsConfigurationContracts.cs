using LifeFitAI.Domain.Sms;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Sms;

public static class SmsConfigErrors
{
    public static readonly Error NotFound = new("sms.config_not_found", "SMS provider configuration was not found.");
    public static readonly Error SecretRequired = new("sms.secret_required", "An MSG91 AuthKey is required before enabling SMS.");
    public static readonly Error SecretUnreadable = new("sms.secret_unreadable", "The saved MSG91 AuthKey cannot be read. Replace the key, save, and test again.");
    public static readonly Error TemplateRequired = new("sms.template_required", "Configure and enable the selected SMS template before sending.");
    public static readonly Error InvalidBaseUrl = new("sms.invalid_base_url", "MSG91 Base URL must be https://control.msg91.com.");
}

public sealed record SmsTemplateMappingResponse(
    string Code,
    string DisplayName,
    string FlowId,
    bool Enabled,
    string Description);

public sealed record SmsConfigurationResponse(
    Guid? Id,
    string Provider,
    string DisplayName,
    bool IsEnabled,
    bool IsActive,
    bool AuthKeyConfigured,
    string AuthKeyMasked,
    string SenderId,
    string DltEntityId,
    string BaseUrl,
    string DefaultCountryCode,
    string AllowedCountryCodes,
    int RequestTimeoutSeconds,
    int MaxDeliveryAttempts,
    int RetryBaseDelaySeconds,
    IReadOnlyList<SmsTemplateMappingResponse> Templates,
    string Status,
    string HealthStatus,
    DateTime? LastTestedAt,
    string? LastTestStatus,
    string? LastTestMessage,
    DateTime? LastSmsSentAt,
    string? LastSmsStatus,
    int ConfigVersion,
    DateTime? UpdatedAt,
    string? UpdatedByName);

public sealed record SmsTemplateMappingInput(string FlowId, bool Enabled);

public sealed record SmsTestResponse(
    bool Succeeded,
    string Status,
    string Message,
    string? RecipientMasked,
    string? ProviderMessageId,
    DateTime TestedAt,
    Guid? DeliveryLogId);

public interface ISmsSecretProtector
{
    string Protect(string plaintext);

    string? Unprotect(string protectedValue);
}

public interface ISmsConfigStore
{
    Task<SmsProviderConfiguration?> GetActiveAsync(CancellationToken cancellationToken);

    Task<SmsProviderConfiguration?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(SmsProviderConfiguration configuration, CancellationToken cancellationToken);

    Task ClearOtherActiveAsync(Guid keepId, CancellationToken cancellationToken);
}

public interface ISmsConfigCache
{
    Task<SmsProviderConfiguration?> GetActiveAsync(CancellationToken cancellationToken);

    void Invalidate();
}

public interface ISmsRuntimeSettingsAccessor
{
    Task<SmsRuntimeSettings> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record SmsRuntimeSettings(
    bool Enabled,
    string Provider,
    string AuthKey,
    string SenderId,
    string DltEntityId,
    string BaseUrl,
    string DefaultCountryCode,
    string AllowedCountryCodes,
    int RequestTimeoutSeconds,
    int MaxDeliveryAttempts,
    int RetryBaseDelaySeconds,
    IReadOnlyDictionary<string, string> Templates)
{
    public static SmsRuntimeSettings Disabled() =>
        new(false, SmsProviders.Msg91, string.Empty, string.Empty, string.Empty, "https://control.msg91.com", "91", "91", 15, 5, 30, new Dictionary<string, string>());
}
