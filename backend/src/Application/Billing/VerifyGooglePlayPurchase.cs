using FluentValidation;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Application.Billing;

public sealed record VerifyGooglePlayPurchaseCommand(Guid PurchaseIntentId, string ProductId, string PurchaseToken)
    : IRequest<Result<VerifyGooglePlayPurchaseResponse>>;

public sealed class VerifyGooglePlayPurchaseCommandValidator : AbstractValidator<VerifyGooglePlayPurchaseCommand>
{
    public VerifyGooglePlayPurchaseCommandValidator()
    {
        RuleFor(command => command.PurchaseIntentId).NotEmpty();
        RuleFor(command => command.ProductId).NotEmpty().MaximumLength(128);
        RuleFor(command => command.PurchaseToken).NotEmpty().MaximumLength(2048);
    }
}

public sealed class VerifyGooglePlayPurchaseHandler : IRequestHandler<VerifyGooglePlayPurchaseCommand, Result<VerifyGooglePlayPurchaseResponse>>
{
    private readonly ICurrentActor _actor;
    private readonly ITenantRepository _tenants;
    private readonly ILicenseAdminStore _licenses;
    private readonly IGooglePlayPurchaseStore _purchases;
    private readonly IGooglePlayBillingClient _google;
    private readonly IGooglePlayPurchaseTokenProtector _tokens;
    private readonly IAuditLogRepository _audit;
    private readonly IPermissionCacheInvalidator _cache;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IGooglePlayAcknowledgementQueue _acknowledgements;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;
    private readonly ILogger<VerifyGooglePlayPurchaseHandler> _logger;
    private readonly GooglePlayOptions _options;

    public VerifyGooglePlayPurchaseHandler(
        ICurrentActor actor,
        ITenantRepository tenants,
        ILicenseAdminStore licenses,
        IGooglePlayPurchaseStore purchases,
        IGooglePlayBillingClient google,
        IGooglePlayPurchaseTokenProtector tokens,
        IAuditLogRepository audit,
        IPermissionCacheInvalidator cache,
        IUnitOfWork unitOfWork,
        IGooglePlayAcknowledgementQueue acknowledgements,
        IDateTimeProvider clock,
        IClientContext client,
        ILogger<VerifyGooglePlayPurchaseHandler> logger,
        IOptions<GooglePlayOptions> options)
    {
        _actor = actor;
        _tenants = tenants;
        _licenses = licenses;
        _purchases = purchases;
        _google = google;
        _tokens = tokens;
        _audit = audit;
        _cache = cache;
        _unitOfWork = unitOfWork;
        _acknowledgements = acknowledgements;
        _clock = clock;
        _client = client;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<Result<VerifyGooglePlayPurchaseResponse>> Handle(VerifyGooglePlayPurchaseCommand request, CancellationToken cancellationToken)
    {
        if (!_options.VerificationEnabled)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.VerificationDisabled);
        }

        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(IdentityErrors.InvalidCredentials);
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null || tenant.TenantType != TenantType.Platform)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.PersonalOnly);
        }

        var productId = request.ProductId.Trim();
        var plaintextToken = request.PurchaseToken.Trim();
        var hashCandidates = _tokens.HashCandidates(plaintextToken);
        var existing = await _purchases.GetByAnyTokenHashAsync(hashCandidates.Select(item => item.Hash), cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.UserId != userId)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.TokenClaimed);
        }

        // Only short-circuit when Google already fulfilled this token. Failed/Pending must retry
        // (earlier auth/config failures leave Failed rows that still need entitlement assignment).
        if (existing is not null && IsAlreadyFulfilled(existing.VerificationState))
        {
            var existingPlan = await _licenses.GetPlanAsync(existing.PlanId, cancellationToken).ConfigureAwait(false);
            if (_options.AcknowledgementEnabled
                && existing.AcknowledgementState is GooglePlayAcknowledgementState.Pending or GooglePlayAcknowledgementState.Failed)
            {
                existing.ResetAcknowledgementPending(_clock.UtcNow);
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _acknowledgements.Enqueue(existing.Id, tenantId);
            }

            return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(existing, existingPlan?.Code ?? string.Empty, _clock.UtcNow));
        }

        if (existing is not null
            && existing.VerificationState is GooglePlayVerificationState.Cancelled
                or GooglePlayVerificationState.Expired
                or GooglePlayVerificationState.Revoked)
        {
            var closedPlan = await _licenses.GetPlanAsync(existing.PlanId, cancellationToken).ConfigureAwait(false);
            return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(existing, closedPlan?.Code ?? string.Empty, _clock.UtcNow));
        }

        var intent = await _purchases.GetIntentAsync(request.PurchaseIntentId, cancellationToken).ConfigureAwait(false);
        if (intent is null)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.IntentMissing);
        }

        if (intent.UserId != userId)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.IntentForbidden);
        }

        if (intent.ClaimedPurchaseId is not null || intent.Status == GooglePlayPurchaseIntentStatus.Consumed)
        {
            // Concurrent verify may have finished; return the fulfilled purchase when present.
            if (existing is not null && IsAlreadyFulfilled(existing.VerificationState))
            {
                var fulfilledPlan = await _licenses.GetPlanAsync(existing.PlanId, cancellationToken).ConfigureAwait(false);
                return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(existing, fulfilledPlan?.Code ?? string.Empty, _clock.UtcNow));
            }

            var claimed = await _purchases.GetByIdAsync(intent.ClaimedPurchaseId ?? Guid.Empty, cancellationToken).ConfigureAwait(false);
            if (claimed is not null && claimed.UserId == userId && IsAlreadyFulfilled(claimed.VerificationState))
            {
                var claimedPlan = await _licenses.GetPlanAsync(claimed.PlanId, cancellationToken).ConfigureAwait(false);
                return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(claimed, claimedPlan?.Code ?? string.Empty, _clock.UtcNow));
            }

            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.IntentClaimed);
        }

        var currentHash = _tokens.Hash(plaintextToken);
        if (!intent.MatchesBoundToken(currentHash.Hash))
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.RestoreTokenUnbound);
        }

        var createdGrace = TimeSpan.FromHours(Math.Max(0, _options.PurchaseIntentCreatedGraceHours));
        intent.MarkExpiredIfStale(_clock.UtcNow, createdGrace);
        if (!intent.AllowsVerification(_clock.UtcNow, createdGrace))
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.IntentExpired);
        }

        if (!string.Equals(intent.ProductId, productId, StringComparison.Ordinal))
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.IntentProductMismatch);
        }

        var plan = await _purchases.GetPlanAsync(intent.PlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null || !GooglePlayPlanRules.IsFulfillable(plan) || !intent.PlanEligibleAtCreation)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.MappingMissing);
        }

        if (!string.Equals(plan.GooglePlayProductId, productId, StringComparison.Ordinal))
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.ProductMismatch);
        }

        var pendingExtension = TimeSpan.FromHours(Math.Max(1, _options.PurchaseIntentPendingExtensionHours));
        GooglePlayPurchase purchase;
        if (existing is not null)
        {
            purchase = existing;
        }
        else
        {
            var candidate = GooglePlayPurchase.Create(
                Guid.NewGuid(),
                userId,
                plan.Id,
                intent.Id,
                productId,
                _tokens.Protect(plaintextToken),
                currentHash.Hash,
                currentHash.Version,
                intent.PurchaseType,
                plan.GooglePlayBasePlanId,
                plan.IsConsumable,
                _clock.UtcNow);
            purchase = await _purchases.EnsurePurchaseRowAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (IsAlreadyFulfilled(purchase.VerificationState))
            {
                return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(purchase, plan.Code, _clock.UtcNow));
            }
        }

        try
        {
            var verified = intent.PurchaseType == GooglePlayPurchaseType.Subscription
                ? await GooglePlayPurchaseFulfillment.VerifySubscriptionAsync(purchase, intent, plan, plaintextToken, _google, _purchases, _licenses, _clock, _logger, pendingExtension, cancellationToken).ConfigureAwait(false)
                : await GooglePlayPurchaseFulfillment.VerifyOneTimeAsync(purchase, intent, plan, plaintextToken, _google, _purchases, _licenses, _clock, pendingExtension, cancellationToken).ConfigureAwait(false);
            if (verified.IsFailure)
            {
                await SaveIgnoringLostRaceAsync(cancellationToken).ConfigureAwait(false);
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(verified.Error);
            }
        }
        catch (GooglePlayBillingException exception)
        {
            purchase.MarkFailed(_clock.UtcNow);
            await SaveIgnoringLostRaceAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(
                exception.Unavailable ? GooglePlayBillingErrors.GoogleUnavailable : new Error("billing.google_rejected", exception.Message));
        }

        await _audit.AddAsync(
            AuditLog.Create(Guid.NewGuid(), tenantId, userId, "GooglePlayPurchaseVerified", "GooglePlayPurchase", purchase.Id, null, plan.Code, _client.IpAddress, _client.UserAgent, _clock.UtcNow),
            cancellationToken).ConfigureAwait(false);
        _cache.ScheduleFeatures(tenantId);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            // Duplicate purchase callbacks often race on Subscription/Intent rowversions after the first
            // request already assigned the plan. Treat a fulfilled purchase as success.
            var raced = await ResolveFulfilledPurchaseAsync(userId, hashCandidates.Select(item => item.Hash), plan, cancellationToken).ConfigureAwait(false);
            if (raced is not null)
            {
                if (_options.AcknowledgementEnabled
                    && raced.AcknowledgementState is GooglePlayAcknowledgementState.Pending or GooglePlayAcknowledgementState.Failed)
                {
                    _acknowledgements.Enqueue(raced.Id, tenantId);
                }

                return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(raced, plan.Code, _clock.UtcNow));
            }

            throw;
        }

        if (_options.AcknowledgementEnabled
            && purchase.AcknowledgementState == GooglePlayAcknowledgementState.Pending)
        {
            _acknowledgements.Enqueue(purchase.Id, tenantId);
        }

        return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(purchase, plan.Code, _clock.UtcNow));
    }

    private async Task SaveIgnoringLostRaceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            _logger.LogInformation("Ignored concurrency conflict while persisting a non-success Google Play verify outcome");
        }
    }

    private async Task<GooglePlayPurchase?> ResolveFulfilledPurchaseAsync(
        Guid userId,
        IEnumerable<string> tokenHashes,
        PlanDefinition plan,
        CancellationToken cancellationToken)
    {
        var latest = await _purchases.GetByAnyTokenHashAsync(tokenHashes, cancellationToken).ConfigureAwait(false);
        if (latest is not null && latest.UserId == userId && IsAlreadyFulfilled(latest.VerificationState))
        {
            return latest;
        }

        var subscription = await _licenses.GetActiveUserSubscriptionAsync(userId, cancellationToken).ConfigureAwait(false);
        if (subscription is not null && subscription.PlanId == plan.Id && latest is not null && latest.UserId == userId)
        {
            return latest;
        }

        return null;
    }

    private static bool IsAlreadyFulfilled(GooglePlayVerificationState state) =>
        state is GooglePlayVerificationState.Verified
            or GooglePlayVerificationState.AcknowledgementPending
            or GooglePlayVerificationState.Acknowledged
            or GooglePlayVerificationState.Consumed;
}
