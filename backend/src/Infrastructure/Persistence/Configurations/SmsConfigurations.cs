using LifeFitAI.Domain.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class SmsProviderConfigurationMap : IEntityTypeConfiguration<SmsProviderConfiguration>
{
    public void Configure(EntityTypeBuilder<SmsProviderConfiguration> builder)
    {
        builder.ToTable("SmsProviderConfigurations", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Provider).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.ProtectedAuthKey).HasMaxLength(4000);
        builder.Property(entity => entity.SenderId).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.DltEntityId).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.BaseUrl).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.DefaultCountryCode).HasMaxLength(8).IsRequired();
        builder.Property(entity => entity.AllowedCountryCodes).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.TemplateOtp).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.TemplatePasswordReset).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.TemplateMembershipActivated).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.TemplatePaymentConfirmation).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.TemplateMembershipExpiry).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.TemplateAppointmentReminder).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.TemplateTest).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.LastTestStatus).HasMaxLength(32);
        builder.Property(entity => entity.LastTestMessage).HasMaxLength(500);
        builder.Property(entity => entity.LastSmsStatus).HasMaxLength(32);
        builder.Property(entity => entity.HealthStatus).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class SmsDeliveryLogConfiguration : IEntityTypeConfiguration<SmsDeliveryLog>
{
    public void Configure(EntityTypeBuilder<SmsDeliveryLog> builder)
    {
        builder.ToTable("SmsDeliveryLogs", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.RecipientMasked).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.RecipientE164Hash).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.TemplateCode).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Provider).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Status).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Classification).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.ProviderMessageId).HasMaxLength(200);
        builder.Property(entity => entity.FailureCode).HasMaxLength(64);
        builder.Property(entity => entity.FailureReason).HasMaxLength(500);
        builder.Property(entity => entity.IdempotencyKey).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.CorrelationId).HasMaxLength(100);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class PhoneVerificationChallengeConfiguration : IEntityTypeConfiguration<PhoneVerificationChallenge>
{
    public void Configure(EntityTypeBuilder<PhoneVerificationChallenge> builder)
    {
        builder.ToTable("PhoneVerificationChallenges", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.PhoneE164Hash).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.PhoneMasked).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.CodeHash).HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.Purpose).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}
