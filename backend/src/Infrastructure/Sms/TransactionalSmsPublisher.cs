using LifeFitAI.Application.Sms;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class TransactionalSmsPublisher : ITransactionalSmsPublisher
{
    private readonly ISmsService _sms;
    private readonly IPhoneNumberNormalizer _phones;
    private readonly ISmsRuntimeSettingsAccessor _settings;
    private readonly ILogger<TransactionalSmsPublisher> _logger;

    public TransactionalSmsPublisher(
        ISmsService sms,
        IPhoneNumberNormalizer phones,
        ISmsRuntimeSettingsAccessor settings,
        ILogger<TransactionalSmsPublisher> logger)
    {
        _sms = sms;
        _phones = phones;
        _settings = settings;
        _logger = logger;
    }

    public async Task<SmsSendResult> QueueAsync(
        string templateCode,
        string? phoneRaw,
        IReadOnlyDictionary<string, string> variables,
        Guid tenantId,
        Guid? relatedTenantId,
        Guid? recipientUserId,
        string classification,
        string idempotencyKey,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var sms = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!sms.Enabled)
        {
            return SmsSendResult.Disabled();
        }

        if (string.IsNullOrWhiteSpace(phoneRaw) || !_phones.TryNormalize(phoneRaw, sms.DefaultCountryCode, out var e164))
        {
            return SmsSendResult.Failed(SmsErrors.InvalidRecipient.Code, SmsErrors.InvalidRecipient.Description);
        }

        var result = await _sms.SendAsync(
            new SmsMessage(
                templateCode,
                e164,
                variables,
                tenantId,
                relatedTenantId,
                recipientUserId,
                classification,
                idempotencyKey,
                correlationId),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded && result.FailureCode != SmsErrors.Disabled.Code)
        {
            _logger.LogWarning(
                "SMS {TemplateCode} was not queued for {Masked}: {Code}",
                templateCode,
                _phones.Mask(e164),
                result.FailureCode);
        }

        return result;
    }
}
