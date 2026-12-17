using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class TenantSignupConfiguration : IEntityTypeConfiguration<TenantSignup>
{
    public void Configure(EntityTypeBuilder<TenantSignup> builder)
    {
        builder.ToTable("TenantSignups", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.SignupReference).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.BusinessName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.BusinessType).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.BusinessEmail).HasMaxLength(256).IsRequired();
        builder.Property(entity => entity.BusinessPhone).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Country).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.State).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.City).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Address).HasMaxLength(300).IsRequired();
        builder.Property(entity => entity.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.Website).HasMaxLength(200);
        builder.Property(entity => entity.OwnerName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.OwnerEmail).HasMaxLength(256).IsRequired();
        builder.Property(entity => entity.OwnerPhone).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Designation).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.PlanNameSnapshot).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.BillingPeriod).HasConversion<string>().HasMaxLength(16);
        builder.Property(entity => entity.PriceSnapshot).HasPrecision(18, 2);
        builder.Property(entity => entity.CurrencySnapshot).HasMaxLength(3);
        builder.Property(entity => entity.RazorpayPlanId).HasMaxLength(64);
        builder.Property(entity => entity.RazorpaySubscriptionId).HasMaxLength(64);
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.PaymentStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.FailureReason).HasMaxLength(500);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => entity.SignupReference).IsUnique();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class SignupVerificationTokenConfiguration : IEntityTypeConfiguration<SignupVerificationToken>
{
    public void Configure(EntityTypeBuilder<SignupVerificationToken> builder)
    {
        builder.ToTable("SignupVerificationTokens", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(entity => entity.TokenHash).IsUnique();
        builder.HasIndex(entity => entity.TenantSignupId);
    }
}
