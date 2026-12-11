using LifeFitAI.Application.Sms;
using LifeFitAI.Domain.Sms;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class SmsDeliveryStore : ISmsDeliveryStore
{
    private readonly ApplicationDbContext _db;

    public SmsDeliveryStore(ApplicationDbContext db) => _db = db;

    public Task AddAsync(SmsDeliveryLog log, CancellationToken cancellationToken)
    {
        _db.SmsDeliveryLogs.Add(log);
        return Task.CompletedTask;
    }

    public Task<SmsDeliveryLog?> FindByIdempotencyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        _db.SmsDeliveryLogs.FirstOrDefaultAsync(log => log.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<SmsDeliveryLog?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.SmsDeliveryLogs.FirstOrDefaultAsync(log => log.Id == id, cancellationToken);

    public Task<SmsDeliveryLog?> FindByProviderMessageIdAsync(string providerMessageId, CancellationToken cancellationToken) =>
        _db.SmsDeliveryLogs.FirstOrDefaultAsync(log => log.ProviderMessageId == providerMessageId, cancellationToken);
}
