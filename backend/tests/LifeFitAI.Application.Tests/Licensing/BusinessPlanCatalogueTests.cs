using FluentAssertions;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LifeFitAI.Application.Tests.Licensing;

public sealed class BusinessPlanCatalogueTests
{
    [Fact]
    public void FeatureLabel_UsesReadableNameAndHumanizesCodes()
    {
        BusinessPlanLabels.Feature("AI_COACH", "AI_COACH").Should().Be("AI Coach");
        BusinessPlanLabels.Feature("GYM_CHAT", "Chat").Should().Be("Chat");
        BusinessPlanLabels.Duration(30).Should().Be("1 month");
        BusinessPlanLabels.Duration(365).Should().Be("1 year");
    }

    [Fact]
    public async Task PublicList_ReturnsActiveBusinessPlansOnly()
    {
        await using var db = CreateDb();
        var business = ActivePlan("PRO", "Pro", "Business", 100);
        business.ConfigureCatalogue(false, null, null, null, true, "Free", null, null, 365);
        business.ConfigureBusinessOffer(true, null, null, null, true);
        var shared = ActivePlan("ENTERPRISE", "Enterprise", "Any", 1000);
        shared.ConfigureBusinessOffer(true, null, null, null, true);
        var inactive = ActivePlan("BASIC", "Basic", "Business", 50);
        inactive.Deactivate();
        var personal = ActivePlan("PLUS", "Plus", "Personal", 0);
        db.Plans.AddRange(business, shared, inactive, personal);
        db.FeatureDefinitions.Add(FeatureDefinition.Create(Guid.NewGuid(), "AI_COACH", "AI_COACH", null, "AI", FeatureScope.Tenant, false));
        db.PlanFeatures.Add(PlanFeature.Create(Guid.NewGuid(), business.Id, "AI_COACH", true, DateTime.UtcNow));
        db.PlanFeatures.Add(PlanFeature.Create(Guid.NewGuid(), personal.Id, "AI_COACH", true, DateTime.UtcNow));
        await db.SaveChangesAsync();

        var plans = await new LicenseAdminStore(db).ListPublicBusinessPlansAsync(CancellationToken.None);

        plans.Select(plan => plan.Name).Should().Equal("Pro", "Enterprise");
        plans[0].Seats.Should().Be(100);
        plans[0].Duration.Should().Be("1 year");
        plans[0].Recommended.Should().BeTrue();
        plans[0].Features.Should().Equal("AI Coach");
    }

    private static PlanDefinition ActivePlan(string code, string name, string appliesTo, int seats)
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), code, name, $"{name} details", appliesTo, seats, seats);
        plan.Activate();
        return plan;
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
