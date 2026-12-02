using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class ExerciseMediaConfiguration : IEntityTypeConfiguration<ExerciseMedia>
{
    public void Configure(EntityTypeBuilder<ExerciseMedia> builder)
    {
        builder.ToTable("ExerciseMedia", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.MediaType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.StorageProvider).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.ProviderFileId).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.ParentFolderId).HasMaxLength(200);
        builder.Property(entity => entity.FileName).HasMaxLength(260).IsRequired();
        builder.Property(entity => entity.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<Exercise>().WithMany().HasForeignKey(entity => entity.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.ExerciseId, entity.Status }).HasDatabaseName("IX_ExerciseMedia_ExerciseId_Status");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}
