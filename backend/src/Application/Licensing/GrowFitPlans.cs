using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Licensing;

public sealed record GrowFitPlanFeature(string Code, string Name, string? Description);

public sealed record GrowFitPlanSource(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string AppliesTo,
    string Status,
    int SortOrder,
    bool ShowInGrowFit,
    string? DisplayName,
    string? ShortDescription,
    string? BadgeText,
    bool HighlightRecommended,
    string PurchaseType,
    string? GooglePlayProductId,
    string? GooglePlayBasePlanId,
    int? ValidityDays,
    decimal? Price,
    string? Currency,
    IReadOnlyList<GrowFitPlanFeature> Features);

public sealed record PersonalPlanCard(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    string? BadgeText,
    bool Recommended,
    string PurchaseType,
    string? GooglePlayProductId,
    string? GooglePlayBasePlanId,
    int? ValidityDays,
    decimal? Price,
    string? Currency,
    bool Current,
    IReadOnlyList<GrowFitPlanFeature> Features);

public static class PersonalPlanRules
{
    public static bool VisibleInGrowFit(string appliesTo, string status, bool showInGrowFit) =>
        appliesTo == "Personal" && status == nameof(PlanStatus.Active) && showInGrowFit;
}

public sealed record ListPersonalPlansQuery : IRequest<Result<IReadOnlyList<PersonalPlanCard>>>;

public sealed record SelectPersonalPlanCommand(Guid PlanId) : IRequest<Result>;

public sealed class GrowFitPlanHandler :
    IRequestHandler<ListPersonalPlansQuery, Result<IReadOnlyList<PersonalPlanCard>>>,
    IRequestHandler<SelectPersonalPlanCommand, Result>
{
    private readonly ICurrentActor _actor;
    private readonly ITenantRepository _tenants;
    private readonly ILicenseAdminStore _store;
    private readonly IAuditLogRepository _audit;
    private readonly IPermissionCacheInvalidator _cache;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public GrowFitPlanHandler(ICurrentActor actor, ITenantRepository tenants, ILicenseAdminStore store, IAuditLogRepository audit, IPermissionCacheInvalidator cache, IUnitOfWork unitOfWork, IDateTimeProvider clock, IClientContext client)
    {
        _actor = actor;
        _tenants = tenants;
        _store = store;
        _audit = audit;
        _cache = cache;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<IReadOnlyList<PersonalPlanCard>>> Handle(ListPersonalPlansQuery request, CancellationToken cancellationToken)
    {
        if (await PersonalUserAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<IReadOnlyList<PersonalPlanCard>>(denied.Error);
        }

        var current = await _store.GetActiveUserSubscriptionAsync(_actor.UserId!.Value, cancellationToken).ConfigureAwait(false);
        var sources = await _store.ListGrowFitSourcesAsync(cancellationToken).ConfigureAwait(false);
        var cards = sources
            .Where(plan => PersonalPlanRules.VisibleInGrowFit(plan.AppliesTo, plan.Status, plan.ShowInGrowFit))
            .OrderBy(plan => plan.SortOrder)
            .Select(plan => new PersonalPlanCard(
                plan.Id,
                plan.Code,
                string.IsNullOrWhiteSpace(plan.DisplayName) ? plan.Name : plan.DisplayName,
                string.IsNullOrWhiteSpace(plan.ShortDescription) ? plan.Description : plan.ShortDescription,
                plan.SortOrder,
                plan.BadgeText,
                plan.HighlightRecommended,
                plan.PurchaseType,
                plan.GooglePlayProductId,
                plan.GooglePlayBasePlanId,
                plan.ValidityDays,
                plan.Price,
                plan.Currency,
                current?.PlanId == plan.Id,
                plan.Features))
            .ToArray();
        return Result.Success<IReadOnlyList<PersonalPlanCard>>(cards);
    }

    public async Task<Result> Handle(SelectPersonalPlanCommand request, CancellationToken cancellationToken)
    {
        if (await PersonalUserAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var userId = _actor.UserId!.Value;
        var plan = await _store.GetPlanAsync(request.PlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null || !PersonalPlanRules.VisibleInGrowFit(plan.AppliesTo, plan.Status.ToString(), plan.ShowInGrowFit))
        {
            return Result.Failure(new Error("license.plan_missing", "That plan is not available in GrowFit."));
        }

        if (plan.PurchaseType != "Free")
        {
            return Result.Failure(new Error("license.play_verification_required", "Paid plans are activated only after Google Play purchase verification."));
        }

        var subscription = await _store.GetActiveUserSubscriptionAsync(userId, cancellationToken).ConfigureAwait(false);
        if (subscription is null)
        {
            subscription = Subscription.ForUser(Guid.NewGuid(), userId, plan.Id, _clock.UtcNow, plan.BaseCapacity);
            await _store.AddSubscriptionAsync(subscription, cancellationToken).ConfigureAwait(false);
        }
        else if (subscription.PlanId != plan.Id)
        {
            subscription.ChangePlan(plan.Id);
            subscription.SetSeats(plan.BaseCapacity);
        }

        if (_actor.TenantId is Guid tenantId)
        {
            _cache.ScheduleFeatures(tenantId);
        }

        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), _actor.TenantId, userId, "PersonalPlanSelected", "Subscription", subscription.Id, null, plan.Code, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<Result> PersonalUserAsync(CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure(IdentityErrors.InvalidCredentials);
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null || tenant.TenantType != TenantType.Platform)
        {
            return Result.Failure(new Error("license.personal_only", "Personal plans are available on a personal account."));
        }

        return Result.Success();
    }
}
