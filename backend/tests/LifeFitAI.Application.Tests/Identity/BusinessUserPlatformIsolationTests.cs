using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Identity.Login;
using LifeFitAI.Application.Identity.Refresh;
using LifeFitAI.Application.Identity.Register;
using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Tenancy;
using LifeFitAI.Domain.Identity;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Identity;

public sealed class BusinessUserPlatformIsolationTests
{
    private const string Password = "Correct-Horse-1";
    private const string Email = "business@gym.test";
    private const string Phone = "9876543210";

    [Fact]
    public async Task BusinessUser_StaysInBusiness_AndIsHiddenFromPlatformDirectory()
    {
        var harness = new IdentityHarness();
        var (user, gym, _) = await CreateBusinessUser(harness);

        user.GrowFitRegistered.Should().BeFalse();
        harness.Store.Members.Where(member => member.UserId == user.Id)
            .Should().ContainSingle().Which.TenantId.Should().Be(gym.Id);
        (await harness.Roles.GetRoleNamesAsync(user.Id, PlatformConstants.PlatformTenantId, CancellationToken.None))
            .Should().BeEmpty();

        var directory = Directory(harness);
        var platform = await directory.Handle(new ListPlatformUsersQuery(1, 20), CancellationToken.None);
        platform.IsSuccess.Should().BeTrue();
        platform.Value.Items.Should().NotContain(item => item.Id == user.Id);
        platform.Value.TotalCount.Should().Be(0);

        var business = await harness.Users.ListPageAsync(new DirectoryScope(false, gym.Id), 0, 20, CancellationToken.None);
        business.Should().ContainSingle(item => item.Id == user.Id);

        var login = await harness.Login().Handle(new LoginCommand(Email, Password), CancellationToken.None);
        login.IsSuccess.Should().BeTrue();
        login.Value.CurrentTenant.Id.Should().Be(gym.Id);

        var refresh = await harness.Refresh().Handle(new RefreshCommand(login.Value.RefreshToken), CancellationToken.None);
        refresh.IsSuccess.Should().BeTrue();
        refresh.Value.CurrentTenant.Id.Should().Be(gym.Id);

        harness.Store.Actor.UserId = user.Id;
        harness.Store.Actor.TenantId = gym.Id;
        var switched = await harness.Switch().Handle(new SwitchTenantCommand(PlatformConstants.PlatformTenantId), CancellationToken.None);
        switched.IsSuccess.Should().BeFalse();
        switched.Error.Should().Be(IdentityErrors.NotMember);
    }

    [Fact]
    public async Task Refresh_MovesRemovedPlatformSessionToBusiness()
    {
        var harness = new IdentityHarness();
        var (user, gym, _) = await CreateBusinessUser(harness);
        var tenant = harness.Store.Tenants.Single(item => item.Id == PlatformConstants.PlatformTenantId);
        var legacy = await harness.Sessions.IssueAsync(user, tenant, null, CancellationToken.None);

        var refresh = await harness.Refresh().Handle(new RefreshCommand(legacy.RefreshToken), CancellationToken.None);

        refresh.IsSuccess.Should().BeTrue();
        refresh.Value.CurrentTenant.Id.Should().Be(gym.Id);
    }

    [Fact]
    public async Task GrowFitRegistration_AddsExistingBusinessUserToPlatform()
    {
        var harness = new IdentityHarness();
        var (user, gym, _) = await CreateBusinessUser(harness);
        var originalHash = user.PasswordHash;

        var result = await harness.Register().Handle(
            new RegisterCommand(Email.ToUpperInvariant(), Password, "Changed", "Name", Phone), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.User.Id.Should().Be(user.Id);
        result.Value.CurrentTenant.Id.Should().Be(PlatformConstants.PlatformTenantId);
        harness.Store.Users.Should().ContainSingle();
        user.GrowFitRegistered.Should().BeTrue();
        user.PasswordHash.Should().Be(originalHash);
        (await harness.Members.GetActiveAsync(gym.Id, user.Id, CancellationToken.None)).Should().NotBeNull();
        (await harness.Members.GetActiveAsync(PlatformConstants.PlatformTenantId, user.Id, CancellationToken.None)).Should().NotBeNull();
        (await harness.Roles.GetRoleNamesAsync(user.Id, PlatformConstants.PlatformTenantId, CancellationToken.None))
            .Should().ContainSingle().Which.Should().Be(RoleNames.PersonalMember);

        var platform = await Directory(harness).Handle(new ListPlatformUsersQuery(1, 20), CancellationToken.None);
        platform.Value.Items.Should().ContainSingle(item => item.Id == user.Id);
        platform.Value.TotalCount.Should().Be(1);

        var duplicate = await harness.Register().Handle(
            new RegisterCommand(Email, Password, "Business", "User", null), CancellationToken.None);
        duplicate.Error.Should().Be(IdentityErrors.EmailConflict);
    }

    [Theory]
    [InlineData("Wrong-Password-1", false)]
    [InlineData(Password, true)]
    public async Task GrowFitRegistration_RejectsWrongPasswordOrDisabledUser(string password, bool disabled)
    {
        var harness = new IdentityHarness();
        var (user, _, _) = await CreateBusinessUser(harness);
        if (disabled)
        {
            user.Disable();
        }

        var result = await harness.Register().Handle(
            new RegisterCommand(Email, password, "Business", "User", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        user.GrowFitRegistered.Should().BeFalse();
        (await harness.Members.GetActiveAsync(PlatformConstants.PlatformTenantId, user.Id, CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Business_LinksExistingGrowFitUser_WithoutRemovingPlatformMembership()
    {
        var harness = new IdentityHarness();
        var registered = await harness.Register().Handle(
            new RegisterCommand(Email, Password, "GrowFit", "User", null), CancellationToken.None);
        var linker = new AccountLinker(harness.Users, harness.Passwords, harness.Policy, harness.UnitOfWork);

        var linked = await linker.ResolveAsync(Email, null, "GrowFit", "User", null, CancellationToken.None);

        linked.Value.Id.Should().Be(registered.Value.User.Id);
        (await harness.Members.GetActiveAsync(PlatformConstants.PlatformTenantId, linked.Value.Id, CancellationToken.None))
            .Should().NotBeNull();
    }

    [Fact]
    public async Task Login_RejectsBusinessUserWithoutAnActiveWorkspace()
    {
        var harness = new IdentityHarness();
        var (_, _, membership) = await CreateBusinessUser(harness);
        membership.Remove(harness.Store.Clock.UtcNow);
        await harness.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        var login = await harness.Login().Handle(new LoginCommand(Email, Password), CancellationToken.None);

        login.IsSuccess.Should().BeFalse();
        login.Error.Should().Be(IdentityErrors.TenantUnavailable);
    }

    private static async Task<(UserAccount User, Tenant Gym, TenantMember Membership)> CreateBusinessUser(IdentityHarness harness)
    {
        var linker = new AccountLinker(harness.Users, harness.Passwords, harness.Policy, harness.UnitOfWork);
        var linked = await linker.ResolveAsync(Email, Password, "Business", "User", Phone, CancellationToken.None);
        linked.IsSuccess.Should().BeTrue();
        var gym = Tenant.Create(Guid.NewGuid(), "Business Gym", TenantType.Gym);
        var membership = TenantMember.Create(Guid.NewGuid(), gym.Id, linked.Value.Id, harness.Store.Clock.UtcNow);
        var role = harness.Store.Roles.Single(item => item.Name == RoleNames.Member);
        harness.Store.Stage(gym);
        harness.Store.Stage(membership);
        harness.Store.Stage(UserRole.Create(Guid.NewGuid(), linked.Value.Id, role.Id, gym.Id));
        await harness.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        return (linked.Value, gym, membership);
    }

    private static PlatformDirectoryHandler Directory(IdentityHarness harness)
    {
        var actor = Substitute.For<ICurrentActor>();
        var roles = Substitute.For<IRoleRepository>();
        var permissions = Substitute.For<IPermissionService>();
        var adminId = Guid.NewGuid();
        actor.UserId.Returns(adminId);
        actor.TenantId.Returns(PlatformConstants.PlatformTenantId);
        roles.GetRoleNamesAsync(adminId, PlatformConstants.PlatformTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { RoleNames.SuperAdmin });
        permissions.HasPermissionAsync(adminId, PlatformConstants.PlatformTenantId, PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>())
            .Returns(true);
        return new PlatformDirectoryHandler(actor, roles, permissions, harness.Users);
    }
}
