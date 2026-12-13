using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;

namespace Server.Data.Configurations
{
    /// <summary>Maps attachment metadata; file content is outside this model.</summary>
    public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Attachment> builder)
        {
            builder.HasKey(attachment => attachment.Id);

            builder.Property(attachment => attachment.FileName).HasMaxLength(255).IsRequired();
            builder.Property(attachment => attachment.ContentType).HasMaxLength(127).IsRequired();
            builder.Property(attachment => attachment.StorageKey).HasMaxLength(500).IsRequired();
            builder.Property(attachment => attachment.SizeInBytes).IsRequired();
        }
    }
}
