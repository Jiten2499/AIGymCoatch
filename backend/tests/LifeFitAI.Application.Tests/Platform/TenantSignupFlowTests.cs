using FluentAssertions;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Identity.Login;
using LifeFitAI.Application.Identity.Password;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Infrastructure.Persistence.Interceptors;
using LifeFitAI.Infrastructure.Security;
using LifeFitAI.Infrastructure.Time;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Platform;

public sealed class TenantSignupFlowTests
{
    [Fact]
    public async Task FreeSignup_CreatesOneTenant_AndPasswordSetupActivatesTheOwner()
    {
        await using var world = await World.CreateAsync();
        var created = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "free@gym.test", "Free Gym"), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        var verified = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);

        verified.IsSuccess.Should().BeTrue();
        verified.Value.Status.Should().Be(TenantSignupStatus.Completed.ToString());
        (await world.Db.Tenants.CountAsync(tenant => tenant.TenantType != TenantType.Platform)).Should().Be(1);
        var owner = await world.Db.Users.SingleAsync(user => user.Email == "free@gym.test");
        owner.Status.Should().Be(UserStatus.PendingSetup);
        await world.Activation.Received(1).SendAsync(Arg.Any<AccountActivationNotice>(), Arg.Any<CancellationToken>());
        var again = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        again.IsSuccess.Should().BeTrue();
        (await world.Db.Tenants.CountAsync(tenant => tenant.TenantType != TenantType.Platform)).Should().Be(1);

        var raw = "setup-token";
        world.Db.PasswordResetTokens.Add(PasswordResetToken.Create(Guid.NewGuid(), owner.Id, world.Tokens.Hash(raw), DateTime.UtcNow, DateTime.UtcNow.AddHours(1)));
        await world.Db.SaveChangesAsync();
        var reset = await world.Reset.Handle(new ResetPasswordCommand(raw, "Correct-Horse-1"), CancellationToken.None);
        reset.IsSuccess.Should().BeTrue();
        (await world.Db.Users.SingleAsync(user => user.Id == owner.Id)).Status.Should().Be(UserStatus.Active);
        var login = await world.Login.Handle(new LoginCommand("free@gym.test", "Correct-Horse-1"), CancellationToken.None);
        login.IsSuccess.Should().BeTrue();
        var gymId = verified.Value.Reference;
        var signup = await world.Db.TenantSignups.SingleAsync(item => item.SignupReference == gymId);
        (await world.Roles.GetRoleNamesAsync(owner.Id, signup.CreatedTenantId!.Value, CancellationToken.None)).Should().Contain(RoleNames.GymOwner);
    }

    [Fact]
    public async Task Resubmit_replaces_a_taken_contact_phone()
    {
        await using var world = await World.CreateAsync();
        var created = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "phone@gym.test", "Phone Gym"), CancellationToken.None);
        created.IsSuccess.Should().BeTrue();
        world.Db.Users.Add(UserAccount.Create(Guid.NewGuid(), PlatformConstants.PlatformTenantId, "existing-phone@gym.test", "9876543210", "hash", "salt", "Existing", "Person"));
        await world.Db.SaveChangesAsync();

        var blocked = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(SignupErrors.PhoneInUse.Code);
        (await world.Db.Tenants.CountAsync(tenant => tenant.Name == "Phone Gym")).Should().Be(0);

        var revised = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "phone@gym.test", "Phone Gym") with { OwnerPhone = "9810000001", BusinessPhone = "9810000001" }, CancellationToken.None);
        revised.IsSuccess.Should().BeTrue();
        (await world.Db.TenantSignups.SingleAsync(item => item.OwnerEmail == "phone@gym.test")).OwnerPhone.Should().Be("9810000001");

        var verified = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        verified.IsSuccess.Should().BeTrue();
        verified.Value.Status.Should().Be(TenantSignupStatus.Completed.ToString());
    }

    [Fact]
    public async Task PaidSignup_StaysPending_AndPublicCompletionDoesNotProvision()
    {
        await using var world = await World.CreateAsync();
        var created = await world.Signups.Handle(World.Registration(world.PaidPlanId, "Monthly", "paid@gym.test", "Paid Gym"), CancellationToken.None);
        var verified = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        var unpaid = await world.Paid.Handle(new CompletePaidTenantSignupCommand(created.Value.Reference is null ? Guid.Empty : (await world.Db.TenantSignups.SingleAsync(item => item.OwnerEmail == "paid@gym.test")).Id, new VerifiedPaymentContext("Razorpay", "pay_123", 10, "INR", false)), CancellationToken.None);

        created.IsSuccess.Should().BeTrue();
        verified.Value.Status.Should().Be(TenantSignupStatus.AwaitingPayment.ToString());
        unpaid.IsFailure.Should().BeTrue();
        (await world.Db.Users.AnyAsync(user => user.Email == "paid@gym.test")).Should().BeFalse();
        (await world.Db.Tenants.CountAsync(tenant => tenant.TenantType != TenantType.Platform)).Should().Be(0);
        world.Mail.ReceivedBody.Should().NotContain("password is");
    }

    [Fact]
    public async Task UnpaidSignup_AcceptsAChangedPriceWithoutAnotherVerification()
    {
        await using var world = await World.CreateAsync();
        await world.Signups.Handle(World.Registration(world.PaidPlanId, "Monthly", "price@gym.test", "Price Gym"), CancellationToken.None);
        await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        var plan = await world.Db.Plans.SingleAsync(item => item.Id == world.PaidPlanId);
        plan.ConfigureBusinessOffer(true, 299, 2990, "INR", false);
        await world.Db.SaveChangesAsync();

        var revised = await world.Signups.Handle(World.Registration(world.PaidPlanId, "Monthly", "price@gym.test", "Price Gym"), CancellationToken.None);
        var signup = await world.Db.TenantSignups.SingleAsync(item => item.OwnerEmail == "price@gym.test");

        revised.IsSuccess.Should().BeTrue();
        revised.Value.Status.Should().Be(TenantSignupStatus.AwaitingPayment.ToString());
        signup.PriceSnapshot.Should().Be(299);
        signup.Status.Should().Be(TenantSignupStatus.AwaitingPayment);
        signup.EmailVerifiedAt.Should().NotBeNull();
        world.Mail.VerificationCount.Should().Be(1);
    }

    [Fact]
    public async Task TrustedPayment_ProvisionsOnce()
    {
        await using var world = await World.CreateAsync();
        await world.Signups.Handle(World.Registration(world.PaidPlanId, "Monthly", "paid2@gym.test", "Paid Two"), CancellationToken.None);
        await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        var signup = await world.Db.TenantSignups.SingleAsync(item => item.OwnerEmail == "paid2@gym.test");
        var first = await world.Paid.Handle(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("FutureProvider", "pay_trusted", signup.PriceSnapshot!.Value, signup.CurrencySnapshot!, true)), CancellationToken.None);
        var second = await world.Paid.Handle(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("FutureProvider", "pay_trusted", signup.PriceSnapshot!.Value, signup.CurrencySnapshot!, true)), CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        first.Value.SetupPath.Should().BeNull();
        (await world.Db.Tenants.CountAsync(tenant => tenant.TenantType != TenantType.Platform)).Should().Be(1);
    }

    [Fact]
    public async Task TrustedPayment_ReturnsThePasswordSetupPath()
    {
        await using var world = await World.CreateAsync();
        world.Activation.SendWithSetupPathAsync(Arg.Any<AccountActivationNotice>(), Arg.Any<CancellationToken>()).Returns("/account/setup?token=setup-token");
        await world.Signups.Handle(World.Registration(world.PaidPlanId, "Monthly", "setup@gym.test", "Setup Gym"), CancellationToken.None);
        await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        var signup = await world.Db.TenantSignups.SingleAsync(item => item.OwnerEmail == "setup@gym.test");
        var paid = await world.Paid.Handle(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("Razorpay", "sub_setup", signup.PriceSnapshot!.Value, signup.CurrencySnapshot!, false, true)), CancellationToken.None);

        paid.IsSuccess.Should().BeTrue();
        paid.Value.Status.Should().Be(TenantSignupStatus.Completed.ToString());
        paid.Value.SetupPath.Should().Be("/account/setup?token=setup-token");
    }

    [Fact]
    public async Task ExistingMember_CanRegisterATenant_AndKeepsTheSameAccount()
    {
        await using var world = await World.CreateAsync();
        var member = UserAccount.Create(Guid.NewGuid(), PlatformConstants.PlatformTenantId, "member@gym.test", "9876543210", "hash", "salt", "Gym", "Member");
        world.Db.Users.Add(member);
        await world.Db.SaveChangesAsync();

        var created = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "member@gym.test", "Member Gym"), CancellationToken.None);
        var verified = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        var owner = await world.Db.Users.SingleAsync(user => user.Email == "member@gym.test");
        var signup = await world.Db.TenantSignups.SingleAsync(item => item.OwnerEmail == "member@gym.test");

        created.IsSuccess.Should().BeTrue();
        verified.IsSuccess.Should().BeTrue();
        verified.Value.Status.Should().Be(TenantSignupStatus.Completed.ToString());
        owner.Id.Should().Be(member.Id);
        owner.Status.Should().Be(UserStatus.Active);
        (await world.Db.Users.CountAsync(user => user.Email == "member@gym.test")).Should().Be(1);
        (await world.Db.Tenants.SingleAsync(tenant => tenant.Id == signup.CreatedTenantId)).OwnerUserId.Should().Be(member.Id);
        (await world.Roles.GetRoleNamesAsync(member.Id, signup.CreatedTenantId!.Value, CancellationToken.None)).Should().Contain(RoleNames.GymOwner);
        await world.Activation.Received(1).SendAsync(Arg.Is<AccountActivationNotice>(notice => notice.ExistingAccount && notice.UserId == member.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExistingTenantOwner_CannotRegisterAnotherTenant()
    {
        await using var world = await World.CreateAsync();
        await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "owner@gym.test", "First Gym"), CancellationToken.None);
        await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);

        var again = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "owner@gym.test", "Second Gym") with { OwnerPhone = "9810000099", BusinessPhone = "9810000099" }, CancellationToken.None);

        again.IsSuccess.Should().BeFalse();
        again.Error.Code.Should().Be(SignupErrors.EmailRegistered.Code);
        (await world.Db.Tenants.CountAsync(tenant => tenant.TenantType != TenantType.Platform)).Should().Be(1);
    }

    [Fact]
    public async Task SameGymName_IsAllowedForADifferentOwner()
    {
        await using var world = await World.CreateAsync();
        var first = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "shared-one@gym.test", "Shared Gym"), CancellationToken.None);
        var verified = await world.Signups.Handle(new VerifyTenantSignupCommand(world.Mail.Token!), CancellationToken.None);
        var second = await world.Signups.Handle(World.Registration(world.FreePlanId, "Free", "shared-two@gym.test", "Shared Gym") with { OwnerPhone = "9810000002", BusinessPhone = "9810000002" }, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        verified.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        (await world.Db.TenantSignups.CountAsync(item => item.BusinessName == "Shared Gym")).Should().Be(2);
    }

    [Fact]
    public void SetupEmail_DoesNotContainAPassword()
    {
        var rendered = SignupEmailLayout.Render(EmailTemplateKeys.AccountSetup, new Dictionary<string, string> { ["name"] = "Ada", ["business"] = "North", ["plan"] = "Pro", ["link"] = "https://growventur.com/account/setup?token=opaque" });
        rendered.TextBody.Should().NotContain("temporary password");
        rendered.TextBody.Should().Contain("https://growventur.com/account/setup?token=opaque");
    }

    private sealed class World : IAsyncDisposable
    {
        public ApplicationDbContext Db { get; private set; } = null!;
        public TenantSignupHandler Signups { get; private set; } = null!;
        public TenantSignupAdminHandler Paid { get; private set; } = null!;
        public ResetPasswordCommandHandler Reset { get; private set; } = null!;
        public LoginCommandHandler Login { get; private set; } = null!;
        public RoleRepository Roles { get; private set; } = null!;
        public CaptureMailer Mail { get; } = new();
        public Sha256SecretTokenFactory Tokens { get; } = new();
        public IAccountActivationMailer Activation { get; } = Substitute.For<IAccountActivationMailer>();
        public Guid FreePlanId { get; private set; }
        public Guid PaidPlanId { get; private set; }

        public static CreateTenantSignupCommand Registration(Guid planId, string period, string email, string business) =>
            new(business, "Gym", email, "9876543210", "India", "Karnataka", "Bengaluru", "12 Main Road", "560001", null, "Gym Owner", email, "9876543210", "Owner", planId, period);

        public static async Task<World> CreateAsync()
        {
            var world = new World();
            var clock = new SystemDateTimeProvider();
            var actor = new AnonymousActor();
            var client = new AnonymousClient();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)).AddInterceptors(new AuditableEntityInterceptor(clock, actor), new RowVersionStamp()).Options;
            world.Db = new ApplicationDbContext(options);
            var cache = Substitute.For<IPermissionCacheInvalidator>();
            var unit = new UnitOfWork(world.Db, cache);
            var users = new UserAccountRepository(world.Db);
            var tenants = new TenantRepository(world.Db);
            var members = new TenantMembershipRepository(world.Db);
            world.Roles = new RoleRepository(world.Db, cache);
            var passwords = new Pbkdf2PasswordHasher(Options.Create(new PasswordOptions { Iterations = 1000 }));
            var policy = new PasswordPolicy(Options.Create(new PasswordOptions { MinimumLength = 8 }));
            var linker = new AccountLinker(users, passwords, policy, unit);
            var provisioning = new TenantProvisioningService(users, linker, tenants, members, world.Roles, new SubscriptionRepository(world.Db), new BusinessProfileRepository(world.Db), new AuditLogRepository(world.Db), unit, clock, actor, client);
            var store = new TenantSignupStore(world.Db);
            var plans = new LicenseAdminStore(world.Db);
            world.Signups = new TenantSignupHandler(store, plans, world.Tokens, world.Mail, world.Activation, provisioning, new AuditLogRepository(world.Db), unit, clock, client);
            world.Paid = new TenantSignupAdminHandler(actor, world.Roles, Substitute.For<IPermissionService>(), store, plans, provisioning, world.Activation, world.Tokens, world.Mail, new AuditLogRepository(world.Db), unit, clock, client);
            world.Reset = new ResetPasswordCommandHandler(new PasswordResetRepository(world.Db, clock), users, world.Tokens, passwords, new RefreshTokenRepository(world.Db), new AuditLogRepository(world.Db), unit, clock, client);
            var sessions = Substitute.For<ISessionIssuer>();
            sessions.IssueAsync(Arg.Any<UserAccount>(), Arg.Any<Tenant>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(new AuthResponse("access", "refresh", DateTime.UtcNow.AddMinutes(5), new UserProfile(Guid.Empty, "free@gym.test", "Gym", "Owner"), new TenantSummary(PlatformConstants.PlatformTenantId, "Platform", TenantType.Platform, TenantStatus.Active)));
            world.Login = new LoginCommandHandler(users, tenants, passwords, sessions, new AuditLogRepository(world.Db), unit, clock, client, members);
            world.Db.Tenants.Add(Tenant.Create(PlatformConstants.PlatformTenantId, "Platform", TenantType.Platform));
            world.Db.Roles.Add(Role.Create(Guid.NewGuid(), RoleNames.PersonalMember, "Person"));
            world.Db.Roles.Add(Role.Create(Guid.NewGuid(), RoleNames.GymOwner, "Owner"));
            var free = PlanDefinition.Create(Guid.NewGuid(), "BUSINESS_FREE", "Business Free", null, "Business", 1, 5);
            free.Activate();
            free.ConfigureBusinessOffer(true, null, null, null, true);
            var paid = PlanDefinition.Create(Guid.NewGuid(), "PRO", "Pro", null, "Business", 2, 100);
            paid.Activate();
            paid.ConfigureBusinessOffer(true, 499, 4990, "INR", false);
            world.Db.Plans.AddRange(free, paid);
            await world.Db.SaveChangesAsync();
            world.FreePlanId = free.Id;
            world.PaidPlanId = paid.Id;
            return world;
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private sealed class CaptureMailer : ISignupMailer
    {
        public string? Token { get; private set; }
        public int VerificationCount { get; private set; }
        public string ReceivedBody { get; private set; } = "";
        public Task SendVerificationAsync(TenantSignup signup, string token, DateTime expiresAt, CancellationToken cancellationToken)
        {
            Token = token;
            VerificationCount += 1;
            return Task.CompletedTask;
        }

        public Task SendReceivedAsync(TenantSignup signup, CancellationToken cancellationToken)
        {
            ReceivedBody = SignupEmailLayout.Render(EmailTemplateKeys.SignupReceived, new Dictionary<string, string> { ["name"] = signup.OwnerName, ["business"] = signup.BusinessName, ["plan"] = signup.PlanNameSnapshot, ["period"] = signup.BillingPeriod.ToString() }).TextBody;
            return Task.CompletedTask;
        }
    }

    private sealed class RowVersionStamp : SaveChangesInterceptor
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
            if (context is null) return;
            foreach (var entry in context.ChangeTracker.Entries())
            {
                var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "RowVersion");
                if (property is not null && property.CurrentValue is not byte[]) property.CurrentValue = new byte[] { 1 };
            }
        }
    }
}
