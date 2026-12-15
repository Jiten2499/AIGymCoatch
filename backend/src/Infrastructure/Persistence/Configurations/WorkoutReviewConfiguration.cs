using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class WorkoutReviewConfiguration : IEntityTypeConfiguration<WorkoutReview>
{
    public void Configure(EntityTypeBuilder<WorkoutReview> builder)
    {
        builder.ToTable("WorkoutReviews", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(entity => entity.FailureCode).HasMaxLength(64);
        builder.Property(entity => entity.PromptVersion).HasMaxLength(64);
        builder.Property(entity => entity.Provider).HasMaxLength(64);
        builder.Property(entity => entity.Model).HasMaxLength(100);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(entity => entity.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WorkoutSession>().WithMany().HasForeignKey(entity => entity.WorkoutSessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.WorkoutSessionId).IsUnique();
        builder.HasIndex(entity => new { entity.UserId, entity.TenantId, entity.CreatedAt });
    }
}
