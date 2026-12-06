using LifeFitAI.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class GooglePlayPurchaseConfiguration : IEntityTypeConfiguration<GooglePlayPurchase>
{
    public void Configure(EntityTypeBuilder<GooglePlayPurchase> builder)
    {
        builder.ToTable("GooglePlayPurchases", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.ProductId).HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.BasePlanId).HasMaxLength(128);
        builder.Property(entity => entity.PurchaseToken).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(entity => entity.PurchaseTokenHash).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.PurchaseTimestampSource).HasMaxLength(32);
        builder.Property(entity => entity.GoogleOrderId).HasMaxLength(256);
        builder.Property(entity => entity.PurchaseType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.GooglePurchaseState).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.GoogleSubscriptionState).HasMaxLength(64);
        builder.Property(entity => entity.VerificationState).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.AcknowledgementState).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.ConsumptionState).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
        builder.HasIndex(entity => entity.PurchaseTokenHash).IsUnique().HasFilter("[DeletedAt] IS NULL");
        builder.HasIndex(entity => entity.UserId);
        builder.HasIndex(entity => entity.PlanId);
        builder.HasIndex(entity => entity.PurchaseIntentId);
    }
}

public sealed class GooglePlayPurchaseIntentConfiguration : IEntityTypeConfiguration<GooglePlayPurchaseIntent>
{
    public void Configure(EntityTypeBuilder<GooglePlayPurchaseIntent> builder)
    {
        builder.ToTable("GooglePlayPurchaseIntents", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.ProductId).HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.PurchaseType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.BoundPurchaseTokenHash).HasMaxLength(64);
        builder.Property(entity => entity.ExpectedObfuscatedAccountId).HasMaxLength(64);
        builder.Property(entity => entity.GoogleOrderId).HasMaxLength(256);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
        builder.HasIndex(entity => entity.UserId);
        builder.HasIndex(entity => new { entity.Status, entity.ExpiresAt });
        builder.HasIndex(entity => entity.BoundPurchaseTokenHash);
    }
}

public sealed class GooglePlayTransactionConfiguration : IEntityTypeConfiguration<GooglePlayTransaction>
{
    public void Configure(EntityTypeBuilder<GooglePlayTransaction> builder)
    {
        builder.ToTable("GooglePlayTransactions", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.GoogleOrderId).HasMaxLength(256);
        builder.Property(entity => entity.ProductId).HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.TransactionType).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Amount).HasPrecision(18, 2);
        builder.Property(entity => entity.Currency).HasMaxLength(3);
        builder.Property(entity => entity.Status).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
        builder.HasIndex(entity => entity.PurchaseId);
    }
}
