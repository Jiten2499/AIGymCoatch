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

public sealed record RestoreGooglePlayPurchaseCommand(string ProductId, string PurchaseToken)
    : IRequest<Result<VerifyGooglePlayPurchaseResponse>>;

public sealed class RestoreGooglePlayPurchaseCommandValidator : AbstractValidator<RestoreGooglePlayPurchaseCommand>
{
    public RestoreGooglePlayPurchaseCommandValidator()
    {
        RuleFor(command => command.ProductId).NotEmpty().MaximumLength(128);
        RuleFor(command => command.PurchaseToken).NotEmpty().MaximumLength(2048);
    }
}

/// <summary>
/// Reconciles a device-owned Google Play purchase with the authenticated member.
/// Google Play is authoritative for product id, purchase state, and obfuscated account binding.
/// Restore intents may fulfill historical purchases against fulfillable inactive plans.
/// </summary>
public sealed class RestoreGooglePlayPurchaseHandler : IRequestHandler<RestoreGooglePlayPurchaseCommand, Result<VerifyGooglePlayPurchaseResponse>>
{
    private readonly ICurrentActor _actor;
    private readonly ITenantRepository _tenants;
    private readonly ILicenseAdminStore _licenses;
    private readonly IGooglePlayPurchaseStore _purchases;
    private readonly IGooglePlayBillingClient _google;
    private readonly IGooglePlayPurchaseTokenProtector _tokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ISender _sender;
    private readonly GooglePlayOptions _options;

    public RestoreGooglePlayPurchaseHandler(
        ICurrentActor actor,
        ITenantRepository tenants,
        ILicenseAdminStore licenses,
        IGooglePlayPurchaseStore purchases,
        IGooglePlayBillingClient google,
        IGooglePlayPurchaseTokenProtector tokens,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ISender sender,
        IOptions<GooglePlayOptions> options)
    {
        _actor = actor;
        _tenants = tenants;
        _licenses = licenses;
        _purchases = purchases;
        _google = google;
        _tokens = tokens;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _sender = sender;
        _options = options.Value;
    }

    public async Task<Result<VerifyGooglePlayPurchaseResponse>> Handle(RestoreGooglePlayPurchaseCommand request, CancellationToken cancellationToken)
    {
        if (!_options.VerificationEnabled)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.VerificationDisabled);
        }

        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(IdentityErrors.InvalidCredentials);
        }

        var tenant = await _tenants.GetAsync(_actor.TenantId.Value, cancellationToken).ConfigureAwait(false);
        if (tenant is null || tenant.TenantType != TenantType.Platform)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.PersonalOnly);
        }

        var productHint = request.ProductId.Trim();
        var plaintextToken = request.PurchaseToken.Trim();
        var currentHash = _tokens.Hash(plaintextToken);
        var hashCandidates = _tokens.HashCandidates(plaintextToken);
        var existing = await _purchases.GetByAnyTokenHashAsync(hashCandidates.Select(item => item.Hash), cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.UserId != userId)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.TokenClaimed);
        }

        if (existing is not null && existing.VerificationState != GooglePlayVerificationState.Pending)
        {
            var existingPlan = await _licenses.GetPlanAsync(existing.PlanId, cancellationToken).ConfigureAwait(false);
            return Result.Success(GooglePlayPurchaseFulfillment.ToResponse(existing, existingPlan?.Code ?? string.Empty, _clock.UtcNow));
        }

        GooglePlayPurchaseProbeResult probe;
        try
        {
            var lookedUp = await _google.ProbePurchaseTokenAsync(productHint, plaintextToken, cancellationToken).ConfigureAwait(false);
            if (lookedUp is null || string.IsNullOrWhiteSpace(lookedUp.ProductId))
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.MappingMissing);
            }

            probe = lookedUp;
        }
        catch (GooglePlayBillingException exception)
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(
                exception.Unavailable ? GooglePlayBillingErrors.GoogleUnavailable : new Error("billing.google_rejected", exception.Message));
        }

        // Package name is taken from server configuration in the Google client path — never from the client.
        var googleProductId = probe.ProductId.Trim();
        if (!string.IsNullOrWhiteSpace(productHint)
            && !string.Equals(productHint, googleProductId, StringComparison.Ordinal))
        {
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.ProductMismatch);
        }

        if (probe.PurchaseType == GooglePlayPurchaseType.Subscription)
        {
            var decision = GooglePlaySubscriptionAccess.Evaluate(probe.State, probe.ExpiryTimeUtc, _clock.UtcNow);
            if (decision == GooglePlaySubscriptionAccessDecision.DenyPending)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.PurchasePending);
            }

            if (decision == GooglePlaySubscriptionAccessDecision.DenyExpired)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.PurchaseExpired);
            }

            if (decision is GooglePlaySubscriptionAccessDecision.DenyInactive or GooglePlaySubscriptionAccessDecision.DenyCancelled)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.PurchaseCancelled);
            }

            if (decision == GooglePlaySubscriptionAccessDecision.ReconciliationFailed || decision != GooglePlaySubscriptionAccessDecision.Grant)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.ReconciliationFailed);
            }
        }
        else
        {
            if (probe.IsPending)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.PurchasePending);
            }

            if (!probe.IsActivePurchase)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(
                    probe.State.Contains("CANCEL", StringComparison.OrdinalIgnoreCase)
                        ? GooglePlayBillingErrors.PurchaseCancelled
                        : GooglePlayBillingErrors.ReconciliationFailed);
            }
        }

        var expectedAccount = GooglePlayAccountBinding.ForUser(userId);
        if (!string.IsNullOrWhiteSpace(probe.ObfuscatedExternalAccountId))
        {
            if (!string.Equals(probe.ObfuscatedExternalAccountId.Trim(), expectedAccount, StringComparison.Ordinal))
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.AccountMismatch);
            }
        }
        else if (existing is null)
        {
            // Unknown historical token with no Google account binding — do not auto-assign ownership.
            // Existing same-member purchase records are still restorable above / via linked intent.
            return Result.Failure<VerifyGooglePlayPurchaseResponse>(GooglePlayBillingErrors.RestoreOwnershipUnproven);
        }

        Guid intentId;
        if (existing?.PurchaseIntentId is Guid linkedIntentId)
        {
            var linked = await _purchases.GetIntentAsync(linkedIntentId, cancellationToken).ConfigureAwait(false);
            var createdGrace = TimeSpan.FromHours(Math.Max(0, _options.PurchaseIntentCreatedGraceHours));
            if (linked is not null
                && linked.UserId == userId
                && linked.MatchesBoundToken(currentHash.Hash)
                && linked.AllowsVerification(_clock.UtcNow, createdGrace))
            {
                intentId = linked.Id;
            }
            else
            {
                var created = await CreateBoundRestoreIntentAsync(
                    userId,
                    googleProductId,
                    probe,
                    currentHash,
                    expectedAccount,
                    cancellationToken).ConfigureAwait(false);
                if (created.IsFailure)
                {
                    return Result.Failure<VerifyGooglePlayPurchaseResponse>(created.Error);
                }

                intentId = created.Value;
            }
        }
        else
        {
            var created = await CreateBoundRestoreIntentAsync(
                userId,
                googleProductId,
                probe,
                currentHash,
                expectedAccount,
                cancellationToken).ConfigureAwait(false);
            if (created.IsFailure)
            {
                return Result.Failure<VerifyGooglePlayPurchaseResponse>(created.Error);
            }

            intentId = created.Value;
        }

        return await _sender.Send(new VerifyGooglePlayPurchaseCommand(intentId, googleProductId, plaintextToken), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Guid>> CreateBoundRestoreIntentAsync(
        Guid userId,
        string googleProductId,
        GooglePlayPurchaseProbeResult probe,
        GooglePlayTokenHash tokenHash,
        string expectedAccount,
        CancellationToken cancellationToken)
    {
        var plan = await _purchases.GetPlanByProductIdForFulfillmentAsync(googleProductId, cancellationToken).ConfigureAwait(false);
        if (plan is null || !GooglePlayPlanRules.IsFulfillable(plan))
        {
            return Result.Failure<Guid>(GooglePlayBillingErrors.MappingMissing);
        }

        if (probe.PurchaseType == GooglePlayPurchaseType.Subscription
            && !string.IsNullOrWhiteSpace(plan.GooglePlayBasePlanId)
            && !string.IsNullOrWhiteSpace(probe.BasePlanId)
            && !string.Equals(plan.GooglePlayBasePlanId, probe.BasePlanId, StringComparison.Ordinal))
        {
            return Result.Failure<Guid>(GooglePlayBillingErrors.BasePlanMismatch);
        }

        // Restore may fulfill historical purchases for inactive-but-fulfillable plans.
        // New checkout still requires IsEligibleForNewPurchase via the intent endpoint.
        var purchaseType = plan.PurchaseType == "Subscription"
            ? GooglePlayPurchaseType.Subscription
            : GooglePlayPurchaseType.OneTime;
        if (purchaseType != probe.PurchaseType)
        {
            return Result.Failure<Guid>(GooglePlayBillingErrors.ProductMismatch);
        }

        var lifetime = TimeSpan.FromMinutes(Math.Max(5, _options.PurchaseIntentLifetimeMinutes));
        var intent = GooglePlayPurchaseIntent.CreateRestore(
            Guid.NewGuid(),
            userId,
            plan.Id,
            plan.GooglePlayProductId!,
            purchaseType,
            _clock.UtcNow.Add(lifetime),
            tokenHash.Hash,
            tokenHash.Version,
            expectedAccount,
            probe.OrderId);
        await _purchases.AddIntentAsync(intent, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(intent.Id);
    }
}
