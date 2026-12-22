using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations
{
    /// <summary>Maps attachment metadata; file content is outside this model.</summary>
    public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Attachment> builder)
        {
            builder.ToTable(table =>
            {
                // One Attachment can only have either of: researchResultId or referralId
                table.HasCheckConstraint(
                    "CK_Attachments_SingleParent",
                    "[ReferralId] IS NULL OR [ResearchResultId] IS NULL");
            });

            builder.HasKey(attachment => attachment.Id);

            builder.Property(attachment => attachment.ReferralId);
            builder.Property(attachment => attachment.ResearchResultId);
            builder.Property(attachment => attachment.FileName).HasMaxLength(255).IsRequired();
            builder.Property(attachment => attachment.ContentType).HasMaxLength(100).IsRequired();
            builder.Property(attachment => attachment.StorageKey).HasMaxLength(500).IsRequired();
            builder.Property(attachment => attachment.SizeInBytes).IsRequired();

            builder.HasOne(attachment => attachment.UploadedBy).WithMany()
                .HasForeignKey(attachment => attachment.UploadedById).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(attachment => attachment.ResearchResult).WithMany(result => result.Attachments)
                .HasForeignKey(attachment => attachment.ResearchResultId).OnDelete(DeleteBehavior.NoAction);

            // An attachment belongs to a referral or a research result, never to both.
            builder.ToTable(table => table.HasCheckConstraint(
                "CK_Attachments_SingleParent", "[ReferralId] IS NULL OR [ResearchResultId] IS NULL"));
        }
    }
}