using LifeFitAI.Domain.Sms;

namespace LifeFitAI.Application.Sms;

public interface ISmsDeliveryStore
{
    Task AddAsync(SmsDeliveryLog log, CancellationToken cancellationToken);

    Task<SmsDeliveryLog?> FindByIdempotencyAsync(string idempotencyKey, CancellationToken cancellationToken);

    Task<SmsDeliveryLog?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<SmsDeliveryLog?> FindByProviderMessageIdAsync(string providerMessageId, CancellationToken cancellationToken);
}
