using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using LifeFitAI.Infrastructure.Persistence.Interceptors;
using LifeFitAI.SharedKernel.Abstractions;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Community;

public sealed class CommunityAudienceTests
{
    private readonly Guid _platform = Guid.NewGuid();
    private readonly Guid _gym = Guid.NewGuid();
    private readonly Guid _otherGym = Guid.NewGuid();
    private readonly Guid _growFit = Guid.NewGuid();
    private readonly Guid _otherGrowFit = Guid.NewGuid();
    private readonly Guid _businessOnly = Guid.NewGuid();
    private readonly Guid _businessMate = Guid.NewGuid();
    private readonly Guid _dual = Guid.NewGuid();
    private readonly Guid _otherDual = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GrowFit_members_hide_business_only_people_and_show_people_registered_as_both()
    {
        await using var db = CreateDb();
        await SeedAsync(db);
        var store = new CommunityStore(db);

        var growFitFeed = await store.FeedAsync(_platform, _growFit, "for-you", null, 20, CancellationToken.None);
        growFitFeed.Items.Select(item => item.AuthorUserId).Should().BeEquivalentTo([_growFit, _otherGrowFit, _dual, _otherDual]);
        (await store.MembersAsync(_platform, _growFit, null, CancellationToken.None)).Select(item => item.UserId).Should().BeEquivalentTo([_otherGrowFit, _dual, _otherDual]);
        (await store.ProfileAsync(_platform, _growFit, _businessOnly, CancellationToken.None)).Should().BeNull();
        (await store.ProfileAsync(_platform, _growFit, _dual, CancellationToken.None)).Should().NotBeNull();

        var businessFeed = await store.FeedAsync(_platform, _businessOnly, "for-you", null, 20, CancellationToken.None);
        businessFeed.Items.Select(item => item.AuthorUserId).Should().BeEquivalentTo([_businessOnly, _dual]);
        (await store.MembersAsync(_platform, _businessOnly, null, CancellationToken.None)).Select(item => item.UserId).Should().BeEquivalentTo([_dual, _businessMate]);
        (await store.ProfileAsync(_platform, _businessOnly, _otherDual, CancellationToken.None)).Should().BeNull();

        var dualFeed = await store.FeedAsync(_platform, _dual, "for-you", null, 20, CancellationToken.None);
        dualFeed.Items.Select(item => item.AuthorUserId).Should().BeEquivalentTo([_growFit, _otherGrowFit, _dual, _otherDual]);
        (await store.MembersAsync(_gym, _businessOnly, null, CancellationToken.None)).Select(item => item.UserId).Should().BeEquivalentTo([_dual, _businessMate]);
        (await store.MembersAsync(_gym, _dual, null, CancellationToken.None)).Should().BeEmpty();

        var dualPost = growFitFeed.Items.Single(item => item.AuthorUserId == _dual).Id;
        var commentsForBusiness = await store.CommentsAsync(_platform, _businessOnly, dualPost, null, 20, CancellationToken.None);
        commentsForBusiness.Items.Select(item => item.AuthorUserId).Should().BeEquivalentTo([_businessMate]);
        var commentsForGrowFit = await store.CommentsAsync(_platform, _growFit, dualPost, null, 20, CancellationToken.None);
        commentsForGrowFit.Items.Select(item => item.AuthorUserId).Should().BeEquivalentTo([_otherGrowFit]);
        db.CommunityBlocks.Add(CommunityBlock.Create(Guid.NewGuid(), _platform, _growFit, _otherGrowFit, CommunityBlockKind.Block)!);
        await db.SaveChangesAsync();
        (await store.CommentsAsync(_platform, _growFit, dualPost, null, 20, CancellationToken.None)).Items.Should().BeEmpty();
        (await store.MembersAsync(_platform, _growFit, null, CancellationToken.None)).Select(item => item.UserId).Should().NotContain(_otherGrowFit);
    }

    private async Task SeedAsync(ApplicationDbContext db)
    {
        db.Tenants.Add(Tenant.Create(_platform, "GrowFit AI", TenantType.Platform));
        db.Tenants.Add(Tenant.Create(_gym, "North Gym", TenantType.Gym));
        db.Tenants.Add(Tenant.Create(_otherGym, "South Gym", TenantType.Gym));
        db.Users.Add(Person(_growFit, "ada@example.com", true));
        db.Users.Add(Person(_otherGrowFit, "ben@example.com", true));
        db.Users.Add(Person(_businessOnly, "cam@example.com", false));
        db.Users.Add(Person(_businessMate, "dee@example.com", false));
        db.Users.Add(Person(_dual, "eli@example.com", true));
        db.Users.Add(Person(_otherDual, "fran@example.com", true));
        AddMember(_platform, _growFit);
        AddMember(_platform, _otherGrowFit);
        AddMember(_platform, _businessOnly);
        AddMember(_platform, _businessMate);
        AddMember(_platform, _dual);
        AddMember(_platform, _otherDual);
        AddMember(_gym, _businessOnly);
        AddMember(_gym, _businessMate);
        AddMember(_gym, _dual);
        AddMember(_otherGym, _otherDual);
        var dualPost = Post(_dual);
        db.CommunityPosts.Add(Post(_growFit));
        db.CommunityPosts.Add(Post(_otherGrowFit));
        db.CommunityPosts.Add(Post(_businessOnly));
        db.CommunityPosts.Add(dualPost);
        db.CommunityPosts.Add(Post(_otherDual));
        db.CommunityPostComments.Add(CommunityPostComment.Create(Guid.NewGuid(), _platform, dualPost.Id, _otherGrowFit, "From GrowFit"));
        db.CommunityPostComments.Add(CommunityPostComment.Create(Guid.NewGuid(), _platform, dualPost.Id, _businessMate, "From the gym"));
        await db.SaveChangesAsync();

        void AddMember(Guid tenantId, Guid userId) =>
            db.TenantMembers.Add(TenantMember.Create(Guid.NewGuid(), tenantId, userId, _now));
    }

    private CommunityPost Post(Guid author) =>
        CommunityPost.Publish(Guid.NewGuid(), _platform, author, CommunityPostType.General, author.ToString(), null, _now, null, null, null, null, null, null, null, null, null, null, null);

    private UserAccount Person(Guid id, string email, bool growFit)
    {
        var user = UserAccount.Create(id, _platform, email, null, "hash", "salt", email, "User");
        if (growFit)
        {
            user.RegisterOnGrowFit();
        }

        return user;
    }

    private ApplicationDbContext CreateDb()
    {
        var actor = Substitute.For<ICurrentActor>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_now);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new RowVersionInterceptor(), new AuditableEntityInterceptor(clock, actor))
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed class RowVersionInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
        {
            foreach (var entry in eventData.Context!.ChangeTracker.Entries())
            {
                var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "RowVersion");
                if (property is not null && property.CurrentValue is null)
                {
                    property.CurrentValue = new byte[] { 1 };
                }
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
