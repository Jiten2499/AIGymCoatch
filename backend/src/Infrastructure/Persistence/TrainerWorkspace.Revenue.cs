using LifeFitAI.Domain.Gym;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class TrainerWorkspace
{
    private async Task<IReadOnlyDictionary<Guid, decimal>> PtRevenueByTrainerAsync(Guid tenantId, DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        var posted = await (
            from payment in _db.MemberPtPayments.AsNoTracking()
            join assignment in _db.MemberPtAssignments.AsNoTracking() on payment.MemberPtAssignmentId equals assignment.Id
            where payment.TenantId == tenantId
                && payment.Status == MembershipPaymentStatus.Posted
                && payment.PaymentDate >= start
                && payment.PaymentDate <= end
                && assignment.TrainerProfileId != null
            group payment by assignment.TrainerProfileId!.Value
            into rows
            select new { TrainerId = rows.Key, Amount = rows.Sum(item => item.Amount) }).ToListAsync(cancellationToken).ConfigureAwait(false);

        var openings = await _db.MemberPtAssignments.AsNoTracking()
            .Where(item => item.TenantId == tenantId
                && item.TrainerProfileId != null
                && item.AmountPaid > 0
                && item.PaymentDate >= start
                && item.PaymentDate <= end
                && !_db.MemberPtPayments.Any(payment => payment.MemberPtAssignmentId == item.Id))
            .GroupBy(item => item.TrainerProfileId!.Value)
            .Select(group => new { TrainerId = group.Key, Amount = group.Sum(item => item.AmountPaid) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var totals = posted.ToDictionary(item => item.TrainerId, item => item.Amount);
        foreach (var opening in openings)
        {
            totals[opening.TrainerId] = totals.GetValueOrDefault(opening.TrainerId) + opening.Amount;
        }

        return totals;
    }

    private async Task<decimal> PtRevenueAsync(Guid tenantId, Guid trainerId, DateOnly start, DateOnly end, CancellationToken cancellationToken) =>
        (await PtRevenueByTrainerAsync(tenantId, start, end, cancellationToken).ConfigureAwait(false)).GetValueOrDefault(trainerId);
}
