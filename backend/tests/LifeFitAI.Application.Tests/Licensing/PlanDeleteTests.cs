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

public sealed class PlanDeleteTests
{
    private readonly Guid _platformTenant = PlatformConstants.PlatformTenantId;
    private readonly Guid _userId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa02");

    [Fact]
    public async Task InactiveUnusedPlan_IsDeletedAndHidden()
    {
        await using var db = CreateDb();
        var plan = Seed(db, "OLD_PLAN", PlanStatus.Inactive);

        var result = await Handler(db).Handle(new DeletePlanCommand(plan.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        (await db.Plans.AnyAsync(item => item.Id == plan.Id)).Should().BeFalse();
        (await db.Plans.IgnoreQueryFilters().SingleAsync(item => item.Id == plan.Id)).DeletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task RetiredUnusedPlan_IsDeleted()
    {
        await using var db = CreateDb();
        var plan = Seed(db, "RETIRED_PLAN", PlanStatus.Inactive);
        plan.Retire();
        await db.SaveChangesAsync();

        var result = await Handler(db).Handle(new DeletePlanCommand(plan.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        (await db.Plans.AnyAsync(item => item.Id == plan.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task ActivePlan_IsNotDeleted()
    {
        await using var db = CreateDb();
        var plan = Seed(db, "LIVE_PLAN", PlanStatus.Active);

        var result = await Handler(db).Handle(new DeletePlanCommand(plan.Id), CancellationToken.None);

        result.Error.Should().Be(PlanDeleteErrors.NotInactive);
        (await db.Plans.AnyAsync(item => item.Id == plan.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task InactivePlanWithSubscription_IsNotDeleted()
    {
        await using var db = CreateDb();
        var plan = Seed(db, "USED_PLAN", PlanStatus.Inactive);
        db.Subscriptions.Add(Subscription.ForTenant(Guid.NewGuid(), Guid.NewGuid(), plan.Id, DateTime.UtcNow, 1));
        await db.SaveChangesAsync();

        var result = await Handler(db).Handle(new DeletePlanCommand(plan.Id), CancellationToken.None);

        result.Error.Should().Be(PlanDeleteErrors.InUse);
    }

    [Fact]
    public async Task PlanUsage_ListsTheSubscriptionsThatBlockDelete()
    {
        await using var db = CreateDb();
        var plan = Seed(db, "USED_PLAN", PlanStatus.Inactive);
        var tenant = Tenant.Create(Guid.NewGuid(), "Iron Gym", TenantType.Gym);
        db.Tenants.Add(tenant);
        db.Subscriptions.Add(Subscription.ForTenant(Guid.NewGuid(), tenant.Id, plan.Id, DateTime.UtcNow, 1));
        await db.SaveChangesAsync();

        var result = await Handler(db).Handle(new GetPlanUsageQuery(plan.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveSubscriptions.Should().Be(1);
        result.Value.Items.Should().ContainSingle(item => item.Kind == "Subscription" && item.Owner == "Iron Gym" && item.Blocking);
    }

    [Fact]
    public async Task PlanWithOnlyRevokedSubscription_IsDeletedAndHistoryKeepsItsCode()
    {
        await using var db = CreateDb();
        var plan = Seed(db, "REVOKED_PLAN", PlanStatus.Inactive);
        var subscription = Subscription.ForTenant(Guid.NewGuid(), Guid.NewGuid(), plan.Id, DateTime.UtcNow, 1);
        subscription.Cancel(DateTime.UtcNow, _userId);
        db.Subscriptions.Add(subscription);
        await db.SaveChangesAsync();

        var usage = await Handler(db).Handle(new GetPlanUsageQuery(plan.Id), CancellationToken.None);
        var result = await Handler(db).Handle(new DeletePlanCommand(plan.Id), CancellationToken.None);

        usage.Value.Items.Should().ContainSingle(item => item.Status == "Cancelled" && !item.Blocking);
        result.IsSuccess.Should().BeTrue();
        (await new LicenseAdminStore(db).PlanCodeAsync(plan.Id, CancellationToken.None)).Should().Be("REVOKED_PLAN");
    }

    [Fact]
    public async Task BuiltInFreePlan_IsNotDeleted()
    {
        await using var db = CreateDb();
        var plan = Seed(db, SubscriptionIssuance.BusinessFree, PlanStatus.Inactive);

        var result = await Handler(db).Handle(new DeletePlanCommand(plan.Id), CancellationToken.None);

        result.Error.Should().Be(PlanDeleteErrors.SystemPlan);
    }

    private static PlanDefinition Seed(ApplicationDbContext db, string code, PlanStatus status)
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), code, code, null, "Business", 1, 1);
        if (status is PlanStatus.Active or PlanStatus.Inactive)
        {
            plan.Activate();
        }

        if (status == PlanStatus.Inactive)
        {
            plan.Deactivate();
        }

        db.Plans.Add(plan);
        db.SaveChanges();
        return plan;
    }

    private PlanLifecycleHandler Handler(ApplicationDbContext db)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.TenantId.Returns(_platformTenant);
        actor.UserId.Returns(_userId);
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(_userId, _platformTenant, Arg.Any<CancellationToken>()).Returns([RoleNames.SuperAdmin]);
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(_userId, _platformTenant, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>()).Returns(true);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 20, 6, 0, 0, DateTimeKind.Utc));
        var client = Substitute.For<IClientContext>();
        return new PlanLifecycleHandler(actor, roles, permissions, new LicenseAdminStore(db), new AuditLogRepository(db), Substitute.For<IPermissionCacheInvalidator>(), new Unit(db), clock, client);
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
            foreach (var entry in context?.ChangeTracker.Entries() ?? [])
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
