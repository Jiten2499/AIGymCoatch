using System.Text.Json;
using LifeFitAI.Application.Gym.Communications;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Domain.Sms;
using LifeFitAI.SharedKernel.Abstractions;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class OutboxSmsService : ISmsService
{
    private readonly ISmsDeliveryStore _logs;
    private readonly IOutboxStore _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IPhoneNumberNormalizer _phones;
    private readonly ISmsRuntimeSettingsAccessor _settings;
    private readonly ILogger<OutboxSmsService> _logger;

    public OutboxSmsService(
        ISmsDeliveryStore logs,
        IOutboxStore outbox,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IPhoneNumberNormalizer phones,
        ISmsRuntimeSettingsAccessor settings,
        ILogger<OutboxSmsService> logger)
    {
        _logs = logs;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _phones = phones;
        _settings = settings;
        _logger = logger;
    }

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var sms = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        if (!sms.Enabled)
        {
            return SmsSendResult.Disabled();
        }

        if (!_phones.TryNormalize(message.RecipientE164, sms.DefaultCountryCode, out var e164))
        {
            return SmsSendResult.Failed(SmsErrors.InvalidRecipient.Code, SmsErrors.InvalidRecipient.Description);
        }

        var country = _phones.CountryCode(e164);
        var allowed = sms.AllowedCountryCodes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (allowed.Length > 0 && !allowed.Contains(country, StringComparer.Ordinal))
        {
            return SmsSendResult.Failed(SmsErrors.UnsupportedCountry.Code, SmsErrors.UnsupportedCountry.Description);
        }

        var idempotency = string.IsNullOrWhiteSpace(message.IdempotencyKey)
            ? $"sms:{message.TemplateCode}:{_phones.Hash(e164)}:{Guid.NewGuid():N}"
            : message.IdempotencyKey.Trim();

        var existing = await _logs.FindByIdempotencyAsync(idempotency, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return SmsSendResult.Queued(existing.Id);
        }

        var tenantId = message.TenantId is Guid tid && tid != Guid.Empty ? tid : PlatformConstants.PlatformTenantId;
        var log = SmsDeliveryLog.Create(
            Guid.NewGuid(),
            tenantId,
            message.RelatedTenantId,
            message.RecipientUserId,
            _phones.Mask(e164),
            _phones.Hash(e164),
            message.TemplateCode,
            SmsProviders.Msg91,
            message.Classification,
            sms.MaxDeliveryAttempts,
            idempotency,
            message.CorrelationId,
            _clock.UtcNow);

        var envelope = new SmsOutboxEnvelope(
            log.Id,
            message.TemplateCode,
            e164,
            message.Variables.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            message.Classification,
            idempotency,
            tenantId,
            message.RelatedTenantId,
            message.RecipientUserId,
            message.CorrelationId);

        var outbox = OutboxMessage.Create(
            Guid.NewGuid(),
            tenantId,
            SmsOutboxPayload.MessageType,
            JsonSerializer.Serialize(envelope),
            _clock.UtcNow,
            message.CorrelationId,
            idempotency,
            _clock.UtcNow);
        log.AttachOutbox(outbox.Id);

        await _logs.AddAsync(log, cancellationToken).ConfigureAwait(false);
        await _outbox.AddAsync(outbox, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation(
            "Queued SMS {TemplateCode} to {Masked} deliveryLogId {DeliveryLogId}",
            message.TemplateCode,
            log.RecipientMasked,
            log.Id);

        return SmsSendResult.Queued(log.Id);
    }
}
