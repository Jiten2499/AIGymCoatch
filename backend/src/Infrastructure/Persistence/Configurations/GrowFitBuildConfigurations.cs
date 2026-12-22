using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class GrowFitBuildConfiguration : IEntityTypeConfiguration<GrowFitBuild>
{
    public void Configure(EntityTypeBuilder<GrowFitBuild> builder)
    {
        builder.ToTable("GrowFitBuilds", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Platform).HasMaxLength(16).IsRequired();
        builder.Property(entity => entity.VersionName).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.FileName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.StorageKey).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.DriveFileId).HasMaxLength(128);
        builder.Property(entity => entity.ReleaseNotes).HasMaxLength(2000);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.CreatedBy);
        builder.HasIndex(entity => entity.Platform).IsUnique().HasFilter("[DeletedAt] IS NULL AND [IsPublished] = 1");
        builder.HasIndex(entity => new { entity.Platform, entity.CreatedAt });
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class GrowFitReleaseSettingConfiguration : IEntityTypeConfiguration<GrowFitReleaseSetting>
{
    public void Configure(EntityTypeBuilder<GrowFitReleaseSetting> builder)
    {
        builder.ToTable("GrowFitReleaseSettings", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).ValueGeneratedNever();
        builder.Property(entity => entity.IosInstallUrl).HasMaxLength(500);
    }
}

public sealed class GrowFitUploadSessionConfiguration : IEntityTypeConfiguration<GrowFitUploadSession>
{
    public void Configure(EntityTypeBuilder<GrowFitUploadSession> builder)
    {
        builder.ToTable("GrowFitUploadSessions", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Platform).HasMaxLength(16).IsRequired();
        builder.Property(entity => entity.VersionName).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.FileName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.ReleaseNotes).HasMaxLength(2000);
        builder.Property(entity => entity.ReceivedIndexes).HasMaxLength(400).IsRequired();
        builder.Property(entity => entity.Status).HasMaxLength(16).IsRequired();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.CreatedBy);
        builder.HasIndex(entity => new { entity.Status, entity.ExpiresAt });
    }
}
