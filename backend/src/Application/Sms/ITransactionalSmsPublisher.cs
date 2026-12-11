namespace LifeFitAI.Application.Sms;

public interface ITransactionalSmsPublisher
{
    Task<SmsSendResult> QueueAsync(
        string templateCode,
        string? phoneRaw,
        IReadOnlyDictionary<string, string> variables,
        Guid tenantId,
        Guid? relatedTenantId,
        Guid? recipientUserId,
        string classification,
        string idempotencyKey,
        string? correlationId,
        CancellationToken cancellationToken = default);
}
