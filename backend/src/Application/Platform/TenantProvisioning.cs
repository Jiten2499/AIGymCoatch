using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public sealed record TenantProvisioningRequest(
    string BusinessName,
    TenantType TenantType,
    string OwnerEmail,
    string OwnerFirstName,
    string OwnerLastName,
    string? OwnerPhone,
    PlanDefinition Plan,
    bool RequireNewOwner,
    string AuditAction,
    string? ProfileEmail,
    string? Website,
    string? Address,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    string? Currency,
    int? ValidityDays,
    bool AllowInactivePlan = false);

public sealed record TenantProvisioningResult(Guid TenantId, string TenantName, Guid AdministratorId, string OwnerEmail, bool CreatedNewUser, bool ExistingAccount);

public interface ITenantProvisioningService
{
    Task<Result<TenantProvisioningResult>> ProvisionAsync(TenantProvisioningRequest request, CancellationToken cancellationToken);

    Task<Result<TenantProvisioningResult>> ProvisionCoreAsync(TenantProvisioningRequest request, CancellationToken cancellationToken);
}

public sealed class TenantProvisioningService : ITenantProvisioningService
{
    private readonly IUserAccountRepository _users;
    private readonly IAccountLinker _accounts;
    private readonly ITenantRepository _tenants;
    private readonly ITenantMembershipRepository _members;
    private readonly IRoleRepository _roles;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IBusinessProfileRepository _profiles;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ICurrentActor _actor;
    private readonly IClientContext _client;

    public TenantProvisioningService(
        IUserAccountRepository users,
        IAccountLinker accounts,
        ITenantRepository tenants,
        ITenantMembershipRepository members,
        IRoleRepository roles,
        ISubscriptionRepository subscriptions,
        IBusinessProfileRepository profiles,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ICurrentActor actor,
        IClientContext client)
    {
        _users = users;
        _accounts = accounts;
        _tenants = tenants;
        _members = members;
        _roles = roles;
        _subscriptions = subscriptions;
        _profiles = profiles;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _actor = actor;
        _client = client;
    }

    public async Task<Result<TenantProvisioningResult>> ProvisionAsync(TenantProvisioningRequest request, CancellationToken cancellationToken)
    {
        Result<TenantProvisioningResult>? result = null;
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                result = await ProvisionCoreAsync(request, ct).ConfigureAwait(false);
                if (result.IsFailure)
                {
                    throw new ProvisioningRejectedException();
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (ProvisioningRejectedException)
        {
            return result ?? Result.Failure<TenantProvisioningResult>(new Error("tenant.owner_invalid", "The owner account could not be created."));
        }

        return result ?? Result.Failure<TenantProvisioningResult>(new Error("tenant.owner_invalid", "The owner account could not be created."));
    }

    public async Task<Result<TenantProvisioningResult>> ProvisionCoreAsync(TenantProvisioningRequest request, CancellationToken cancellationToken)
    {
        if (!RoleNames.IsBusiness(request.TenantType))
        {
            return Result.Failure<TenantProvisioningResult>(IdentityErrors.PersonalTypeRejected);
        }

        if ((request.Plan.Status != PlanStatus.Active && !request.AllowInactivePlan) || request.Plan.AppliesTo is not ("Business" or "Any"))
        {
            return Result.Failure<TenantProvisioningResult>(new Error("license.plan_missing", "The business plan is not available."));
        }

        var role = await _roles.GetByNameAsync(RoleNames.OwnerRoleFor(request.TenantType), cancellationToken).ConfigureAwait(false);
        if (role is null)
        {
            return Result.Failure<TenantProvisioningResult>(IdentityErrors.RoleNotFound);
        }

        var email = request.OwnerEmail.Trim().ToLowerInvariant();
        var existing = await _users.GetByEmailAsync(email, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Status == UserStatus.Disabled)
        {
            return Result.Failure<TenantProvisioningResult>(SignupErrors.OwnerDisabled);
        }

        if (request.RequireNewOwner && existing is not null && await _tenants.OwnsBusinessAsync(existing.Id, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantProvisioningResult>(SignupErrors.EmailRegistered);
        }

        var password = existing is null ? TemporaryPassword.Create() : null;
        var owner = await _accounts.ResolveAsync(email, password, request.OwnerFirstName, request.OwnerLastName, request.OwnerPhone, cancellationToken).ConfigureAwait(false);
        if (owner.IsFailure)
        {
            return Result.Failure<TenantProvisioningResult>(owner.Error);
        }

        if (existing is null)
        {
            owner.Value.HoldForSetup();
        }

        var now = _clock.UtcNow;
        var tenant = Tenant.Create(Guid.NewGuid(), request.BusinessName.Trim(), request.TenantType);
        tenant.AssignOwner(owner.Value.Id);
        await _tenants.AddAsync(tenant, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _members.AddAsync(TenantMember.Create(Guid.NewGuid(), tenant.Id, owner.Value.Id, now), cancellationToken).ConfigureAwait(false);
        await _roles.AddAsync(UserRole.Create(Guid.NewGuid(), owner.Value.Id, role.Id, tenant.Id), cancellationToken).ConfigureAwait(false);
        var expires = request.ValidityDays is > 0 ? now.AddDays(request.ValidityDays.Value) : (DateTime?)null;
        await _subscriptions.AddAsync(Subscription.ForTenant(Guid.NewGuid(), tenant.Id, request.Plan.Id, now, request.Plan.BaseCapacity, expires, request.AuditAction), cancellationToken).ConfigureAwait(false);
        var profile = BusinessProfile.Create(Guid.NewGuid(), tenant.Id, "UTC", NormalizeCurrency(request.Currency));
        profile.Update(request.BusinessName.Trim(), null, request.ProfileEmail, request.OwnerPhone, request.Website, request.Address, request.City, request.State, request.Country, request.PostalCode, null, "UTC", profile.Currency);
        await _profiles.AddAsync(profile, cancellationToken).ConfigureAwait(false);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), tenant.Id, _actor.UserId, request.AuditAction, "Tenant", tenant.Id, null, tenant.Name, _client.IpAddress, _client.UserAgent, now), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new TenantProvisioningResult(tenant.Id, tenant.Name, owner.Value.Id, email, existing is null, existing is { Status: UserStatus.Active }));
    }

    private static string NormalizeCurrency(string? currency) =>
        !string.IsNullOrWhiteSpace(currency) && currency.Trim().Length == 3 ? currency.Trim().ToUpperInvariant() : "USD";

    private sealed class ProvisioningRejectedException : Exception;
}

public static class SignupErrors
{
    public static readonly Error EmailRegistered = new("signup.email_registered", "This email already owns a business workspace. Sign in to manage it, or use a different email.");

    public static readonly Error OwnerDisabled = new("signup.owner_disabled", "This account is disabled. Use a different email or contact support.");

    public static readonly Error PhoneInUse = new("signup.phone_in_use", "The administrator contact phone is already used by an account. Change Contact phone on the registration form and submit again. Resending the email does not change the saved phone.");

    public static readonly Error PlanUnavailable = new("signup.plan_unavailable", "That plan is not available.");

    public static readonly Error PeriodUnsupported = new("signup.period_unsupported", "That billing period is not offered for the selected plan.");

    public static readonly Error Invalid = new("signup.invalid", "Check the registration details and try again.");

    public static readonly Error VerificationInvalid = new("signup.verification_invalid", "This verification link is invalid or has expired.");

    public static readonly Error ResendCooldown = new("signup.resend_cooldown", "Please wait a minute before requesting another email.");

    public static readonly Error NotFound = new("signup.not_found", "This registration could not be found.");

    public static readonly Error Conflict = new("signup.conflict", "This registration can no longer be changed.");

    public static readonly Error PaymentNotVerified = new("signup.payment_not_verified", "Paid registration stays pending until a verified payment is recorded.");

    public static readonly Error RazorpayNotReady = new("signup.razorpay_not_ready", "Subscription checkout is not available. Try again later or contact Growventur.");
}
