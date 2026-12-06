using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Licensing;

public sealed class GrowFitPlanCatalogueTests
{
    private readonly Guid _platformTenant = PlatformConstants.PlatformTenantId;
    private readonly Guid _userId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa01");
    private readonly Guid _businessTenant = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb01");

    [Fact]
    public async Task CreatePlan_PersistsGrowFitVisibilityAndPlayMapping()
    {
        await using var db = CreateDb();
        var planId = await CreateViaHandler(db, "PERSONAL_TEST_FREE", "Personal Test Free", "Personal", showInGrowFit: true, purchaseType: "Free", productId: null, activate: true);

        var plan = await db.Plans.SingleAsync(item => item.Id == planId);
        plan.ShowInGrowFit.Should().BeTrue();
        plan.PurchaseType.Should().Be("Free");
        plan.Status.Should().Be(PlanStatus.Active);
        plan.GooglePlayProductId.Should().BeNull();
    }

    [Fact]
    public async Task CreatePaidPersonalPlan_StoresProductMappingWithoutActivatingPurchase()
    {
        await using var db = CreateDb();
        var planId = await CreateViaHandler(db, "PERSONAL_TEST_PRO", "Personal Test Pro", "Personal", showInGrowFit: true, purchaseType: "Subscription", productId: "growfit_personal_pro", basePlanId: "monthly", activate: true);

        var plan = await db.Plans.SingleAsync(item => item.Id == planId);
        plan.ShowInGrowFit.Should().BeTrue();
        plan.PurchaseType.Should().Be("Subscription");
        plan.GooglePlayProductId.Should().Be("growfit_personal_pro");
        plan.GooglePlayBasePlanId.Should().Be("monthly");
    }

    [Fact]
    public async Task CreateBusinessPlan_ClearsGrowFitVisibility()
    {
        await using var db = CreateDb();
        var planId = await CreateViaHandler(db, "BUSINESS_TEST", "Business Test", "Business", showInGrowFit: true, purchaseType: "Subscription", productId: "should_clear", activate: true);

        var plan = await db.Plans.SingleAsync(item => item.Id == planId);
        plan.AppliesTo.Should().Be("Business");
        plan.ShowInGrowFit.Should().BeFalse();
        plan.PurchaseType.Should().Be("Free");
        plan.GooglePlayProductId.Should().BeNull();
    }

    [Fact]
    public async Task PersonalCatalogue_HidesBusinessInactiveRetiredAndUnpublished()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var visible = PlanDefinition.Create(Guid.NewGuid(), "VISIBLE", "Visible", "Shown", "Personal", 1, 0);
        visible.ConfigureCatalogue(true, null, null, null, false, "Free", null, null, null);
        visible.Activate();
        var hidden = PlanDefinition.Create(Guid.NewGuid(), "HIDDEN", "Hidden", null, "Personal", 2, 0);
        hidden.ConfigureCatalogue(false, null, null, null, false, "Free", null, null, null);
        hidden.Activate();
        var inactive = PlanDefinition.Create(Guid.NewGuid(), "INACTIVE", "Inactive", null, "Personal", 3, 0);
        inactive.ConfigureCatalogue(true, null, null, null, false, "Free", null, null, null);
        inactive.Activate();
        inactive.Deactivate();
        var retired = PlanDefinition.Create(Guid.NewGuid(), "RETIRED", "Retired", null, "Personal", 4, 0);
        retired.ConfigureCatalogue(true, null, null, null, false, "Free", null, null, null);
        retired.Activate();
        retired.Retire();
        var business = PlanDefinition.Create(Guid.NewGuid(), "BIZ", "Biz", null, "Business", 5, 5);
        business.ConfigureCatalogue(true, null, null, null, false, "Free", null, null, null);
        business.Activate();
        db.Plans.AddRange(visible, hidden, inactive, retired, business);
        await db.SaveChangesAsync();

        var listed = await PersonalHandler(db, _userId, _platformTenant).Handle(new ListPersonalPlansQuery(), CancellationToken.None);

        listed.IsSuccess.Should().BeTrue();
        listed.Value.Select(item => item.Code).Should().Equal("VISIBLE");
    }

    [Fact]
    public async Task SelectFreePlan_AssignsUserSubscription()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = PlanDefinition.Create(Guid.NewGuid(), "FREE_SELECT", "Free Select", null, "Personal", 1, 0);
        plan.ConfigureCatalogue(true, null, null, null, false, "Free", null, null, null);
        plan.Activate();
        db.Plans.Add(plan);
        db.PlanFeatures.Add(PlanFeature.Create(Guid.NewGuid(), plan.Id, FeatureCodes.WorkoutPlans, true, DateTime.UtcNow));
        await db.SaveChangesAsync();

        var selected = await PersonalHandler(db, _userId, _platformTenant).Handle(new SelectPersonalPlanCommand(plan.Id), CancellationToken.None);
        selected.IsSuccess.Should().BeTrue();

        var subscription = await db.Subscriptions.SingleAsync(item => item.UserId == _userId && item.Status == SubscriptionStatus.Active);
        subscription.PlanId.Should().Be(plan.Id);
        subscription.SubscriberType.Should().Be(SubscriberType.User);
    }

    [Fact]
    public async Task SelectPaidPlan_RequiresPlayVerification()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = PlanDefinition.Create(Guid.NewGuid(), "PAID_SELECT", "Paid Select", null, "Personal", 1, 0);
        plan.ConfigureCatalogue(true, null, null, null, false, "OneTime", "growfit_paid", null, 30);
        plan.Activate();
        db.Plans.Add(plan);
        await db.SaveChangesAsync();

        var selected = await PersonalHandler(db, _userId, _platformTenant).Handle(new SelectPersonalPlanCommand(plan.Id), CancellationToken.None);

        selected.IsFailure.Should().BeTrue();
        selected.Error.Code.Should().Be("license.play_verification_required");
        (await db.Subscriptions.CountAsync(item => item.UserId == _userId)).Should().Be(0);
    }

    [Fact]
    public async Task BusinessTenant_CannotListPersonalCatalogue()
    {
        await using var db = CreateDb();
        db.Tenants.Add(Tenant.Create(_businessTenant, "Gym", TenantType.Gym));
        await db.SaveChangesAsync();

        var listed = await PersonalHandler(db, _userId, _businessTenant).Handle(new ListPersonalPlansQuery(), CancellationToken.None);

        listed.IsFailure.Should().BeTrue();
        listed.Error.Code.Should().Be("license.personal_only");
    }

    [Fact]
    public async Task RetiredPlan_CannotBeActivatedAgain()
    {
        await using var db = CreateDb();
        var plan = PlanDefinition.Create(Guid.NewGuid(), "RETIRE_ME", "Retire Me", null, "Personal", 1, 0);
        plan.Activate();
        plan.Retire();
        db.Plans.Add(plan);
        await db.SaveChangesAsync();

        var activated = await LifecycleHandler(db).Handle(new ActivatePlanCommand(plan.Id), CancellationToken.None);
        activated.IsFailure.Should().BeTrue();
        activated.Error.Code.Should().Be("license.plan_conflict");
        (await db.Plans.SingleAsync(item => item.Id == plan.Id)).Status.Should().Be(PlanStatus.Retired);
    }

    [Fact]
    public async Task DeactivateThenHide_KeepsExistingUserSubscription()
    {
        await using var db = CreateDb();
        SeedPlatform(db);
        var plan = PlanDefinition.Create(Guid.NewGuid(), "KEEP_SUB", "Keep Sub", null, "Personal", 1, 0);
        plan.ConfigureCatalogue(true, null, null, null, false, "Free", null, null, null);
        plan.Activate();
        db.Plans.Add(plan);
        await db.SaveChangesAsync();

        (await PersonalHandler(db, _userId, _platformTenant).Handle(new SelectPersonalPlanCommand(plan.Id), CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await LifecycleHandler(db).Handle(new DeactivatePlanCommand(plan.Id), CancellationToken.None)).IsSuccess.Should().BeTrue();
        plan.ConfigureCatalogue(false, null, null, null, false, "Free", null, null, null);
        await db.SaveChangesAsync();

        var subscription = await db.Subscriptions.SingleAsync(item => item.UserId == _userId && item.Status == SubscriptionStatus.Active);
        subscription.PlanId.Should().Be(plan.Id);
        var listed = await PersonalHandler(db, _userId, _platformTenant).Handle(new ListPersonalPlansQuery(), CancellationToken.None);
        listed.Value.Should().BeEmpty();
    }

    private async Task<Guid> CreateViaHandler(ApplicationDbContext db, string code, string name, string appliesTo, bool showInGrowFit, string purchaseType, string? productId, bool activate, string? basePlanId = null)
    {
        SeedPlatform(db);
        var created = await AdminHandler(db).Handle(
            new CreatePlanCommand(code, name, "Test", appliesTo, 10, appliesTo == "Business" ? 5 : 0, showInGrowFit, null, null, null, false, purchaseType, productId, basePlanId, purchaseType == "Free" ? null : 30, activate),
            CancellationToken.None);
        created.IsSuccess.Should().BeTrue(created.IsFailure ? created.Error.Description : string.Empty);
        return created.Value.Id;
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

    private LicenseAdminHandler AdminHandler(ApplicationDbContext db)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.TenantId.Returns(_platformTenant);
        actor.UserId.Returns(_userId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(_userId, _platformTenant, Arg.Any<CancellationToken>()).Returns([RoleNames.SuperAdmin]);
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(_userId, _platformTenant, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>()).Returns(true);
        return new LicenseAdminHandler(actor, roles, permissions, Substitute.For<ITenantMembershipRepository>(), new LicenseAdminStore(db), new AuditLogRepository(db), Substitute.For<IPermissionCacheInvalidator>(), new Unit(db), Clock(), Client());
    }

    private GrowFitPlanHandler PersonalHandler(ApplicationDbContext db, Guid userId, Guid tenantId)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(userId);
        actor.TenantId.Returns(tenantId);
        return new GrowFitPlanHandler(actor, new TenantRepository(db), new LicenseAdminStore(db), new AuditLogRepository(db), Substitute.For<IPermissionCacheInvalidator>(), new Unit(db), Clock(), Client());
    }

    private PlanLifecycleHandler LifecycleHandler(ApplicationDbContext db)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.TenantId.Returns(_platformTenant);
        actor.UserId.Returns(_userId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(_userId, _platformTenant, Arg.Any<CancellationToken>()).Returns([RoleNames.SuperAdmin]);
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(_userId, _platformTenant, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>()).Returns(true);
        return new PlanLifecycleHandler(actor, roles, permissions, new LicenseAdminStore(db), new AuditLogRepository(db), Substitute.For<IPermissionCacheInvalidator>(), new Unit(db), Clock(), Client());
    }

    private static IDateTimeProvider Clock()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc));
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
