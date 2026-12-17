using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Licensing;

public sealed class PersonalSubscriptionListTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task BusinessList_OmitsPersonalPlans_AndPersonalListShowsPaidAmount()
    {
        await using var db = CreateDb();
        var businessPlan = Plan("BUSINESS_SEATS", "Business seats", "Business", 10, null, null);
        var personalPlan = Plan("GROW_PLUS", "Grow Plus", "Personal", 0, 299m, "INR");
        var tenantId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var memberId = Guid.Parse("22222222-2222-4222-8222-222222222222");
        var businessSubscription = Subscription.ForTenant(Guid.NewGuid(), tenantId, businessPlan.Id, Now, 10);
        var hidden = Subscription.ForTenant(Guid.NewGuid(), tenantId, personalPlan.Id, Now, 0);
        var memberSubscription = Subscription.ForUser(Guid.NewGuid(), memberId, personalPlan.Id, Now, 0, Now.AddDays(30));
        var purchase = GooglePlayPurchase.Create(Guid.NewGuid(), memberId, personalPlan.Id, Guid.NewGuid(), "grow_plus", "protected", "hash", 1, GooglePlayPurchaseType.Subscription, "monthly", false, Now);
        purchase.ApplyVerified("ACTIVE", "ACTIVE", "GPA.123", Now, Now.AddDays(30), true, false, false, "GoogleSubscriptionStart", Now);
        purchase.AttachSubscription(memberSubscription.Id);
        var charge = GooglePlayTransaction.Create(Guid.NewGuid(), purchase.Id, memberId, "grow_plus", "Verification", "GPA.123", Now, "Verified", 499m, "INR");
        db.Plans.AddRange(businessPlan, personalPlan);
        db.Users.Add(UserAccount.Create(memberId, tenantId, "member@example.com", null, "hash", "salt", "Mina", "Member"));
        db.Subscriptions.AddRange(businessSubscription, hidden, memberSubscription);
        db.GooglePlayPurchases.Add(purchase);
        db.GooglePlayTransactions.Add(charge);
        await db.SaveChangesAsync();

        var store = new LicenseAdminStore(db);
        var business = await store.ListLicensesAsync(new PageQuery(1, 20), Now, CancellationToken.None);
        var personal = await store.ListPersonalSubscriptionsAsync(new PageQuery(1, 20), Now, CancellationToken.None);

        business.Items.Select(item => item.LicenseId).Should().Equal(businessSubscription.Id);
        personal.Items.Should().ContainSingle();
        var row = personal.Items[0];
        row.Email.Should().Be("member@example.com");
        row.FirstName.Should().Be("Mina");
        row.PlanName.Should().Be("Grow Plus");
        row.PaidAmount.Should().Be(499m);
        row.Currency.Should().Be("INR");
        row.OrderId.Should().Be("GPA.123");
        row.PaymentState.Should().Be("Verified");
        row.AutoRenewEnabled.Should().BeTrue();
        row.PurchaseType.Should().Be("Subscription");
    }

    [Fact]
    public async Task PersonalList_UsesPlanPriceWhenPurchaseHasNoCharge()
    {
        await using var db = CreateDb();
        var plan = Plan("GROW_MONTH", "Grow Month", "Personal", 0, 149m, "INR");
        var memberId = Guid.Parse("33333333-3333-4333-8333-333333333333");
        var subscription = Subscription.ForUser(Guid.NewGuid(), memberId, plan.Id, Now, 0);
        var purchase = GooglePlayPurchase.Create(Guid.NewGuid(), memberId, plan.Id, Guid.NewGuid(), "grow_month", "protected", "hash-2", 1, GooglePlayPurchaseType.OneTime, null, false, Now);
        purchase.ApplyVerified("PURCHASED", null, "GPA.9", Now, null, null, false, false, "GoogleCompletionTime", Now);
        purchase.AttachSubscription(subscription.Id);
        db.Plans.Add(plan);
        db.Users.Add(UserAccount.Create(memberId, Guid.NewGuid(), "free-price@example.com", null, "hash", "salt", "Ari", "Price"));
        db.Subscriptions.Add(subscription);
        db.GooglePlayPurchases.Add(purchase);
        await db.SaveChangesAsync();

        var row = (await new LicenseAdminStore(db).ListPersonalSubscriptionsAsync(new PageQuery(1, 20), Now, CancellationToken.None)).Items.Single();

        row.PaidAmount.Should().Be(149m);
        row.Currency.Should().Be("INR");
        row.PaymentState.Should().Be("Verified");
    }

    [Fact]
    public async Task PersonalList_RequiresSuperAdmin()
    {
        await using var db = CreateDb();
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(Guid.NewGuid());
        actor.TenantId.Returns(PlatformConstants.PlatformTenantId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["Member"]);
        var permissions = Substitute.For<IPermissionService>();
        var handler = new PlatformCatalogHandler(actor, roles, permissions, Substitute.For<ITenantMembershipRepository>(), new LicenseAdminStore(db), Substitute.For<IAuditLogRepository>(), Substitute.For<IPermissionCacheInvalidator>(), Substitute.For<IUnitOfWork>(), Clock(), Substitute.For<IClientContext>());

        var result = await handler.Handle(new ListPersonalSubscriptionsQuery(1, 20), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(IdentityErrors.Forbidden.Code);
    }

    private static PlanDefinition Plan(string code, string name, string appliesTo, int seats, decimal? price, string? currency)
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), code, name, null, appliesTo, 1, seats);
        if (appliesTo == "Personal")
        {
            plan.ConfigureCatalogue(true, name, null, null, false, price is null ? "Free" : "Subscription", price is null ? null : "product", price is null ? null : "base", 30, price, currency, false);
        }

        plan.Activate();
        return plan;
    }

    private static IDateTimeProvider Clock()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);
        return clock;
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
