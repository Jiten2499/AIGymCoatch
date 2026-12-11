using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Sms;

public static class SmsDeliveryStatuses
{
    public const string Queued = "Queued";
    public const string Processing = "Processing";
    public const string Submitted = "Submitted";
    public const string Delivered = "Delivered";
    public const string Retrying = "Retrying";
    public const string Failed = "Failed";
    public const string Rejected = "Rejected";
    public const string Unknown = "Unknown";
    public const string Suppressed = "Suppressed";
}

public static class SmsClassifications
{
    public const string Security = "Security";
    public const string Transactional = "Transactional";
    public const string Test = "Test";
}

public static class SmsProviders
{
    public const string Msg91 = "MSG91";
    public const string None = "None";
}

public sealed class SmsDeliveryLog : BaseEntity
{
    private SmsDeliveryLog()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid? RelatedTenantId { get; private set; }

    public Guid? RecipientUserId { get; private set; }

    public string RecipientMasked { get; private set; } = string.Empty;

    public string RecipientE164Hash { get; private set; } = string.Empty;

    public string TemplateCode { get; private set; } = string.Empty;

    public string Provider { get; private set; } = SmsProviders.None;

    public string Status { get; private set; } = SmsDeliveryStatuses.Queued;

    public string Classification { get; private set; } = SmsClassifications.Transactional;

    public int AttemptCount { get; private set; }

    public int MaxAttempts { get; private set; }

    public string? ProviderMessageId { get; private set; }

    public string? FailureCode { get; private set; }

    public string? FailureReason { get; private set; }

    public string IdempotencyKey { get; private set; } = string.Empty;

    public Guid? OutboxMessageId { get; private set; }

    public string? CorrelationId { get; private set; }

    public DateTime QueuedAt { get; private set; }

    public DateTime? SubmittedAt { get; private set; }

    public DateTime? DeliveredAt { get; private set; }

    public DateTime? LastAttemptAt { get; private set; }

    public static SmsDeliveryLog Create(
        Guid id,
        Guid tenantId,
        Guid? relatedTenantId,
        Guid? recipientUserId,
        string recipientMasked,
        string recipientE164Hash,
        string templateCode,
        string provider,
        string classification,
        int maxAttempts,
        string idempotencyKey,
        string? correlationId,
        DateTime utcNow) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            RelatedTenantId = relatedTenantId,
            RecipientUserId = recipientUserId,
            RecipientMasked = recipientMasked,
            RecipientE164Hash = recipientE164Hash,
            TemplateCode = templateCode,
            Provider = provider,
            Classification = classification,
            MaxAttempts = maxAttempts < 1 ? 1 : maxAttempts,
            IdempotencyKey = idempotencyKey,
            CorrelationId = correlationId,
            QueuedAt = utcNow,
        };

    public void AttachOutbox(Guid outboxMessageId) => OutboxMessageId = outboxMessageId;

    public void MarkProcessing(DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Processing;
        AttemptCount += 1;
        LastAttemptAt = utcNow;
    }

    public void MarkSubmitted(string? providerMessageId, DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Submitted;
        ProviderMessageId = providerMessageId;
        SubmittedAt = utcNow;
        LastAttemptAt = utcNow;
        FailureCode = null;
        FailureReason = null;
    }

    public void MarkDelivered(DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Delivered;
        DeliveredAt = utcNow;
        LastAttemptAt = utcNow;
    }

    public void MarkRetrying(string? failureCode, string? failureReason, DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Retrying;
        FailureCode = failureCode;
        FailureReason = Truncate(failureReason);
        LastAttemptAt = utcNow;
    }

    public void MarkFailed(string? failureCode, string? failureReason, DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Failed;
        FailureCode = failureCode;
        FailureReason = Truncate(failureReason);
        LastAttemptAt = utcNow;
    }

    public void MarkRejected(string? failureCode, string? failureReason, DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Rejected;
        FailureCode = failureCode;
        FailureReason = Truncate(failureReason);
        LastAttemptAt = utcNow;
    }

    public void MarkUnknown(string? failureCode, string? failureReason, DateTime utcNow)
    {
        Status = SmsDeliveryStatuses.Unknown;
        FailureCode = failureCode;
        FailureReason = Truncate(failureReason);
        LastAttemptAt = utcNow;
    }

    public bool CanRetry =>
        Status is SmsDeliveryStatuses.Retrying or SmsDeliveryStatuses.Unknown
        && AttemptCount < MaxAttempts;

    private static string? Truncate(string? value) =>
        value is null ? null : value.Length <= 500 ? value : value[..500];
}
