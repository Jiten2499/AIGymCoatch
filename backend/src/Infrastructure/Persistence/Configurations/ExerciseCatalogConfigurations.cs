using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class ExerciseAliasConfiguration : IEntityTypeConfiguration<ExerciseAlias>
{
    public void Configure(EntityTypeBuilder<ExerciseAlias> builder)
    {
        builder.ToTable("ExerciseAliases", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Alias).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.NormalizedAlias).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<Exercise>().WithMany().HasForeignKey(entity => entity.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.ExerciseId, entity.NormalizedAlias }).IsUnique().HasDatabaseName("UX_ExerciseAliases_ExerciseId_NormalizedAlias");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class ExerciseMuscleTargetConfiguration : IEntityTypeConfiguration<ExerciseMuscleTarget>
{
    public void Configure(EntityTypeBuilder<ExerciseMuscleTarget> builder)
    {
        builder.ToTable("ExerciseMuscleTargets", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Role).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(entity => entity.MuscleName).HasMaxLength(100).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<Exercise>().WithMany().HasForeignKey(entity => entity.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.ExerciseId, entity.Role, entity.MuscleName }).IsUnique().HasDatabaseName("UX_ExerciseMuscleTargets_ExerciseId_Role_MuscleName");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class ExerciseDefaultPrescriptionConfiguration : IEntityTypeConfiguration<ExerciseDefaultPrescription>
{
    public void Configure(EntityTypeBuilder<ExerciseDefaultPrescription> builder)
    {
        builder.ToTable("ExerciseDefaultPrescriptions", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Reps).HasMaxLength(50);
        builder.Property(entity => entity.DurationUnit).HasMaxLength(50);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<Exercise>().WithMany().HasForeignKey(entity => entity.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.ExerciseId).IsUnique().HasDatabaseName("UX_ExerciseDefaultPrescriptions_ExerciseId");
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}
