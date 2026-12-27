using LifeFitAI.Domain.Identity;

namespace LifeFitAI.Application.Identity;

internal static class BusinessWorkspaceSelection
{
    public static async Task<Tenant?> FindAsync(
        Guid userId,
        ITenantMembershipRepository members,
        ITenantRepository tenants,
        CancellationToken cancellationToken)
    {
        var workspaces = await members.ListForUserAsync(userId, cancellationToken).ConfigureAwait(false);
        var candidates = workspaces
            .Where(workspace => workspace.Type != TenantType.Platform && workspace.Status == TenantStatus.Active)
            .OrderByDescending(workspace => workspace.Roles.Any(RoleNames.BusinessStaff.Contains))
            .ThenBy(workspace => workspace.Name, StringComparer.Ordinal)
            .ThenBy(workspace => workspace.Id);

        foreach (var workspace in candidates)
        {
            var tenant = await tenants.GetAsync(workspace.Id, cancellationToken).ConfigureAwait(false);
            if (tenant is not null && tenant.Status == TenantStatus.Active)
            {
                return tenant;
            }
        }

        return null;
    }
}
