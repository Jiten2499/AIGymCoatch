using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class UserVisibility : IUserVisibility
{
    private readonly ApplicationDbContext _db;

    public UserVisibility(ApplicationDbContext db) => _db = db;

    public Task<bool> CanSeeAsync(Guid viewerId, Guid targetId, CancellationToken cancellationToken) =>
        UserVisibilityQuery.Visible(_db, viewerId).AnyAsync(user => user.Id == targetId, cancellationToken);
}

public static class UserVisibilityQuery
{
    public static IQueryable<UserAccount> Visible(ApplicationDbContext db, Guid viewerId) =>
        db.Users.AsNoTracking().Where(target =>
            target.Id == viewerId
            || db.Users.Any(viewer =>
                viewer.Id == viewerId
                && ((viewer.GrowFitRegistered && target.GrowFitRegistered)
                    || (!viewer.GrowFitRegistered && db.TenantMembers.Any(mine =>
                        mine.UserId == viewer.Id
                        && mine.Status == MembershipStatus.Active
                        && db.Tenants.Any(tenant => tenant.Id == mine.TenantId && tenant.TenantType != TenantType.Platform)
                        && db.TenantMembers.Any(theirs =>
                            theirs.UserId == target.Id
                            && theirs.TenantId == mine.TenantId
                            && theirs.Status == MembershipStatus.Active))))));
}
