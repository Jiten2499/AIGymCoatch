using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Sms;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class DataProtectionSmsSecretProtector : ISmsSecretProtector
{
    private readonly IDataProtector _protector;

    public DataProtectionSmsSecretProtector(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("LifeFitAI.Sms.Msg91AuthKey");

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string? Unprotect(string protectedValue)
    {
        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}

public sealed class SmsConfigStore : ISmsConfigStore
{
    private readonly ApplicationDbContext _db;

    public SmsConfigStore(ApplicationDbContext db) => _db = db;

    public Task<SmsProviderConfiguration?> GetActiveAsync(CancellationToken cancellationToken) =>
        _db.SmsProviderConfigurations.FirstOrDefaultAsync(item => item.IsActive, cancellationToken);

    public Task<SmsProviderConfiguration?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        _db.SmsProviderConfigurations.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task AddAsync(SmsProviderConfiguration configuration, CancellationToken cancellationToken) =>
        _db.SmsProviderConfigurations.AddAsync(configuration, cancellationToken).AsTask();

    public async Task ClearOtherActiveAsync(Guid keepId, CancellationToken cancellationToken)
    {
        var others = await _db.SmsProviderConfigurations.Where(item => item.IsActive && item.Id != keepId).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var other in others)
        {
            other.Deactivate();
        }
    }
}

public sealed class MemorySmsConfigCache : ISmsConfigCache
{
    private const string CacheKey = "sms:active-config-version";
    private readonly IMemoryCache _cache;
    private readonly ISmsConfigStore _store;

    public MemorySmsConfigCache(IMemoryCache cache, ISmsConfigStore store)
    {
        _cache = cache;
        _store = store;
    }

    public async Task<SmsProviderConfiguration?> GetActiveAsync(CancellationToken cancellationToken)
    {
        _ = _cache.Get<int?>(CacheKey);
        return await _store.GetActiveAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Invalidate() => _cache.Set(CacheKey, Environment.TickCount);
}

public sealed class SmsRuntimeSettingsAccessor : ISmsRuntimeSettingsAccessor
{
    private readonly ISmsConfigCache _cache;
    private readonly ISmsSecretProtector _secrets;
    private readonly IOptions<SmsOptions> _fallback;

    public SmsRuntimeSettingsAccessor(ISmsConfigCache cache, ISmsSecretProtector secrets, IOptions<SmsOptions> fallback)
    {
        _cache = cache;
        _secrets = secrets;
        _fallback = fallback;
    }

    public async Task<SmsRuntimeSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var configuration = await _cache.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        if (configuration is not null)
        {
            var authKey = configuration.HasAuthKey
                ? _secrets.Unprotect(configuration.ProtectedAuthKey!) ?? string.Empty
                : string.Empty;

            var templates = new Dictionary<string, string>(StringComparer.Ordinal);
            void Add(string code, string? id)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    templates[code] = id!;
                }
            }

            Add(SmsTemplateCodes.Otp, configuration.ResolveTemplateId(SmsTemplateCodes.Otp));
            Add(SmsTemplateCodes.PasswordReset, configuration.ResolveTemplateId(SmsTemplateCodes.PasswordReset));
            Add(SmsTemplateCodes.MembershipActivated, configuration.ResolveTemplateId(SmsTemplateCodes.MembershipActivated));
            Add(SmsTemplateCodes.PaymentConfirmation, configuration.ResolveTemplateId(SmsTemplateCodes.PaymentConfirmation));
            Add(SmsTemplateCodes.MembershipExpiry, configuration.ResolveTemplateId(SmsTemplateCodes.MembershipExpiry));
            Add(SmsTemplateCodes.AppointmentReminder, configuration.ResolveTemplateId(SmsTemplateCodes.AppointmentReminder));
            Add(SmsTemplateCodes.Test, configuration.ResolveTemplateId(SmsTemplateCodes.Test));

            return new SmsRuntimeSettings(
                configuration.IsEnabled && !string.IsNullOrWhiteSpace(authKey),
                configuration.Provider,
                authKey,
                configuration.SenderId,
                configuration.DltEntityId,
                configuration.BaseUrl,
                configuration.DefaultCountryCode,
                configuration.AllowedCountryCodes,
                configuration.RequestTimeoutSeconds,
                configuration.MaxDeliveryAttempts,
                configuration.RetryBaseDelaySeconds,
                templates);
        }

        var options = _fallback.Value;
        var envTemplates = new Dictionary<string, string>(StringComparer.Ordinal);
        void AddEnv(string code, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                envTemplates[code] = value.Trim();
            }
        }

        AddEnv(SmsTemplateCodes.Otp, options.Msg91.Templates.Otp);
        AddEnv(SmsTemplateCodes.PasswordReset, options.Msg91.Templates.PasswordReset);
        AddEnv(SmsTemplateCodes.MembershipActivated, options.Msg91.Templates.MembershipActivated);
        AddEnv(SmsTemplateCodes.PaymentConfirmation, options.Msg91.Templates.PaymentConfirmation);
        AddEnv(SmsTemplateCodes.MembershipExpiry, options.Msg91.Templates.MembershipExpiry);
        AddEnv(SmsTemplateCodes.AppointmentReminder, options.Msg91.Templates.AppointmentReminder);
        AddEnv(SmsTemplateCodes.Test, string.IsNullOrWhiteSpace(options.Msg91.Templates.Test) ? options.Msg91.Templates.Otp : options.Msg91.Templates.Test);

        return new SmsRuntimeSettings(
            options.Enabled && options.Msg91.Enabled && !string.IsNullOrWhiteSpace(options.Msg91.AuthKey),
            options.Provider,
            options.Msg91.AuthKey,
            options.Msg91.SenderId,
            options.Msg91.DltEntityId,
            options.Msg91.BaseUrl,
            options.DefaultCountryCode,
            options.AllowedCountryCodes,
            options.RequestTimeoutSeconds,
            options.MaxDeliveryAttempts,
            options.RetryBaseDelaySeconds,
            envTemplates);
    }
}
