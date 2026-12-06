using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using Microsoft.Extensions.Logging;

namespace LifeFitAI.Application.Billing;

internal static class GooglePlayPurchaseFulfillment
{
    public static async Task<Result> VerifyOneTimeAsync(
        GooglePlayPurchase purchase,
        GooglePlayPurchaseIntent intent,
        PlanDefinition plan,
        string plaintextToken,
        IGooglePlayBillingClient google,
        IGooglePlayPurchaseStore purchases,
        ILicenseAdminStore licenses,
        IDateTimeProvider clock,
        TimeSpan pendingExtension,
        CancellationToken cancellationToken)
    {
        var response = await google.GetProductPurchaseAsync(purchase.ProductId, plaintextToken, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(response.ProductId, purchase.ProductId, StringComparison.Ordinal))
        {
            purchase.MarkFailed(clock.UtcNow);
            return Result.Failure(GooglePlayBillingErrors.ProductMismatch);
        }

        if (!intent.MatchesObfuscatedAccount(response.ObfuscatedExternalAccountId))
        {
            purchase.MarkFailed(clock.UtcNow);
            return Result.Failure(GooglePlayBillingErrors.AccountMismatch);
        }

        if (string.Equals(response.PurchaseState, "PENDING", StringComparison.OrdinalIgnoreCase)
            || string.Equals(response.PurchaseState, "PURCHASE_STATE_PENDING", StringComparison.OrdinalIgnoreCase))
        {
            purchase.MarkPending(response.PurchaseState, null, clock.UtcNow);
            intent.MarkPendingPayment(clock.UtcNow, pendingExtension);
            await AddTransactionAsync(purchase, purchases, "Pending", response.OrderId, response.PurchasedAtUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
            return Result.Failure(GooglePlayBillingErrors.PurchasePending);
        }

        if (string.Equals(response.PurchaseState, "CANCELLED", StringComparison.OrdinalIgnoreCase)
            || string.Equals(response.PurchaseState, "PURCHASE_STATE_CANCELED", StringComparison.OrdinalIgnoreCase)
            || string.Equals(response.PurchaseState, "CANCELED", StringComparison.OrdinalIgnoreCase))
        {
            purchase.MarkCancelled(response.PurchaseState, null, clock.UtcNow);
            await AddTransactionAsync(purchase, purchases, "Cancelled", response.OrderId, response.PurchasedAtUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
            return Result.Failure(GooglePlayBillingErrors.PurchaseCancelled);
        }

        if (!string.Equals(response.PurchaseState, "PURCHASED", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(response.PurchaseState, "PURCHASE_STATE_PURCHASED", StringComparison.OrdinalIgnoreCase))
        {
            purchase.MarkFailed(clock.UtcNow);
            return Result.Failure(new Error("billing.purchase_state", $"Unsupported purchase state '{response.PurchaseState}'."));
        }

        if (response.PurchasedAtUtc is null)
        {
            purchase.SetPurchaseTimestampSource(GooglePlayTimestampSources.Missing);
            purchase.MarkReconciliationFailed(response.PurchaseState, null, clock.UtcNow);
            await AddTransactionAsync(purchase, purchases, "ReconciliationFailed", response.OrderId, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            return Result.Failure(GooglePlayBillingErrors.ReconciliationFailed);
        }

        var purchasedAt = response.PurchasedAtUtc.Value;
        DateTime? expiresAt = plan.ValidityDays is > 0 ? purchasedAt.AddDays(plan.ValidityDays.Value) : null;
        var alreadyAcknowledged = response.AcknowledgementState.Contains("ACKNOWLEDGED", StringComparison.OrdinalIgnoreCase);
        purchase.ApplyVerified(
            response.PurchaseState,
            null,
            response.OrderId,
            purchasedAt,
            expiresAt,
            null,
            response.IsTestPurchase,
            requiresAcknowledgement: !alreadyAcknowledged,
            GooglePlayTimestampSources.GoogleCompletionTime,
            clock.UtcNow);
        await AssignSubscriptionAsync(purchase, plan, expiresAt, licenses, clock, cancellationToken).ConfigureAwait(false);
        intent.MarkConsumed(purchase.Id);
        await AddTransactionAsync(purchase, purchases, "Verified", response.OrderId, purchasedAt, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public static async Task<Result> VerifySubscriptionAsync(
        GooglePlayPurchase purchase,
        GooglePlayPurchaseIntent intent,
        PlanDefinition plan,
        string plaintextToken,
        IGooglePlayBillingClient google,
        IGooglePlayPurchaseStore purchases,
        ILicenseAdminStore licenses,
        IDateTimeProvider clock,
        ILogger logger,
        TimeSpan pendingExtension,
        CancellationToken cancellationToken)
    {
        var response = await google.GetSubscriptionPurchaseAsync(purchase.ProductId, plan.GooglePlayBasePlanId, plaintextToken, cancellationToken).ConfigureAwait(false);
        if (!response.MatchedLineItem || !string.Equals(response.ProductId, purchase.ProductId, StringComparison.Ordinal))
        {
            purchase.MarkFailed(clock.UtcNow);
            return Result.Failure(GooglePlayBillingErrors.ProductMismatch);
        }

        if (!string.IsNullOrWhiteSpace(plan.GooglePlayBasePlanId)
            && !string.Equals(response.BasePlanId, plan.GooglePlayBasePlanId, StringComparison.Ordinal))
        {
            purchase.MarkFailed(clock.UtcNow);
            return Result.Failure(GooglePlayBillingErrors.BasePlanMismatch);
        }

        if (!intent.MatchesObfuscatedAccount(response.ObfuscatedExternalAccountId))
        {
            purchase.MarkFailed(clock.UtcNow);
            return Result.Failure(GooglePlayBillingErrors.AccountMismatch);
        }

        var decision = GooglePlaySubscriptionAccess.Evaluate(response.SubscriptionState, response.ExpiryTimeUtc, clock.UtcNow);
        if (decision == GooglePlaySubscriptionAccessDecision.DenyPending)
        {
            purchase.MarkPending(response.SubscriptionState, response.SubscriptionState, clock.UtcNow);
            intent.MarkPendingPayment(clock.UtcNow, pendingExtension);
            await AddTransactionAsync(purchase, purchases, "Pending", response.OrderId, response.StartTimeUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
            return Result.Failure(GooglePlayBillingErrors.PurchasePending);
        }

        if (decision == GooglePlaySubscriptionAccessDecision.ReconciliationFailed)
        {
            purchase.MarkReconciliationFailed(response.SubscriptionState, response.SubscriptionState, clock.UtcNow);
            await AddTransactionAsync(purchase, purchases, "ReconciliationFailed", response.OrderId, response.StartTimeUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
            logger.LogWarning(
                "Google Play subscription reconciliation failed for purchase {PurchaseId} state {State} expiryPresent {ExpiryPresent}",
                purchase.Id,
                response.SubscriptionState,
                response.ExpiryTimeUtc.HasValue);
            return Result.Failure(GooglePlayBillingErrors.ReconciliationFailed);
        }

        if (decision is GooglePlaySubscriptionAccessDecision.DenyExpired)
        {
            purchase.MarkExpired(clock.UtcNow);
            await AddTransactionAsync(purchase, purchases, "Expired", response.OrderId, response.ExpiryTimeUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
            return Result.Failure(GooglePlayBillingErrors.PurchaseExpired);
        }

        if (decision is GooglePlaySubscriptionAccessDecision.DenyInactive or GooglePlaySubscriptionAccessDecision.DenyCancelled)
        {
            purchase.MarkCancelled(response.SubscriptionState, response.SubscriptionState, clock.UtcNow);
            await AddTransactionAsync(purchase, purchases, "Inactive", response.OrderId, response.StartTimeUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
            return Result.Failure(GooglePlayBillingErrors.PurchaseCancelled);
        }

        var alreadyAcknowledged = response.AcknowledgementState.Contains("ACKNOWLEDGED", StringComparison.OrdinalIgnoreCase);
        purchase.ApplyVerified(
            response.SubscriptionState,
            response.SubscriptionState,
            response.OrderId,
            response.StartTimeUtc,
            response.ExpiryTimeUtc,
            response.AutoRenewing,
            response.IsTestPurchase,
            requiresAcknowledgement: !alreadyAcknowledged,
            GooglePlayTimestampSources.GoogleSubscriptionStart,
            clock.UtcNow);
        await AssignSubscriptionAsync(purchase, plan, response.ExpiryTimeUtc, licenses, clock, cancellationToken).ConfigureAwait(false);
        intent.MarkConsumed(purchase.Id);
        await AddTransactionAsync(purchase, purchases, "Verified", response.OrderId, response.StartTimeUtc ?? clock.UtcNow, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public static VerifyGooglePlayPurchaseResponse ToResponse(GooglePlayPurchase purchase, string planCode, DateTime utcNow) =>
        new(
            purchase.Id,
            purchase.PlanId,
            planCode,
            purchase.PurchaseType.ToString(),
            purchase.VerificationState.ToString(),
            purchase.GooglePurchaseState,
            purchase.GoogleSubscriptionState,
            purchase.ExpiresAt,
            purchase.EntitlementActive(utcNow),
            purchase.SubscriptionId,
            purchase.PurchaseIntentId);

    private static async Task AssignSubscriptionAsync(
        GooglePlayPurchase purchase,
        PlanDefinition plan,
        DateTime? expiresAt,
        ILicenseAdminStore licenses,
        IDateTimeProvider clock,
        CancellationToken cancellationToken)
    {
        var subscription = await licenses.GetActiveUserSubscriptionAsync(purchase.UserId, cancellationToken).ConfigureAwait(false);
        if (subscription is null)
        {
            subscription = Subscription.ForUser(Guid.NewGuid(), purchase.UserId, plan.Id, clock.UtcNow, plan.BaseCapacity, expiresAt);
            await licenses.AddSubscriptionAsync(subscription, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            subscription.ChangePlan(plan.Id);
            subscription.SetSeats(plan.BaseCapacity);
            subscription.SetExpiresAt(expiresAt);
        }

        purchase.AttachSubscription(subscription.Id);
    }

    private static async Task AddTransactionAsync(
        GooglePlayPurchase purchase,
        IGooglePlayPurchaseStore purchases,
        string status,
        string? orderId,
        DateTime at,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(orderId)
            && await purchases.TransactionExistsAsync(purchase.Id, orderId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        await purchases.AddTransactionAsync(
            GooglePlayTransaction.Create(Guid.NewGuid(), purchase.Id, purchase.UserId, purchase.ProductId, "Verification", orderId, at, status),
            cancellationToken).ConfigureAwait(false);
    }
}
