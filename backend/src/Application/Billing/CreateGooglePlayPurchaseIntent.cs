using FluentValidation;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Application.Billing;

public sealed record CreateGooglePlayPurchaseIntentCommand(Guid PlanId)
    : IRequest<Result<CreateGooglePlayPurchaseIntentResponse>>;

public sealed class CreateGooglePlayPurchaseIntentCommandValidator : AbstractValidator<CreateGooglePlayPurchaseIntentCommand>
{
    public CreateGooglePlayPurchaseIntentCommandValidator()
    {
        RuleFor(command => command.PlanId).NotEmpty();
    }
}

public sealed class CreateGooglePlayPurchaseIntentHandler : IRequestHandler<CreateGooglePlayPurchaseIntentCommand, Result<CreateGooglePlayPurchaseIntentResponse>>
{
    private readonly ICurrentActor _actor;
    private readonly ITenantRepository _tenants;
    private readonly IGooglePlayPurchaseStore _purchases;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly GooglePlayOptions _options;

    public CreateGooglePlayPurchaseIntentHandler(
        ICurrentActor actor,
        ITenantRepository tenants,
        IGooglePlayPurchaseStore purchases,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<GooglePlayOptions> options)
    {
        _actor = actor;
        _tenants = tenants;
        _purchases = purchases;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
    }

    public async Task<Result<CreateGooglePlayPurchaseIntentResponse>> Handle(CreateGooglePlayPurchaseIntentCommand request, CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure<CreateGooglePlayPurchaseIntentResponse>(IdentityErrors.InvalidCredentials);
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null || tenant.TenantType != TenantType.Platform)
        {
            return Result.Failure<CreateGooglePlayPurchaseIntentResponse>(GooglePlayBillingErrors.PersonalOnly);
        }

        var plan = await _purchases.GetPlanAsync(request.PlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null || !GooglePlayPlanRules.IsEligibleForNewPurchase(plan))
        {
            return Result.Failure<CreateGooglePlayPurchaseIntentResponse>(GooglePlayBillingErrors.PlanIneligible);
        }

        var purchaseType = plan.PurchaseType == "Subscription"
            ? GooglePlayPurchaseType.Subscription
            : GooglePlayPurchaseType.OneTime;
        var lifetime = TimeSpan.FromMinutes(Math.Max(5, _options.PurchaseIntentLifetimeMinutes));
        var intent = GooglePlayPurchaseIntent.Create(
            Guid.NewGuid(),
            userId,
            plan.Id,
            plan.GooglePlayProductId!,
            purchaseType,
            _clock.UtcNow.Add(lifetime),
            GooglePlayAccountBinding.ForUser(userId));
        await _purchases.AddIntentAsync(intent, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new CreateGooglePlayPurchaseIntentResponse(
            intent.Id,
            plan.Id,
            plan.Code,
            intent.ProductId,
            intent.PurchaseType.ToString(),
            intent.ExpiresAt,
            intent.Status.ToString()));
    }
}
