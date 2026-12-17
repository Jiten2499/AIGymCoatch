namespace LifeFitAI.Domain.Platform;

public sealed class SaasPayment
{
    private SaasPayment()
    {
    }

    public Guid Id { get; private set; }

    public Guid SubscriptionId { get; private set; }

    public Guid? TenantId { get; private set; }

    public string RazorpayPaymentId { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public string Status { get; private set; } = string.Empty;

    public DateTime? PaidAt { get; private set; }

    public string? InvoiceId { get; private set; }

    public string? FailureCode { get; private set; }

    public string? FailureDescription { get; private set; }

    public string Environment { get; private set; } = string.Empty;

    public static SaasPayment Record(Guid id, Guid subscriptionId, Guid? tenantId, string paymentId, decimal amount, string currency, string status, DateTime? paidAt, string? invoiceId, string? failureCode, string? failureDescription, string environment) =>
        new()
        {
            Id = id,
            SubscriptionId = subscriptionId,
            TenantId = tenantId,
            RazorpayPaymentId = paymentId,
            Amount = amount,
            Currency = currency,
            Status = status,
            PaidAt = paidAt,
            InvoiceId = invoiceId,
            FailureCode = failureCode,
            FailureDescription = failureDescription is { Length: > 300 } text ? text[..300] : failureDescription,
            Environment = environment,
        };
}

public sealed class RazorpayWebhookEvent
{
    private RazorpayWebhookEvent()
    {
    }

    public Guid Id { get; private set; }

    public string EventId { get; private set; } = string.Empty;

    public string Environment { get; private set; } = string.Empty;

    public string EventType { get; private set; } = string.Empty;

    public string Payload { get; private set; } = string.Empty;

    public string ProcessingState { get; private set; } = "Received";

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public DateTime ReceivedAt { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public static RazorpayWebhookEvent Receive(Guid id, string eventId, string environment, string eventType, string payload, DateTime utcNow) =>
        new()
        {
            Id = id,
            EventId = eventId,
            Environment = environment,
            EventType = eventType,
            Payload = payload,
            ProcessingState = "Received",
            ReceivedAt = utcNow,
        };

    public void Processed(DateTime utcNow)
    {
        ProcessingState = "Processed";
        ProcessedAt = utcNow;
        Attempts += 1;
        LastError = null;
    }

    public void Failed(string error, DateTime utcNow)
    {
        ProcessingState = "Failed";
        Attempts += 1;
        LastError = error.Length <= 300 ? error : error[..300];
        ProcessedAt = null;
    }
}
