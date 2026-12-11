using System.Text.Json;
using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Domain.Sms;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Infrastructure.Sms;

public static class SmsOutboxDelivery
{
    public static async Task ApplyAsync(IServiceProvider services, OutboxMessage message, DateTime utcNow, CancellationToken cancellationToken)
    {
        if (message.AvailableAtUtc > utcNow)
        {
            return;
        }

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("SmsOutboxDelivery");
        var envelope = JsonSerializer.Deserialize<SmsOutboxEnvelope>(message.Payload);
        if (envelope is null)
        {
            message.Fail("The SMS outbox payload could not be read.");
            message.Cancel(utcNow);
            return;
        }

        var db = services.GetRequiredService<ApplicationDbContext>();
        var log = await db.SmsDeliveryLogs.FindAsync([envelope.DeliveryLogId], cancellationToken).ConfigureAwait(false);
        if (log is null)
        {
            message.Fail("The SMS delivery log was not found.");
            message.Cancel(utcNow);
            return;
        }

        if (log.Status is SmsDeliveryStatuses.Submitted or SmsDeliveryStatuses.Delivered)
        {
            message.MarkDispatched(message.Payload, utcNow);
            return;
        }

        var settings = await services.GetRequiredService<ISmsRuntimeSettingsAccessor>().GetAsync(cancellationToken).ConfigureAwait(false);
        if (!settings.Enabled)
        {
            log.MarkFailed(SmsErrors.Disabled.Code, SmsErrors.Disabled.Description, utcNow);
            message.Fail(SmsErrors.Disabled.Description);
            message.Cancel(utcNow);
            return;
        }

        var provider = services.GetRequiredService<ISmsProvider>();
        log.MarkProcessing(utcNow);
        SmsProviderResult result;
        try
        {
            result = await provider.SendTemplateAsync(
                envelope.TemplateCode,
                envelope.RecipientE164,
                envelope.Variables,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "SMS provider threw while sending {DeliveryLogId}", log.Id);
            result = new SmsProviderResult(false, true, false, null, SmsErrors.ProviderUnavailable.Code, "The SMS provider failed unexpectedly.");
        }

        if (result.Succeeded)
        {
            log.MarkSubmitted(result.ProviderMessageId, utcNow);
            message.MarkDispatched(message.Payload, utcNow);
            return;
        }

        if (result.Ambiguous)
        {
            log.MarkUnknown(result.FailureCode, result.FailureReason, utcNow);
            message.Fail(result.FailureReason ?? SmsErrors.SubmissionUnknown.Description);
            message.Cancel(utcNow);
            return;
        }

        if (result.Transient && log.AttemptCount < log.MaxAttempts)
        {
            var delay = TimeSpan.FromSeconds(Math.Max(1, settings.RetryBaseDelaySeconds) * Math.Max(1, log.AttemptCount));
            log.MarkRetrying(result.FailureCode, result.FailureReason, utcNow);
            message.Defer(result.FailureReason ?? "Transient SMS failure.", utcNow.Add(delay));
            return;
        }

        if (result.FailureCode is not null
            && (result.FailureCode == SmsErrors.InvalidRecipient.Code
                || result.FailureCode == SmsErrors.TemplateNotConfigured.Code
                || result.FailureCode == SmsErrors.TemplateRejected.Code
                || result.FailureCode == SmsErrors.DltConfigurationMissing.Code
                || result.FailureCode == SmsErrors.AuthenticationFailed.Code))
        {
            log.MarkRejected(result.FailureCode, result.FailureReason, utcNow);
        }
        else
        {
            log.MarkFailed(result.FailureCode, result.FailureReason, utcNow);
        }

        message.Fail(result.FailureReason ?? SmsErrors.SubmissionFailed.Description);
        message.Cancel(utcNow);
    }
}
