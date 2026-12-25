using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.ContactEnquiries;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Infrastructure.Persistence.Interceptors;
using LifeFitAI.Infrastructure.Security;
using LifeFitAI.Infrastructure.Time;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LifeFitAI.Application.Tests.ContactEnquiries;

internal sealed class ContactEnquiryWorld : IAsyncDisposable
{
    public static readonly Guid AdminId = Guid.Parse("aaaaaaaa-0000-4000-8000-00000000c001");

    private ContactEnquiryWorld(ApplicationDbContext db) => Db = db;

    public ApplicationDbContext Db { get; }

    public List<EmailMessageRequest> Sent { get; } = [];

    public Func<EmailMessageRequest, Result<Guid>> Queue { get; set; } = _ => Result.Success(Guid.NewGuid());

    public ContactEnquiryStore Store => new(Db);

    public static async Task<ContactEnquiryWorld> CreateAsync()
    {
        var clock = new SystemDateTimeProvider();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new AuditableEntityInterceptor(clock, new AnonymousActor()), new RowVersionStamp())
            .Options;
        var world = new ContactEnquiryWorld(new ApplicationDbContext(options));
        world.Db.Users.Add(UserAccount.Create(AdminId, PlatformConstants.PlatformTenantId, "admin@growventur.test", null, "hash", "salt", "Asha", "Admin"));
        await world.Db.SaveChangesAsync();
        return world;
    }

    public async Task ConfigureAsync(bool notifications, string? recipient, string[]? cc = null, bool acknowledgement = false)
    {
        var setting = await Db.Set<ContactEnquirySetting>().FirstOrDefaultAsync();
        if (setting is null)
        {
            setting = ContactEnquirySetting.CreateDefault(DateTime.UtcNow);
            Db.Add(setting);
        }

        setting.Update(notifications, recipient, cc ?? [], "[Growventur Enquiry]", acknowledgement, "We received your enquiry", ContactEnquirySetting.DefaultAcknowledgementBody, DateTime.UtcNow);
        await Db.SaveChangesAsync();
    }

    public SubmitContactEnquiryHandler Submitter() =>
        new(Store, Unit(), new SystemDateTimeProvider(), Email(), new EmailTemplateRenderer(), new Links(), NullLogger<SubmitContactEnquiryHandler>.Instance);

    public ContactEnquiryAdminQueryHandler Queries(bool superAdmin = true) =>
        new(Actor(), Roles(superAdmin), Permissions(superAdmin), Store);

    public ContactEnquiryAdminCommandHandler Commands(bool superAdmin = true, bool assigneeIsSuperAdmin = true) =>
        new(Actor(), Roles(superAdmin, assigneeIsSuperAdmin), Permissions(superAdmin, assigneeIsSuperAdmin), Store, new AuditLogRepository(Db), Unit(), new SystemDateTimeProvider(), new AnonymousClient(), Email(), new EmailTemplateRenderer(), new Links(), NullLogger<ContactEnquiryAdminCommandHandler>.Instance);

    public ContactEnquirySettingsHandler Settings(bool superAdmin = true)
    {
        var configuration = Substitute.For<IEmailConfigCache>();
        return new(Actor(), Roles(superAdmin), Permissions(superAdmin), Store, configuration, new AuditLogRepository(Db), Unit(), new SystemDateTimeProvider(), new AnonymousClient(), Email(), new EmailTemplateRenderer(), new Links(), NullLogger<ContactEnquirySettingsHandler>.Instance);
    }

    public static SubmitContactEnquiryCommand Valid(string email = "owner@fitstudio.test", string message = "We run three gyms and want a demo of Growventur.") =>
        new("Ravi Kumar", email, "+91 98765 43210", "Fit Studio", ContactEnquiryTypes.ProductDemo, message, true, null);

    public ValueTask DisposeAsync() => Db.DisposeAsync();

    private UnitOfWork Unit() => new(Db, Substitute.For<IPermissionCacheInvalidator>());

    private IEmailService Email()
    {
        var email = Substitute.For<IEmailService>();
        email.QueueAsync(Arg.Any<EmailMessageRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var request = call.Arg<EmailMessageRequest>();
            Sent.Add(request);
            return Task.FromResult(Queue(request));
        });
        return email;
    }

    private static ICurrentActor Actor()
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(AdminId);
        actor.TenantId.Returns(PlatformConstants.PlatformTenantId);
        return actor;
    }

    private static IRoleRepository Roles(bool superAdmin, bool othersAreSuperAdmin = true)
    {
        var roles = Substitute.For<IRoleRepository>();
        roles.GetRoleNamesAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var granted = call.ArgAt<Guid>(0) == AdminId ? superAdmin : othersAreSuperAdmin;
            return Task.FromResult<IReadOnlyList<string>>(granted ? [RoleNames.SuperAdmin] : [RoleNames.GymOwner]);
        });
        return roles;
    }

    private static IPermissionService Permissions(bool superAdmin, bool othersAreSuperAdmin = true)
    {
        var permissions = Substitute.For<IPermissionService>();
        permissions.HasPermissionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), PermissionCodes.PlatformAdmin, Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<Guid>(0) == AdminId ? superAdmin : othersAreSuperAdmin);
        return permissions;
    }

    private sealed class Links : IPublicAppLinks
    {
        public string LoginUrl => "https://growventur.test/login";

        public string ActivationUrl(string token) => $"https://growventur.test/activate?token={token}";

        public string MobileActivationUrl(string token) => $"lifefit://activate?token={token}";

        public string PageUrl(string path) => $"https://growventur.test/{path.TrimStart('/')}";
    }

    private sealed class RowVersionStamp : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            foreach (var entry in eventData.Context!.ChangeTracker.Entries())
            {
                var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "RowVersion");
                if (property is not null && property.CurrentValue is not byte[])
                {
                    property.CurrentValue = new byte[] { 1 };
                }
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
