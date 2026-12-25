using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class ContactEnquiryConfiguration : IEntityTypeConfiguration<ContactEnquiry>
{
    public void Configure(EntityTypeBuilder<ContactEnquiry> builder)
    {
        builder.ToTable("ContactEnquiries", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.EnquiryNumber).HasMaxLength(24).IsRequired();
        builder.Property(entity => entity.FullName).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.Email).HasMaxLength(320).IsRequired();
        builder.Property(entity => entity.PhoneNumber).HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.BusinessName).HasMaxLength(160);
        builder.Property(entity => entity.EnquiryType).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Message).HasMaxLength(4000).IsRequired();
        builder.Property(entity => entity.Status).HasMaxLength(16).IsRequired();
        builder.Property(entity => entity.EmailNotificationStatus).HasMaxLength(24).IsRequired();
        builder.Property(entity => entity.SubmissionHash).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.AssignedAdminUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.EnquiryNumber).IsUnique();
        builder.HasIndex(entity => new { entity.Status, entity.CreatedAt });
        builder.HasIndex(entity => entity.CreatedAt);
        builder.HasIndex(entity => entity.Email);
        builder.HasIndex(entity => new { entity.SubmissionHash, entity.CreatedAt });
        builder.HasIndex(entity => entity.AssignedAdminUserId);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class ContactEnquiryNoteConfiguration : IEntityTypeConfiguration<ContactEnquiryNote>
{
    public void Configure(EntityTypeBuilder<ContactEnquiryNote> builder)
    {
        builder.ToTable("ContactEnquiryNotes", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Body).HasMaxLength(2000).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<ContactEnquiry>().WithMany().HasForeignKey(entity => entity.ContactEnquiryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.ContactEnquiryId, entity.CreatedAt });
        builder.HasIndex(entity => entity.AuthorUserId);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class ContactEnquirySettingConfiguration : IEntityTypeConfiguration<ContactEnquirySetting>
{
    public void Configure(EntityTypeBuilder<ContactEnquirySetting> builder)
    {
        builder.ToTable("ContactEnquirySettings", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).ValueGeneratedNever();
        builder.Property(entity => entity.RecipientEmail).HasMaxLength(320);
        builder.Property(entity => entity.CcRecipients).HasMaxLength(1000);
        builder.Property(entity => entity.SubjectPrefix).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.AcknowledgementSubject).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.AcknowledgementBody).HasMaxLength(4000).IsRequired();
    }
}
