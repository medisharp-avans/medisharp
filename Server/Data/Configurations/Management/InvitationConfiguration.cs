using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Management
{
    /// <summary>Maps <see cref="Invitation"/> to the table invitations.</summary>
    public class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Invitation> builder)
        {
            builder.ToTable("invitations");

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.PatientId).HasColumnName("patient_id");
            builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
            builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(256).IsRequired();
            builder.Property(x => x.SentAt).HasColumnName("sent_at");
            builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            builder.Property(x => x.UsedAt).HasColumnName("used_at");

            builder.HasIndex(x => x.TokenHash).IsUnique();
            builder.HasOne(x => x.Patient).WithMany(x => x.Invitations).HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
