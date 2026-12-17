using FluentAssertions;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Identity.Login;
using LifeFitAI.Application.Identity.Refresh;
using LifeFitAI.Application.Identity.Register;
using LifeFitAI.Application.Tenancy;
using LifeFitAI.Domain.Identity;

namespace LifeFitAI.Application.Tests.Identity;

public sealed class GymContextTests
{
    private const string Password = "Correct-Horse-1";

    [Fact]
    public async Task OneAccount_KeepsSeparateRoles_AndRefreshStaysInTheSelectedGym()
    {
        var harness = new IdentityHarness();
        var registered = await harness.Register().Handle(new RegisterCommand("ada@gym.test", Password, "Ada", "Coach", null), CancellationToken.None);
        var userId = registered.Value.User.Id;
        var memberRole = harness.Store.Roles.Single(role => role.Name == RoleNames.Member);
        var trainer = Role.Create(Guid.NewGuid(), RoleNames.Trainer, RoleNames.Trainer);
        harness.Store.Roles.Add(trainer);
        var gymA = Tenant.Create(Guid.NewGuid(), "Gym A", TenantType.Gym);
        var gymB = Tenant.Create(Guid.NewGuid(), "Gym B", TenantType.Gym);
        var memberOfA = TenantMember.Create(Guid.NewGuid(), gymA.Id, userId, harness.Store.Clock.UtcNow);
        var trainerOfB = TenantMember.Create(Guid.NewGuid(), gymB.Id, userId, harness.Store.Clock.UtcNow);
        harness.Store.Stage(gymA);
        harness.Store.Stage(gymB);
        harness.Store.Stage(memberOfA);
        harness.Store.Stage(trainerOfB);
        harness.Store.Stage(UserRole.Create(Guid.NewGuid(), userId, memberRole.Id, gymA.Id));
        harness.Store.Stage(UserRole.Create(Guid.NewGuid(), userId, trainer.Id, gymB.Id));
        await harness.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        harness.Store.Actor.UserId = userId;
        var contexts = await harness.MyTenants().Handle(new GetMyTenantsQuery(), CancellationToken.None);
        contexts.Value.Should().Contain(item => item.Id == gymA.Id && item.MembershipId == memberOfA.Id && item.Roles.Contains(RoleNames.Member));
        contexts.Value.Should().Contain(item => item.Id == gymB.Id && item.MembershipId == trainerOfB.Id && item.Roles.Contains(RoleNames.Trainer));
        contexts.Value.Should().Contain(item => item.Id == PlatformConstants.PlatformTenantId);

        var switched = await harness.Switch().Handle(new SwitchTenantCommand(gymB.Id, trainerOfB.Id), CancellationToken.None);
        switched.IsSuccess.Should().BeTrue();
        switched.Value.CurrentTenant.Id.Should().Be(gymB.Id);
        harness.Store.RefreshTokens.Should().Contain(token => token.TenantId == gymB.Id && token.RevokedAt == null);

        harness.Store.Actor.TenantId = PlatformConstants.PlatformTenantId;
        var refreshed = await harness.Refresh().Handle(new RefreshCommand(switched.Value.RefreshToken), CancellationToken.None);
        refreshed.IsSuccess.Should().BeTrue();
        refreshed.Value.CurrentTenant.Id.Should().Be(gymB.Id);

        trainerOfB.Remove(harness.Store.Clock.UtcNow);
        await harness.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        var afterRemoval = await harness.Refresh().Handle(new RefreshCommand(refreshed.Value.RefreshToken), CancellationToken.None);
        afterRemoval.IsSuccess.Should().BeTrue();
        afterRemoval.Value.CurrentTenant.Id.Should().Be(PlatformConstants.PlatformTenantId);
        afterRemoval.Value.CurrentTenant.Id.Should().NotBe(gymB.Id);
        harness.Store.Users.Should().ContainSingle(user => user.Id == userId && user.Status == UserStatus.Active);
    }

    [Fact]
    public async Task Switch_RejectsAnotherUsersMembership_AndASuspendedGym()
    {
        var harness = new IdentityHarness();
        var first = await harness.Register().Handle(new RegisterCommand("one@gym.test", Password, "One", "User", null), CancellationToken.None);
        var second = await harness.Register().Handle(new RegisterCommand("two@gym.test", Password, "Two", "User", null), CancellationToken.None);
        var gym = Tenant.Create(Guid.NewGuid(), "Shared Gym", TenantType.Gym);
        var otherMembership = TenantMember.Create(Guid.NewGuid(), gym.Id, second.Value.User.Id, harness.Store.Clock.UtcNow);
        var ownMembership = TenantMember.Create(Guid.NewGuid(), gym.Id, first.Value.User.Id, harness.Store.Clock.UtcNow);
        harness.Store.Stage(gym);
        harness.Store.Stage(otherMembership);
        harness.Store.Stage(ownMembership);
        await harness.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        harness.Store.Actor.UserId = first.Value.User.Id;
        var stolen = await harness.Switch().Handle(new SwitchTenantCommand(gym.Id, otherMembership.Id), CancellationToken.None);
        stolen.IsSuccess.Should().BeFalse();
        stolen.Error.Should().Be(IdentityErrors.NotMember);

        gym.Suspend();
        var suspended = await harness.Switch().Handle(new SwitchTenantCommand(gym.Id, ownMembership.Id), CancellationToken.None);
        suspended.IsSuccess.Should().BeFalse();
        suspended.Error.Should().Be(IdentityErrors.TenantUnavailable);
    }

    [Fact]
    public async Task Login_StillOpensTheAccountHome_ForAnExistingUser()
    {
        var harness = new IdentityHarness();
        await harness.Register().Handle(new RegisterCommand("home@gym.test", Password, "Home", "User", null), CancellationToken.None);

        var login = await harness.Login().Handle(new LoginCommand("home@gym.test", Password), CancellationToken.None);

        login.IsSuccess.Should().BeTrue();
        login.Value.CurrentTenant.Id.Should().Be(PlatformConstants.PlatformTenantId);
        harness.Store.Users.Should().ContainSingle();
    }
}
