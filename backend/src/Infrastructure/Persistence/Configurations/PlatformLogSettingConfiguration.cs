using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class PlatformLogSettingConfiguration : IEntityTypeConfiguration<PlatformLogSetting>
{
    public void Configure(EntityTypeBuilder<PlatformLogSetting> builder)
    {
        builder.ToTable("PlatformLogSettings", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).ValueGeneratedNever();
        builder.Property(entity => entity.Level).HasMaxLength(16).IsRequired();
    }
}
