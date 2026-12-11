using LifeFitAI.Application.Sms;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Sms;

public sealed class SmsDeliveryQuery : ISmsDeliveryQuery
{
    private readonly ApplicationDbContext _db;

    public SmsDeliveryQuery(ApplicationDbContext db) => _db = db;

    public async Task<(IReadOnlyList<SmsDeliveryLogResponse> Items, int Total)> ListAsync(
        string? status,
        string? templateCode,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = _db.SmsDeliveryLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(log => log.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(templateCode))
        {
            query = query.Where(log => log.TemplateCode == templateCode);
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(log => log.QueuedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(log => new SmsDeliveryLogResponse(
                log.Id,
                log.TenantId,
                log.RecipientMasked,
                log.TemplateCode,
                log.Provider,
                log.Status,
                log.Classification,
                log.AttemptCount,
                log.ProviderMessageId,
                log.FailureCode,
                log.FailureReason,
                log.QueuedAt,
                log.SubmittedAt,
                log.DeliveredAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, total);
    }
}
