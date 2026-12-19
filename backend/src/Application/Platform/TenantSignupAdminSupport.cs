using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public sealed partial class TenantSignupAdminHandler
{
    private async Task<Result> ChangeAsync(Guid id, Func<TenantSignup, bool> change, string action, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var signup = await _signups.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure(SignupErrors.NotFound);
        }

        if (!change(signup))
        {
            return Result.Failure(SignupErrors.Conflict);
        }

        await _signups.RevokeActiveTokensAsync(signup.Id, _clock.UtcNow, cancellationToken).ConfigureAwait(false);
        await AuditAsync(signup, action, signup.Status.ToString(), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<string?> QueueSetupAsync(TenantSignup signup, TenantProvisioningResult provisioned, CancellationToken cancellationToken)
    {
        var names = SignupDisplay.SplitName(signup.OwnerName);
        return await _activation.SendWithSetupPathAsync(new AccountActivationNotice(provisioned.AdministratorId, provisioned.OwnerEmail, names.First, names.Last, RoleNames.GymOwner, provisioned.TenantId, provisioned.TenantName, provisioned.ExistingAccount, signup.PlanNameSnapshot), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> GateAsync(CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure(IdentityErrors.InvalidCredentials);
        }

        var roles = await _roles.GetRoleNamesAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        if (!roles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal) || !await _permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(IdentityErrors.Forbidden);
        }

        return Result.Success();
    }

    private Task AuditAsync(TenantSignup signup, string action, string? value, CancellationToken cancellationToken) =>
        _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), signup.CreatedTenantId, _actor.UserId, action, "TenantSignup", signup.Id, null, value, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken);

    private static TenantSignupAdminDetail Map(TenantSignup signup, IReadOnlyList<AuditLog> history) =>
        new(signup.Id, signup.SignupReference, signup.BusinessName, signup.BusinessType, signup.BusinessEmail, signup.BusinessPhone, signup.Country, signup.State, signup.City, signup.Address, signup.PostalCode, signup.Website, signup.OwnerName, signup.OwnerEmail, signup.OwnerPhone, signup.Designation, signup.SelectedPlanId, signup.PlanNameSnapshot, signup.BillingPeriod.ToString(), signup.PriceSnapshot, signup.CurrencySnapshot, signup.Status.ToString(), signup.PaymentStatus.ToString(), signup.EmailVerifiedAt, signup.LastVerificationSentAt, signup.CreatedTenantId, signup.CreatedAdministratorId, signup.FailureReason, signup.ExpiresAt, signup.CompletedAt, signup.CreatedAt, history.Select(entry => new TenantSignupHistoryItem(entry.Action, entry.NewValues, entry.CreatedAt)).ToArray());
}
