using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using LifeFitAI.Application.Billing;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Billing;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.SharedKernel.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Billing;

public sealed class VerifyGooglePlayPurchaseTests
{
    private readonly Guid _platformTenant = PlatformConstants.PlatformTenantId;
    private readonly Guid _userId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa01");
    private readonly Guid _otherUserId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa02");
    private readonly DateTime _now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
    private readonly FakeTokens _tokens = new();

    [Fact]
    public async Task PurchaseIntent_CreatedWhilePlanActive()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);

        var result = await IntentHandler(db).Handle(new CreateGooglePlayPurchaseIntentCommand(plan.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProductId.Should().Be("growfit_pro");
        result.Value.Status.Should().Be("Created");
        (await db.GooglePlayPurchaseIntents.SingleAsync()).PlanEligibleAtCreation.Should().BeTrue();
    }

    [Fact]
    public async Task PurchaseIntent_RejectedForInactivePlan()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        plan.Deactivate();
        await db.SaveChangesAsync();

        var result = await IntentHandler(db).Handle(new CreateGooglePlayPurchaseIntentCommand(plan.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.plan_ineligible");
    }

    [Fact]
    public async Task PurchaseIntent_RejectedForUnpublishedPlan()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_hidden", 10, false);
        plan.ConfigureCatalogue(false, null, null, null, false, "OneTime", "growfit_hidden", null, 10, null, null, false);
        await db.SaveChangesAsync();

        var result = await IntentHandler(db).Handle(new CreateGooglePlayPurchaseIntentCommand(plan.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.plan_ineligible");
        GooglePlayPlanRules.IsEligibleForNewPurchase(plan).Should().BeFalse();
    }

    [Fact]
    public async Task PlanDeactivatedAfterIntent_StillVerifies()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        plan.Deactivate();
        await db.SaveChangesAsync();
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-ok", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_pro", _now.AddHours(-1)));

        var result = await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-ok"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.EntitlementActive.Should().BeTrue();
        GooglePlayPlanRules.IsEligibleForNewPurchase(plan).Should().BeFalse();
    }

    [Fact]
    public async Task DelayedVerification_UsesPurchaseCompletionTime()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_10day", 10, true);
        var intent = await CreateIntentAsync(db, plan);
        var completedAt = _now.AddDays(-5);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_10day", "token-delayed", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_10day", completedAt));

        var result = await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_10day", "token-delayed"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ExpiresAt.Should().Be(completedAt.AddDays(10));
        (await db.GooglePlayPurchases.SingleAsync()).PurchaseTimestampSource.Should().Be(GooglePlayTimestampSources.GoogleCompletionTime);
    }

    [Fact]
    public async Task MissingPurchaseCompletionTime_FlagsReconciliation()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-missing-time", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_pro", null));

        var result = await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-missing-time"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.reconciliation_failed");
        var purchase = await db.GooglePlayPurchases.SingleAsync();
        purchase.PurchaseTimestampSource.Should().Be(GooglePlayTimestampSources.Missing);
        purchase.VerificationState.Should().Be(GooglePlayVerificationState.Failed);
    }

    [Fact]
    public async Task FailedPurchase_RetriesAndAssignsEntitlement()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var hash = _tokens.Hash("token-retry");
        var failed = GooglePlayPurchase.Create(
            Guid.NewGuid(),
            _userId,
            plan.Id,
            intent.Id,
            "growfit_pro",
            _tokens.Protect("token-retry"),
            hash.Hash,
            hash.Version,
            GooglePlayPurchaseType.OneTime,
            null,
            false,
            _now.AddMinutes(-5));
        failed.MarkFailed(_now.AddMinutes(-4));
        db.GooglePlayPurchases.Add(failed);
        await db.SaveChangesAsync();

        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-retry", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_pro", _now.AddHours(-1)));

        var result = await VerifyHandler(db, google)
            .Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-retry"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.EntitlementActive.Should().BeTrue();
        (await db.GooglePlayPurchases.SingleAsync()).VerificationState.Should().Be(GooglePlayVerificationState.AcknowledgementPending);
        (await db.Subscriptions.CountAsync(item => item.UserId == _userId && item.Status == SubscriptionStatus.Active)).Should().Be(1);
    }

    [Fact]
    public async Task IntentBelongingToAnotherMember_IsRejected()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        db.Users.Add(UserAccount.Create(_otherUserId, _platformTenant, "other@example.com", null, "hash", "salt", "Other", "User"));
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = GooglePlayPurchaseIntent.Create(Guid.NewGuid(), _otherUserId, plan.Id, "growfit_pro", GooglePlayPurchaseType.OneTime, _now.AddHours(1));
        db.GooglePlayPurchaseIntents.Add(intent);
        await db.SaveChangesAsync();

        var result = await VerifyHandler(db, Substitute.For<IGooglePlayBillingClient>())
            .Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-x"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.intent_forbidden");
    }

    [Fact]
    public async Task IntentAndGoogleProductMismatch_IsRejected()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);

        var result = await VerifyHandler(db, Substitute.For<IGooglePlayBillingClient>())
            .Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "other_product", "token-x"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.intent_product_mismatch");
    }

    [Fact]
    public async Task BasePlanMismatch_IsRejected()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedSubscriptionPlan(db, "growfit_sub", "monthly");
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetSubscriptionPurchaseAsync("growfit_sub", "monthly", "token-base", Arg.Any<CancellationToken>())
            .Returns(Sub("SUBSCRIPTION_STATE_ACTIVE", "growfit_sub", "yearly", _now.AddDays(30)));

        var result = await VerifyHandler(db, google)
            .Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_sub", "token-base"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.base_plan_mismatch");
        (await db.Subscriptions.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task DuplicateIntentProcessing_IsIdempotentOnToken()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-dup", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_pro", _now, "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED"));
        var handler = VerifyHandler(db, google);

        var first = await handler.Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-dup"), CancellationToken.None);
        var second = await handler.Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-dup"), CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.PurchaseId.Should().Be(first.Value.PurchaseId);
        (await db.GooglePlayPurchases.CountAsync()).Should().Be(1);
        await google.Received(1).GetProductPurchaseAsync("growfit_pro", "token-dup", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PendingPurchase_GrantsNoEntitlementAndIsNotAcknowledged()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-pending-only", Arg.Any<CancellationToken>())
            .Returns(OneTime("PENDING", "growfit_pro", null));
        var queue = Substitute.For<IGooglePlayAcknowledgementQueue>();

        var pending = await VerifyHandler(db, google, queue)
            .Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-pending-only"), CancellationToken.None);

        pending.IsFailure.Should().BeTrue();
        pending.Error.Code.Should().Be("billing.purchase_pending");
        (await db.Subscriptions.CountAsync()).Should().Be(0);
        var purchase = await db.GooglePlayPurchases.SingleAsync();
        purchase.VerificationState.Should().Be(GooglePlayVerificationState.Pending);
        purchase.EntitlementActive(_now).Should().BeFalse();
        queue.DidNotReceive().Enqueue(Arg.Any<Guid>(), Arg.Any<Guid>());
        await google.DidNotReceive().AcknowledgeProductAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await google.DidNotReceive().ConsumeProductAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PendingPurchase_CompletesOnLaterVerification()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-pending", Arg.Any<CancellationToken>())
            .Returns(
                OneTime("PENDING", "growfit_pro", null),
                OneTime("PURCHASED", "growfit_pro", _now.AddMinutes(-2)));
        var handler = VerifyHandler(db, google);

        var pending = await handler.Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-pending"), CancellationToken.None);
        pending.IsFailure.Should().BeTrue();
        pending.Error.Code.Should().Be("billing.purchase_pending");
        (await db.Subscriptions.CountAsync()).Should().Be(0);
        (await db.GooglePlayPurchaseIntents.SingleAsync()).Status.Should().Be(GooglePlayPurchaseIntentStatus.PendingPayment);

        var completed = await handler.Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-pending"), CancellationToken.None);
        completed.IsSuccess.Should().BeTrue();
        completed.Value.EntitlementActive.Should().BeTrue();
        (await db.GooglePlayPurchaseIntents.SingleAsync()).Status.Should().Be(GooglePlayPurchaseIntentStatus.Consumed);
    }

    [Fact]
    public async Task ActiveSubscription_WithFutureExpiry_GrantsAccess()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedSubscriptionPlan(db, "growfit_sub", "monthly");
        var intent = await CreateIntentAsync(db, plan);
        var expiry = _now.AddDays(30);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetSubscriptionPurchaseAsync("growfit_sub", "monthly", "token-active", Arg.Any<CancellationToken>())
            .Returns(Sub("SUBSCRIPTION_STATE_ACTIVE", "growfit_sub", "monthly", expiry));

        var result = await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_sub", "token-active"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ExpiresAt.Should().Be(expiry);
    }

    [Fact]
    public async Task ActiveSubscription_WithMissingExpiry_FailsReconciliation()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedSubscriptionPlan(db, "growfit_sub", "monthly");
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetSubscriptionPurchaseAsync("growfit_sub", "monthly", "token-no-expiry", Arg.Any<CancellationToken>())
            .Returns(Sub("SUBSCRIPTION_STATE_ACTIVE", "growfit_sub", "monthly", null));

        var result = await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_sub", "token-no-expiry"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.reconciliation_failed");
    }

    [Fact]
    public void DataProtection_DecryptSurvivesSharedKeyRingRestart()
    {
        var path = Path.Combine(Path.GetTempPath(), "lifefit-dp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            var first = DataProtectionProvider.Create(new DirectoryInfo(path), builder => builder.SetApplicationName("LifeFitAI"));
            var protectorA = new GooglePlayPurchaseTokenProtector(first, Options.Create(new GooglePlayOptions { TokenHashKeyVersion = 1 }));
            var protectedToken = protectorA.Protect("play-token-1");

            var second = DataProtectionProvider.Create(new DirectoryInfo(path), builder => builder.SetApplicationName("LifeFitAI"));
            var protectorB = new GooglePlayPurchaseTokenProtector(second, Options.Create(new GooglePlayOptions { TokenHashKeyVersion = 1 }));

            protectorB.Unprotect(protectedToken).Should().Be("play-token-1");
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void HmacKeyRotation_HistoricalHashesRemainSearchable()
    {
        var oldKey = Convert.ToBase64String(Encoding.UTF8.GetBytes("old-hmac-key-0000000000000000"));
        var newKey = Convert.ToBase64String(Encoding.UTF8.GetBytes("new-hmac-key-0000000000000000"));
        var provider = DataProtectionProvider.Create("LifeFitAI.Tests.Hmac");
        var rotated = new GooglePlayPurchaseTokenProtector(provider, Options.Create(new GooglePlayOptions
        {
            TokenHashKeys =
            [
                new GooglePlayTokenHashKey { Version = 2, Key = newKey },
                new GooglePlayTokenHashKey { Version = 1, Key = oldKey },
            ],
        }));

        var current = rotated.Hash("token-rotate");
        current.Version.Should().Be(2);
        var candidates = rotated.HashCandidates("token-rotate");
        candidates.Should().HaveCount(2);
        candidates.Select(item => item.Version).Should().BeEquivalentTo([2, 1]);

        var legacyOnly = new GooglePlayPurchaseTokenProtector(provider, Options.Create(new GooglePlayOptions
        {
            TokenHashKey = oldKey,
            TokenHashKeyVersion = 1,
        }));
        candidates.Any(item => item.Hash == legacyOnly.Hash("token-rotate").Hash).Should().BeTrue();
    }

    [Fact]
    public async Task TokenClaimedUnderOlderHmacVersion_IsStillDetected()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        db.Users.Add(UserAccount.Create(_otherUserId, _platformTenant, "other@example.com", null, "hash", "salt", "Other", "User"));
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        await db.SaveChangesAsync();

        var oldKey = Convert.ToBase64String(Encoding.UTF8.GetBytes("old-hmac-key-0000000000000000"));
        var newKey = Convert.ToBase64String(Encoding.UTF8.GetBytes("new-hmac-key-0000000000000000"));
        var provider = DataProtectionProvider.Create("LifeFitAI.Tests.HmacClaim");
        var legacy = new GooglePlayPurchaseTokenProtector(provider, Options.Create(new GooglePlayOptions
        {
            TokenHashKey = oldKey,
            TokenHashKeyVersion = 1,
        }));
        var rotated = new GooglePlayPurchaseTokenProtector(provider, Options.Create(new GooglePlayOptions
        {
            TokenHashKeys =
            [
                new GooglePlayTokenHashKey { Version = 2, Key = newKey },
                new GooglePlayTokenHashKey { Version = 1, Key = oldKey },
            ],
        }));

        const string token = "token-old-hmac";
        var legacyHash = legacy.Hash(token);
        legacyHash.Version.Should().Be(1);
        rotated.Hash(token).Version.Should().Be(2);
        rotated.Hash(token).Hash.Should().NotBe(legacyHash.Hash);

        var existing = GooglePlayPurchase.Create(
            Guid.NewGuid(),
            _otherUserId,
            plan.Id,
            Guid.NewGuid(),
            "growfit_pro",
            legacy.Protect(token),
            legacyHash.Hash,
            legacyHash.Version,
            GooglePlayPurchaseType.OneTime,
            null,
            false,
            _now);
        existing.ApplyVerified("PURCHASED", null, "GPA.OLD", _now, _now.AddDays(10), null, false, false, GooglePlayTimestampSources.GoogleCompletionTime, _now);
        db.GooglePlayPurchases.Add(existing);
        await db.SaveChangesAsync();

        var intent = await CreateIntentAsync(db, plan);
        var result = await VerifyHandler(db, Substitute.For<IGooglePlayBillingClient>(), tokens: rotated)
            .Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", token), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("billing.token_claimed");
    }

    [Fact]
    public async Task EncryptedToken_PersistsProtectedValueAndVersionedHash()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-secure", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_pro", _now));

        await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-secure"), CancellationToken.None);

        var stored = await db.GooglePlayPurchases.SingleAsync();
        stored.PurchaseToken.Should().Be("enc:token-secure");
        stored.PurchaseTokenHashVersion.Should().Be(1);
        stored.PurchaseTokenHash.Should().Be(_tokens.Hash("token-secure").Hash);
    }

    [Fact]
    public async Task Restore_ReturnsExistingPurchaseForSameMemberWithoutNewIntent()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var intent = await CreateIntentAsync(db, plan);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.GetProductPurchaseAsync("growfit_pro", "token-restore", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_pro", _now));
        await VerifyHandler(db, google).Handle(new VerifyGooglePlayPurchaseCommand(intent.Id, "growfit_pro", "token-restore"), CancellationToken.None);
        var intentsBefore = await db.GooglePlayPurchaseIntents.CountAsync();

        var restored = await RestoreHandler(db, google).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_pro", "token-restore"),
            CancellationToken.None);

        restored.IsSuccess.Should().BeTrue();
        restored.Value.EntitlementActive.Should().BeTrue();
        (await db.GooglePlayPurchaseIntents.CountAsync()).Should().Be(intentsBefore);
    }

    [Fact]
    public async Task Restore_RejectsTokenOwnedByAnotherMember()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_pro", 10, false);
        var hash = _tokens.Hash("token-foreign");
        var existing = GooglePlayPurchase.Create(
            Guid.NewGuid(),
            _otherUserId,
            plan.Id,
            Guid.NewGuid(),
            "growfit_pro",
            _tokens.Protect("token-foreign"),
            hash.Hash,
            hash.Version,
            GooglePlayPurchaseType.OneTime,
            null,
            false,
            _now);
        existing.ApplyVerified("PURCHASED", null, "GPA.X", _now, _now.AddDays(10), null, false, false, GooglePlayTimestampSources.GoogleCompletionTime, _now);
        db.GooglePlayPurchases.Add(existing);
        await db.SaveChangesAsync();

        var restored = await RestoreHandler(db, Substitute.For<IGooglePlayBillingClient>()).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_pro", "token-foreign"),
            CancellationToken.None);

        restored.IsFailure.Should().BeTrue();
        restored.Error.Code.Should().Be("billing.token_claimed");
    }

    [Fact]
    public async Task Restore_ProbesGoogleAndBindsTokenBeforeVerify_AllowsInactivePlan()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = SeedOneTimePlan(db, "growfit_legacy", 10, false);
        plan.Deactivate();
        await db.SaveChangesAsync();

        var google = Substitute.For<IGooglePlayBillingClient>();
        google.ProbePurchaseTokenAsync("growfit_legacy", "token-legacy", Arg.Any<CancellationToken>())
            .Returns(new GooglePlayPurchaseProbeResult(
                GooglePlayPurchaseType.OneTime,
                "growfit_legacy",
                null,
                "PURCHASED",
                "ACKNOWLEDGEMENT_STATE_PENDING",
                "GPA.LEGACY",
                _now,
                null,
                GooglePlayAccountBinding.ForUser(_userId),
                false,
                false,
                true));
        google.GetProductPurchaseAsync("growfit_legacy", "token-legacy", Arg.Any<CancellationToken>())
            .Returns(OneTime("PURCHASED", "growfit_legacy", _now) with { ObfuscatedExternalAccountId = GooglePlayAccountBinding.ForUser(_userId) });

        var restored = await RestoreHandler(db, google).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_legacy", "token-legacy"),
            CancellationToken.None);

        restored.IsSuccess.Should().BeTrue();
        restored.Value.EntitlementActive.Should().BeTrue();
        var intent = await db.GooglePlayPurchaseIntents.SingleAsync();
        intent.IsRestore.Should().BeTrue();
        intent.BoundPurchaseTokenHash.Should().Be(_tokens.Hash("token-legacy").Hash);
        intent.ExpectedObfuscatedAccountId.Should().Be(GooglePlayAccountBinding.ForUser(_userId));
    }

    [Fact]
    public async Task Restore_RejectsObfuscatedAccountMismatch()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        SeedOneTimePlan(db, "growfit_pro", 10, false);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.ProbePurchaseTokenAsync("growfit_pro", "token-other-account", Arg.Any<CancellationToken>())
            .Returns(new GooglePlayPurchaseProbeResult(
                GooglePlayPurchaseType.OneTime,
                "growfit_pro",
                null,
                "PURCHASED",
                "ACKNOWLEDGEMENT_STATE_PENDING",
                "GPA.X",
                _now,
                null,
                GooglePlayAccountBinding.ForUser(_otherUserId),
                false,
                false,
                true));

        var restored = await RestoreHandler(db, google).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_pro", "token-other-account"),
            CancellationToken.None);

        restored.IsFailure.Should().BeTrue();
        restored.Error.Code.Should().Be("billing.account_mismatch");
    }

    [Fact]
    public async Task Restore_RejectsUnknownHistoricalTokenWithoutObfuscatedAccount()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        SeedOneTimePlan(db, "growfit_pro", 10, false);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.ProbePurchaseTokenAsync("growfit_pro", "token-unbound", Arg.Any<CancellationToken>())
            .Returns(new GooglePlayPurchaseProbeResult(
                GooglePlayPurchaseType.OneTime,
                "growfit_pro",
                null,
                "PURCHASED",
                "ACKNOWLEDGEMENT_STATE_PENDING",
                "GPA.UNBOUND",
                _now,
                null,
                null,
                false,
                false,
                true));

        var restored = await RestoreHandler(db, google).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_pro", "token-unbound"),
            CancellationToken.None);

        restored.IsFailure.Should().BeTrue();
        restored.Error.Code.Should().Be("billing.restore_ownership_unproven");
    }

    [Fact]
    public async Task Restore_CanceledSubscription_GrantsAccessUntilExpiry()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        SeedSubscriptionPlan(db, "growfit_sub", "monthly");
        var expiry = _now.AddDays(10);
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.ProbePurchaseTokenAsync("growfit_sub", "token-canceled", Arg.Any<CancellationToken>())
            .Returns(new GooglePlayPurchaseProbeResult(
                GooglePlayPurchaseType.Subscription,
                "growfit_sub",
                "monthly",
                "SUBSCRIPTION_STATE_CANCELED",
                "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED",
                "GPA.CANCEL",
                _now,
                expiry,
                GooglePlayAccountBinding.ForUser(_userId),
                false,
                false,
                true));
        google.GetSubscriptionPurchaseAsync("growfit_sub", "monthly", "token-canceled", Arg.Any<CancellationToken>())
            .Returns(Sub("SUBSCRIPTION_STATE_CANCELED", "growfit_sub", "monthly", expiry) with
            {
                ObfuscatedExternalAccountId = GooglePlayAccountBinding.ForUser(_userId),
            });

        var restored = await RestoreHandler(db, google).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_sub", "token-canceled"),
            CancellationToken.None);

        restored.IsSuccess.Should().BeTrue();
        restored.Value.EntitlementActive.Should().BeTrue();
        restored.Value.ExpiresAt.Should().Be(expiry);
    }

    [Fact]
    public async Task Restore_CanceledSubscription_PastExpiry_IsRejected()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        SeedSubscriptionPlan(db, "growfit_sub", "monthly");
        var google = Substitute.For<IGooglePlayBillingClient>();
        google.ProbePurchaseTokenAsync("growfit_sub", "token-canceled-expired", Arg.Any<CancellationToken>())
            .Returns(new GooglePlayPurchaseProbeResult(
                GooglePlayPurchaseType.Subscription,
                "growfit_sub",
                "monthly",
                "SUBSCRIPTION_STATE_CANCELED",
                "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED",
                "GPA.CANCEL.OLD",
                _now.AddDays(-40),
                _now.AddDays(-1),
                GooglePlayAccountBinding.ForUser(_userId),
                false,
                false,
                false));

        var restored = await RestoreHandler(db, google).Handle(
            new RestoreGooglePlayPurchaseCommand("growfit_sub", "token-canceled-expired"),
            CancellationToken.None);

        restored.IsFailure.Should().BeTrue();
        restored.Error.Code.Should().Be("billing.purchase_cancelled");
    }

    [Theory]
    [InlineData("SUBSCRIPTION_STATE_ACTIVE", true)]
    [InlineData("SUBSCRIPTION_STATE_IN_GRACE_PERIOD", true)]
    [InlineData("SUBSCRIPTION_STATE_CANCELED", true)]
    [InlineData("SUBSCRIPTION_STATE_PENDING", false)]
    [InlineData("SUBSCRIPTION_STATE_PENDING_PURCHASE_CANCELED", false)]
    [InlineData("SUBSCRIPTION_STATE_ON_HOLD", false)]
    [InlineData("SUBSCRIPTION_STATE_PAUSED", false)]
    [InlineData("SUBSCRIPTION_STATE_EXPIRED", false)]
    public void SubscriptionAccess_Evaluate_MatchesGoogleEntitlementTable(string state, bool grantsWhileUnexpired)
    {
        var decision = GooglePlaySubscriptionAccess.Evaluate(state, _now.AddDays(5), _now);
        if (grantsWhileUnexpired)
        {
            decision.Should().Be(GooglePlaySubscriptionAccessDecision.Grant);
        }
        else
        {
            decision.Should().NotBe(GooglePlaySubscriptionAccessDecision.Grant);
        }
    }

    private async Task<GooglePlayPurchaseIntent> CreateIntentAsync(ApplicationDbContext db, PlanDefinition plan)
    {
        var created = await IntentHandler(db).Handle(new CreateGooglePlayPurchaseIntentCommand(plan.Id), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        return await db.GooglePlayPurchaseIntents.SingleAsync(item => item.Id == created.Value.PurchaseIntentId);
    }

    private CreateGooglePlayPurchaseIntentHandler IntentHandler(ApplicationDbContext db)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(_platformTenant);
        return new CreateGooglePlayPurchaseIntentHandler(
            actor,
            new TenantRepository(db),
            new GooglePlayPurchaseStore(db),
            new Unit(db),
            Clock(),
            Options.Create(new GooglePlayOptions { PurchaseIntentLifetimeMinutes = 60 }));
    }

    private RestoreGooglePlayPurchaseHandler RestoreHandler(ApplicationDbContext db, IGooglePlayBillingClient google)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(_platformTenant);
        var sender = Substitute.For<MediatR.ISender>();
        sender.Send(Arg.Any<VerifyGooglePlayPurchaseCommand>(), Arg.Any<CancellationToken>())
            .Returns(call => VerifyHandler(db, google).Handle(call.Arg<VerifyGooglePlayPurchaseCommand>(), call.Arg<CancellationToken>()));
        return new RestoreGooglePlayPurchaseHandler(
            actor,
            new TenantRepository(db),
            new LicenseAdminStore(db),
            new GooglePlayPurchaseStore(db),
            google,
            _tokens,
            new Unit(db),
            Clock(),
            sender,
            Options.Create(new GooglePlayOptions
            {
                VerificationEnabled = true,
                PurchaseIntentLifetimeMinutes = 60,
                PurchaseIntentCreatedGraceHours = 72,
                PurchaseIntentPendingExtensionHours = 168,
            }));
    }

    private VerifyGooglePlayPurchaseHandler VerifyHandler(
        ApplicationDbContext db,
        IGooglePlayBillingClient google,
        IGooglePlayAcknowledgementQueue? queue = null,
        IGooglePlayPurchaseTokenProtector? tokens = null)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(_userId);
        actor.TenantId.Returns(_platformTenant);
        return new VerifyGooglePlayPurchaseHandler(
            actor,
            new TenantRepository(db),
            new LicenseAdminStore(db),
            new GooglePlayPurchaseStore(db),
            google,
            tokens ?? _tokens,
            new AuditLogRepository(db),
            Substitute.For<IPermissionCacheInvalidator>(),
            new Unit(db),
            queue ?? Substitute.For<IGooglePlayAcknowledgementQueue>(),
            Clock(),
            Client(),
            NullLogger<VerifyGooglePlayPurchaseHandler>.Instance,
            Options.Create(new GooglePlayOptions
            {
                VerificationEnabled = true,
                AcknowledgementEnabled = true,
                PurchaseIntentCreatedGraceHours = 72,
                PurchaseIntentPendingExtensionHours = 168,
            }));
    }

    private PlanDefinition SeedOneTimePlan(ApplicationDbContext db, string productId, int? validityDays, bool isConsumable)
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "OT_" + productId.ToUpperInvariant(), "One Time", null, "Personal", 1, 0);
        plan.ConfigureCatalogue(true, null, null, null, false, "OneTime", productId, null, validityDays, null, null, isConsumable);
        plan.Activate();
        db.Plans.Add(plan);
        db.SaveChanges();
        return plan;
    }

    private PlanDefinition SeedSubscriptionPlan(ApplicationDbContext db, string productId, string basePlanId)
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "SUB_" + productId.ToUpperInvariant(), "Sub", null, "Personal", 1, 0);
        plan.ConfigureCatalogue(true, null, null, null, false, "Subscription", productId, basePlanId, null);
        plan.Activate();
        db.Plans.Add(plan);
        db.SaveChanges();
        return plan;
    }

    private void SeedPlatform(ApplicationDbContext db)
    {
        if (!db.Tenants.Any(item => item.Id == _platformTenant))
        {
            db.Tenants.Add(Tenant.Create(_platformTenant, "Platform", TenantType.Platform));
        }

        if (!db.Users.Any(item => item.Id == _userId))
        {
            db.Users.Add(UserAccount.Create(_userId, _platformTenant, "person@example.com", null, "hash", "salt", "Pat", "Personal"));
        }

        db.SaveChanges();
    }

    private static GooglePlayProductPurchaseResult OneTime(string state, string productId, DateTime? purchasedAt, string acknowledgement = "ACKNOWLEDGEMENT_STATE_PENDING", string? obfuscatedAccountId = null) =>
        new(state, productId, "GPA.OT.1", acknowledgement, null, purchasedAt, false, obfuscatedAccountId);

    private GooglePlaySubscriptionPurchaseResult Sub(string state, string productId, string basePlanId, DateTime? expiry) =>
        new(state, productId, basePlanId, "GPA.SUB.1", "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED", _now, expiry, true, false, true);

    private IDateTimeProvider Clock()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_now);
        return clock;
    }

    private static IClientContext Client()
    {
        var client = Substitute.For<IClientContext>();
        client.IpAddress.Returns("127.0.0.1");
        client.UserAgent.Returns("test");
        return client;
    }

    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new RowVersionInterceptor())
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed class FakeTokens : IGooglePlayPurchaseTokenProtector
    {
        public string Protect(string purchaseToken) => "enc:" + purchaseToken;

        public string? Unprotect(string protectedPurchaseToken) =>
            protectedPurchaseToken.StartsWith("enc:", StringComparison.Ordinal) ? protectedPurchaseToken[4..] : null;

        public GooglePlayTokenHash Hash(string purchaseToken) =>
            new(Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("test-hmac-key"), Encoding.UTF8.GetBytes(purchaseToken))), 1);

        public IReadOnlyList<GooglePlayTokenHash> HashCandidates(string purchaseToken) => [Hash(purchaseToken)];
    }

    private sealed class Unit : IUnitOfWork
    {
        private readonly ApplicationDbContext _db;
        public Unit(ApplicationDbContext db) => _db = db;
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => _db.SaveChangesAsync(cancellationToken);
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default) => action(cancellationToken);
    }

    private sealed class RowVersionInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Stamp(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
        {
            Stamp(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private static void Stamp(DbContext? context)
        {
            if (context is null)
            {
                return;
            }

            foreach (var entry in context.ChangeTracker.Entries())
            {
                var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "RowVersion");
                if (property is not null && property.CurrentValue is null)
                {
                    property.CurrentValue = new byte[] { 1 };
                }
            }
        }
    }
}
