using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Gym;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record BusinessTenantCreated(Guid Id, string Name, string TenantType, string Status, string OwnerEmail, string? TemporaryPassword, bool ExistingAccount);

public sealed record CreateBusinessTenantCommand(string Name, TenantType TenantType, string OwnerEmail, string OwnerFirstName, string OwnerLastName, bool SendActivationLink = false) : IRequest<Result<BusinessTenantCreated>>;

public sealed class CreateBusinessTenantCommandValidator : AbstractValidator<CreateBusinessTenantCommand>
{
    public CreateBusinessTenantCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.TenantType).IsInEnum();
        RuleFor(command => command.OwnerEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(command => command.OwnerFirstName).NotEmpty().MaximumLength(100);
        RuleFor(command => command.OwnerLastName).NotEmpty().MaximumLength(100);
    }
}

public sealed record UpdateBusinessTenantCommand(Guid TenantId, string Name, TenantType TenantType, TenantStatus Status) : IRequest<Result>;

public sealed class UpdateBusinessTenantCommandValidator : AbstractValidator<UpdateBusinessTenantCommand>
{
    public UpdateBusinessTenantCommandValidator()
    {
        RuleFor(command => command.TenantId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.TenantType).IsInEnum();
        RuleFor(command => command.Status).IsInEnum();
    }
}

public sealed record DeleteBusinessTenantsCommand(IReadOnlyList<Guid> TenantIds) : IRequest<Result>;

public sealed class DeleteBusinessTenantsCommandValidator : AbstractValidator<DeleteBusinessTenantsCommand>
{
    public DeleteBusinessTenantsCommandValidator() => RuleFor(command => command.TenantIds).NotEmpty();
}

public sealed class TenantDirectoryHandler :
    IRequestHandler<CreateBusinessTenantCommand, Result<BusinessTenantCreated>>,
    IRequestHandler<UpdateBusinessTenantCommand, Result>,
    IRequestHandler<DeleteBusinessTenantsCommand, Result>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ITenantRepository _tenants;
    private readonly IUserAccountRepository _users;
    private readonly ITenantMembershipRepository _members;
    private readonly IPlanDefinitionRepository _plans;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;
    private readonly ITenantProvisioningService _provisioning;
    private readonly IAccountActivationMailer? _activation;

    public TenantDirectoryHandler(
        ICurrentActor actor,
        IRoleRepository roles,
        IPermissionService permissions,
        ITenantRepository tenants,
        IUserAccountRepository users,
        ITenantMembershipRepository members,
        IPlanDefinitionRepository plans,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client,
        ITenantProvisioningService provisioning,
        IAccountActivationMailer? activation = null)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _tenants = tenants;
        _users = users;
        _members = members;
        _plans = plans;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
        _provisioning = provisioning;
        _activation = activation;
    }

    public async Task<Result<BusinessTenantCreated>> Handle(CreateBusinessTenantCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<BusinessTenantCreated>(denied.Error);
        }

        if (!RoleNames.IsBusiness(request.TenantType))
        {
            return Result.Failure<BusinessTenantCreated>(IdentityErrors.PersonalTypeRejected);
        }

        var plan = await _plans.GetByCodeAsync(SubscriptionIssuance.BusinessFree, cancellationToken).ConfigureAwait(false);
        if (plan is null || plan.Status != PlanStatus.Active)
        {
            return Result.Failure<BusinessTenantCreated>(new Error("license.plan_missing", "The business plan is not configured."));
        }

        var email = request.OwnerEmail.Trim().ToLowerInvariant();
        var provisioned = await _provisioning.ProvisionAsync(
            new TenantProvisioningRequest(request.Name, request.TenantType, email, request.OwnerFirstName, request.OwnerLastName, null, plan, false, "CreateBusinessTenant", email, null, null, null, null, null, null, "USD", plan.ValidityDays),
            cancellationToken).ConfigureAwait(false);
        if (provisioned.IsFailure)
        {
            return Result.Failure<BusinessTenantCreated>(provisioned.Error);
        }

        if (_activation is not null)
        {
            await _activation.SendAsync(
                new AccountActivationNotice(provisioned.Value.AdministratorId, email, request.OwnerFirstName.Trim(), request.OwnerLastName.Trim(), RoleNames.GymOwner, provisioned.Value.TenantId, provisioned.Value.TenantName, provisioned.Value.ExistingAccount, plan.Name),
                cancellationToken).ConfigureAwait(false);
        }

        var created = provisioned.Value;
        return Result.Success(new BusinessTenantCreated(created.TenantId, created.TenantName, request.TenantType.ToString(), TenantStatus.Active.ToString(), email, null, created.ExistingAccount));
    }

    public async Task<Result> Handle(UpdateBusinessTenantCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var tenant = await _tenants.GetAsync(request.TenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
        {
            return Result.Failure(new Error("platform.not_found", "The workspace was not found."));
        }

        tenant.Rename(request.Name);
        if (tenant.TenantType != TenantType.Platform && !tenant.ChangeType(request.TenantType))
        {
            return Result.Failure(IdentityErrors.PersonalTypeRejected);
        }

        tenant.SetStatus(request.Status);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), tenant.Id, _actor.UserId, "UpdateBusinessTenant", "Tenant", tenant.Id, null, tenant.Name, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result> Handle(DeleteBusinessTenantsCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var ids = request.TenantIds.Distinct().ToArray();
        var tenants = new List<Tenant>();
        foreach (var id in ids)
        {
            var tenant = await _tenants.GetAsync(id, cancellationToken).ConfigureAwait(false);
            if (tenant is null)
            {
                return Result.Failure(new Error("platform.not_found", "A selected workspace was not found."));
            }

            if (tenant.Id == PlatformConstants.PlatformTenantId || tenant.TenantType == TenantType.Platform)
            {
                return Result.Failure(new Error("tenant.platform_protected", "The platform workspace cannot be deleted."));
            }

            tenants.Add(tenant);
        }

        var now = _clock.UtcNow;
        var deleting = tenants.Select(tenant => tenant.Id).ToHashSet();
        var release = new List<Guid>();
        foreach (var tenant in tenants)
        {
            if (await OwnerCanBeReleasedAsync(tenant, deleting, cancellationToken).ConfigureAwait(false) && tenant.OwnerUserId is Guid ownerId)
            {
                release.Add(ownerId);
            }

            tenant.SoftDelete(now);
            await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), tenant.Id, _actor.UserId, "DeleteBusinessTenant", "Tenant", tenant.Id, null, tenant.Name, _client.IpAddress, _client.UserAgent, now), cancellationToken).ConfigureAwait(false);
        }

        foreach (var ownerId in release.Distinct())
        {
            var owner = await _users.GetByIdAsync(ownerId, cancellationToken).ConfigureAwait(false);
            owner?.SoftDelete(now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<bool> OwnerCanBeReleasedAsync(Tenant tenant, IReadOnlySet<Guid> deleting, CancellationToken cancellationToken)
    {
        if (tenant.OwnerUserId is not Guid ownerId)
        {
            return false;
        }

        var owner = await _users.GetByIdAsync(ownerId, cancellationToken).ConfigureAwait(false);
        if (owner is null || owner.GrowFitRegistered)
        {
            return false;
        }

        var platformRoles = await _roles.GetRoleNamesAsync(ownerId, PlatformConstants.PlatformTenantId, cancellationToken).ConfigureAwait(false);
        if (platformRoles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal))
        {
            return false;
        }

        var workspaces = await _members.ListForUserAsync(ownerId, cancellationToken).ConfigureAwait(false);
        return !workspaces.Any(workspace => workspace.Id != PlatformConstants.PlatformTenantId && !deleting.Contains(workspace.Id));
    }

    private async Task<Result> GateAsync(CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure(IdentityErrors.InvalidCredentials);
        }

        var roles = await _roles.GetRoleNamesAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        if (!roles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal)
            || !await _permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(IdentityErrors.Forbidden);
        }

        return Result.Success();
    }
}
