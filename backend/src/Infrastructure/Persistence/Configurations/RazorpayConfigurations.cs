using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class RazorpayEnvironmentSettingConfiguration : IEntityTypeConfiguration<RazorpayEnvironmentSetting>
{
    public void Configure(EntityTypeBuilder<RazorpayEnvironmentSetting> builder)
    {
        builder.ToTable("RazorpayEnvironmentSettings", "app");
        builder.HasKey(entity => entity.Environment);
        builder.Property(entity => entity.Environment).HasMaxLength(8);
        builder.Property(entity => entity.KeyId).HasMaxLength(64);
        builder.Property(entity => entity.Currency).HasMaxLength(3);
        builder.Property(entity => entity.LastConnectionMessage).HasMaxLength(300);
    }
}

public sealed class RazorpayPlanMappingConfiguration : IEntityTypeConfiguration<RazorpayPlanMapping>
{
    public void Configure(EntityTypeBuilder<RazorpayPlanMapping> builder)
    {
        builder.ToTable("RazorpayPlanMappings", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.BillingPeriod).HasMaxLength(16);
        builder.Property(entity => entity.Environment).HasMaxLength(8);
        builder.Property(entity => entity.RazorpayPlanId).HasMaxLength(64);
        builder.Property(entity => entity.Currency).HasMaxLength(3);
        builder.Property(entity => entity.Status).HasMaxLength(16);
        builder.Property(entity => entity.SyncKey).HasMaxLength(80);
    }
}

public sealed class SaasSubscriptionConfiguration : IEntityTypeConfiguration<SaasSubscription>
{
    public void Configure(EntityTypeBuilder<SaasSubscription> builder)
    {
        builder.ToTable("SaasSubscriptions", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.BillingPeriod).HasMaxLength(16);
        builder.Property(entity => entity.PriceSnapshot).HasPrecision(18, 2);
        builder.Property(entity => entity.Currency).HasMaxLength(3);
        builder.Property(entity => entity.Environment).HasMaxLength(8);
        builder.Property(entity => entity.RazorpayPlanId).HasMaxLength(64);
        builder.Property(entity => entity.RazorpaySubscriptionId).HasMaxLength(64);
        builder.Property(entity => entity.Status).HasMaxLength(32);
        builder.Property(entity => entity.LastPaymentId).HasMaxLength(64);
        builder.Property(entity => entity.LastPaymentStatus).HasMaxLength(32);
    }
}

public sealed class SaasPaymentConfiguration : IEntityTypeConfiguration<SaasPayment>
{
    public void Configure(EntityTypeBuilder<SaasPayment> builder)
    {
        builder.ToTable("SaasPayments", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RazorpayPaymentId).HasMaxLength(64);
        builder.Property(entity => entity.Amount).HasPrecision(18, 2);
        builder.Property(entity => entity.Currency).HasMaxLength(3);
        builder.Property(entity => entity.Status).HasMaxLength(32);
        builder.Property(entity => entity.InvoiceId).HasMaxLength(64);
        builder.Property(entity => entity.FailureCode).HasMaxLength(64);
        builder.Property(entity => entity.FailureDescription).HasMaxLength(300);
        builder.Property(entity => entity.Environment).HasMaxLength(8);
    }
}

public sealed class RazorpayWebhookEventConfiguration : IEntityTypeConfiguration<RazorpayWebhookEvent>
{
    public void Configure(EntityTypeBuilder<RazorpayWebhookEvent> builder)
    {
        builder.ToTable("RazorpayWebhookEvents", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.EventId).HasMaxLength(80);
        builder.Property(entity => entity.Environment).HasMaxLength(8);
        builder.Property(entity => entity.EventType).HasMaxLength(64);
        builder.Property(entity => entity.ProcessingState).HasMaxLength(16);
        builder.Property(entity => entity.LastError).HasMaxLength(300);
    }
}
