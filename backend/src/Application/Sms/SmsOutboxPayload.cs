namespace LifeFitAI.Application.Sms;

public sealed record SmsOutboxPayload(Guid DeliveryLogId, string IdempotencyKey)
{
    public const string MessageType = "Sms.Send";
}

public sealed record SmsOutboxEnvelope(
    Guid DeliveryLogId,
    string TemplateCode,
    string RecipientE164,
    Dictionary<string, string> Variables,
    string Classification,
    string IdempotencyKey,
    Guid? TenantId,
    Guid? RelatedTenantId,
    Guid? RecipientUserId,
    string? CorrelationId);
