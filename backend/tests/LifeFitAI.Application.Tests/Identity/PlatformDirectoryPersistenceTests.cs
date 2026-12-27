using FluentAssertions;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Application.Tests.ContactEnquiries;

namespace LifeFitAI.Application.Tests.Identity;

public sealed class PlatformDirectoryPersistenceTests
{
    [Fact]
    public async Task PlatformDirectory_ReturnsOnlyPlatformMembers_AndBusinessKeepsItsUsers()
    {
        await using var world = await ContactEnquiryWorld.CreateAsync();
        var db = world.Db;
        var now = DateTime.UtcNow;
        var platformId = PlatformConstants.PlatformTenantId;
        var platform = Tenant.Create(platformId, "GrowFit AI", TenantType.Platform);
        var gym = Tenant.Create(Guid.NewGuid(), "Gym", TenantType.Gym);
        var businessUser = UserAccount.Create(Guid.NewGuid(), platformId, "business@gym.test", null, "hash", "salt", "Business", "User");
        var growFitUser = UserAccount.Create(Guid.NewGuid(), platformId, "growfit@gym.test", null, "hash", "salt", "GrowFit", "User");
        growFitUser.RegisterOnGrowFit();

        db.Tenants.AddRange(platform, gym);
        db.Users.AddRange(businessUser, growFitUser);
        db.TenantMembers.AddRange(
            TenantMember.Create(Guid.NewGuid(), platformId, ContactEnquiryWorld.AdminId, now),
            TenantMember.Create(Guid.NewGuid(), platformId, growFitUser.Id, now),
            TenantMember.Create(Guid.NewGuid(), gym.Id, businessUser.Id, now),
            TenantMember.Create(Guid.NewGuid(), gym.Id, growFitUser.Id, now));
        await db.SaveChangesAsync();

        var repository = new UserAccountRepository(db);
        var scope = new DirectoryScope(true, null, PlatformMembersOnly: true);
        var rows = await repository.ListPageAsync(scope, 0, 20, CancellationToken.None);

        rows.Select(row => row.Id).Should().BeEquivalentTo(new[] { ContactEnquiryWorld.AdminId, growFitUser.Id });
        (await repository.CountAsync(scope, CancellationToken.None)).Should().Be(2);

        var business = await repository.ListPageAsync(new DirectoryScope(false, gym.Id), 0, 20, CancellationToken.None);
        business.Select(row => row.Id).Should().BeEquivalentTo(new[] { businessUser.Id, growFitUser.Id });
    }
}
