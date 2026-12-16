using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class CommunityPostConfiguration : IEntityTypeConfiguration<CommunityPost>
{
    public void Configure(EntityTypeBuilder<CommunityPost> builder)
    {
        builder.ToTable("CommunityPosts", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.Property(entity => entity.PostType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Caption).HasMaxLength(500);
        builder.Property(entity => entity.ClientRequestId).HasMaxLength(64);
        builder.Property(entity => entity.ShareName).HasMaxLength(120);
        builder.Property(entity => entity.ShareMuscles).HasMaxLength(200);
        builder.Property(entity => entity.AchievementKey).HasMaxLength(80);
        builder.Property(entity => entity.AchievementTitle).HasMaxLength(120);
        builder.Property(entity => entity.AchievementDescription).HasMaxLength(400);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(entity => entity.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkoutSession>().WithMany().HasForeignKey(entity => entity.WorkoutSessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.TenantId, entity.PublishedAt, entity.Id });
        builder.HasIndex(entity => new { entity.TenantId, entity.AuthorUserId, entity.PublishedAt });
        builder.HasIndex(entity => new { entity.TenantId, entity.AuthorUserId, entity.ClientRequestId }).IsUnique().HasFilter("[DeletedAt] IS NULL AND [ClientRequestId] IS NOT NULL");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class CommunityPostMediaConfiguration : IEntityTypeConfiguration<CommunityPostMedia>
{
    public void Configure(EntityTypeBuilder<CommunityPostMedia> builder)
    {
        builder.ToTable("CommunityPostMedia", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.Property(entity => entity.LocalStorageKey).HasMaxLength(200);
        builder.Property(entity => entity.ContentType).HasMaxLength(100).IsRequired();
        builder.HasIndex(entity => entity.PostId);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class CommunityPostLikeConfiguration : IEntityTypeConfiguration<CommunityPostLike>
{
    public void Configure(EntityTypeBuilder<CommunityPostLike> builder)
    {
        builder.ToTable("CommunityPostLikes", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => new { entity.PostId, entity.UserId }).IsUnique().HasFilter("[DeletedAt] IS NULL");
        builder.HasIndex(entity => entity.PostId);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class CommunityPostCommentConfiguration : IEntityTypeConfiguration<CommunityPostComment>
{
    public void Configure(EntityTypeBuilder<CommunityPostComment> builder)
    {
        builder.ToTable("CommunityPostComments", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.Property(entity => entity.Content).HasMaxLength(300).IsRequired();
        builder.HasIndex(entity => new { entity.PostId, entity.CreatedAt, entity.Id });
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class CommunityFollowConfiguration : IEntityTypeConfiguration<CommunityFollow>
{
    public void Configure(EntityTypeBuilder<CommunityFollow> builder)
    {
        builder.ToTable("CommunityFollows", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => new { entity.TenantId, entity.FollowerUserId, entity.FollowingUserId }).IsUnique().HasFilter("[DeletedAt] IS NULL");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class CommunityReportConfiguration : IEntityTypeConfiguration<CommunityReport>
{
    public void Configure(EntityTypeBuilder<CommunityReport> builder)
    {
        builder.ToTable("CommunityReports", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.Property(entity => entity.TargetType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Reason).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Description).HasMaxLength(500);
        builder.Property(entity => entity.Resolution).HasMaxLength(64);
        builder.HasIndex(entity => new { entity.TenantId, entity.Status, entity.CreatedAt });
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class CommunityBlockConfiguration : IEntityTypeConfiguration<CommunityBlock>
{
    public void Configure(EntityTypeBuilder<CommunityBlock> builder)
    {
        builder.ToTable("CommunityBlocks", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.Property(entity => entity.Kind).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(entity => new { entity.TenantId, entity.ActorUserId, entity.TargetUserId, entity.Kind }).IsUnique().HasFilter("[DeletedAt] IS NULL");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}
