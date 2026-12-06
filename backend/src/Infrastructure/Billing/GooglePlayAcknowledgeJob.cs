using Hangfire;
using Hangfire.Server;
using LifeFitAI.Application.Billing;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform.BackgroundJobs;
using LifeFitAI.Domain.Billing;
using LifeFitAI.SharedKernel.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Infrastructure.Billing;

public sealed class GooglePlayAcknowledgeJob
{
    public const int MaxAttempts = 8;

    private readonly IGooglePlayPurchaseStore _purchases;
    private readonly ILicenseAdminStore _licenses;
    private readonly IGooglePlayBillingClient _google;
    private readonly IGooglePlayPurchaseTokenProtector _tokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly GooglePlayOptions _options;
    private readonly ILogger<GooglePlayAcknowledgeJob> _logger;

    public GooglePlayAcknowledgeJob(
        IGooglePlayPurchaseStore purchases,
        ILicenseAdminStore licenses,
        IGooglePlayBillingClient google,
        IGooglePlayPurchaseTokenProtector tokens,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<GooglePlayOptions> options,
        ILogger<GooglePlayAcknowledgeJob> logger)
    {
        _purchases = purchases;
        _licenses = licenses;
        _google = google;
        _tokens = tokens;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = MaxAttempts, DelaysInSeconds = [30, 60, 120, 300, 600, 900, 1800, 3600])]
    public async Task RunAsync(Guid purchaseId, PerformContext? context = null)
    {
        if (!_options.AcknowledgementEnabled)
        {
            return;
        }

        var purchase = await _purchases.GetByIdAsync(purchaseId, CancellationToken.None).ConfigureAwait(false);
        if (purchase is null)
        {
            return;
        }

        // Never acknowledge pending/cancelled/failed verifications.
        if (purchase.VerificationState is GooglePlayVerificationState.Pending
            or GooglePlayVerificationState.Cancelled
            or GooglePlayVerificationState.Failed
            or GooglePlayVerificationState.Expired
            or GooglePlayVerificationState.Revoked)
        {
            return;
        }

        // Already finalized — idempotent no-op.
        if (purchase.AcknowledgementState is GooglePlayAcknowledgementState.Acknowledged
            or GooglePlayAcknowledgementState.NotRequired
            || purchase.VerificationState is GooglePlayVerificationState.Acknowledged
            or GooglePlayVerificationState.Consumed)
        {
            return;
        }

        if (purchase.AcknowledgementState != GooglePlayAcknowledgementState.Pending)
        {
            return;
        }

        var plaintext = _tokens.Unprotect(purchase.PurchaseToken);
        if (string.IsNullOrWhiteSpace(plaintext))
        {
            purchase.MarkAcknowledgementFailed(_clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            _logger.LogWarning("Google Play acknowledgement could not decrypt token for purchase {PurchaseId}", purchaseId);
            return;
        }

        try
        {
            if (purchase.PurchaseType == GooglePlayPurchaseType.Subscription)
            {
                await _google.AcknowledgeSubscriptionAsync(purchase.ProductId, plaintext, CancellationToken.None).ConfigureAwait(false);
                purchase.MarkAcknowledged(_clock.UtcNow);
            }
            else
            {
                var plan = await _licenses.GetPlanAsync(purchase.PlanId, CancellationToken.None).ConfigureAwait(false);
                var consume = plan?.IsConsumable == true || purchase.ConsumptionState == GooglePlayConsumptionState.NotConsumed;
                if (consume)
                {
                    await _google.ConsumeProductAsync(purchase.ProductId, plaintext, CancellationToken.None).ConfigureAwait(false);
                    purchase.MarkConsumed(_clock.UtcNow);
                }
                else
                {
                    await _google.AcknowledgeProductAsync(purchase.ProductId, plaintext, CancellationToken.None).ConfigureAwait(false);
                    purchase.MarkAcknowledged(_clock.UtcNow);
                }
            }

            await _unitOfWork.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            _logger.LogInformation(
                "Google Play acknowledgement completed for purchase {PurchaseId} state={State}",
                purchaseId,
                purchase.AcknowledgementState);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var retryCount = context?.GetJobParameter<int>("RetryCount") ?? 0;
            var finalAttempt = retryCount >= MaxAttempts - 1;
            if (finalAttempt)
            {
                purchase.MarkAcknowledgementFailed(_clock.UtcNow);
                await _unitOfWork.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                _logger.LogError(exception, "Google Play acknowledgement permanently failed for purchase {PurchaseId}", purchaseId);
            }
            else
            {
                // Keep AcknowledgementState=Pending so Hangfire retries remain effective.
                _logger.LogWarning(
                    exception,
                    "Google Play acknowledgement failed for purchase {PurchaseId}; retry {Retry}/{Max}",
                    purchaseId,
                    retryCount + 1,
                    MaxAttempts);
            }

            throw;
        }
    }
}

public sealed class GooglePlayAcknowledgementQueue : IGooglePlayAcknowledgementQueue
{
    private readonly IBackgroundJobScheduler _scheduler;

    public GooglePlayAcknowledgementQueue(IBackgroundJobScheduler scheduler) => _scheduler = scheduler;

    public void Enqueue(Guid purchaseId, Guid tenantId)
    {
        _scheduler.Schedule<GooglePlayAcknowledgeJob>(
            new BackgroundJobMetadata("GooglePlay.Acknowledge", "default", tenantId, null, "GooglePlayPurchase", purchaseId.ToString("D"), null),
            job => job.RunAsync(purchaseId, null),
            DateTime.UtcNow);
    }
}
