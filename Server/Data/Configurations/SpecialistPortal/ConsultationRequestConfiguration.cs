using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations.SpecialistPortal
{
    /// <summary>Maps <see cref="ConsultationRequest"/> to the table consultation_requests.</summary>
    public class ConsultationRequestConfiguration : IEntityTypeConfiguration<ConsultationRequest>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<ConsultationRequest> builder)
        {
            builder.ToTable("consultation_requests", table =>
            {
                table.HasCheckConstraint("CK_consultation_requests_status", DbEnum<ConsultationRequestStatus>.CheckSql("status"));
            });

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.PatientId).HasColumnName("patient_id");
            builder.Property(x => x.RequesterId).HasColumnName("requester_id");
            builder.Property(x => x.RequestedSpecialism).HasColumnName("requested_specialism").HasMaxLength(100).HasConversion<string>();
            builder.Property(x => x.RecipientId).HasColumnName("recipient_id");
            builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(50).HasConversion<string>();
            builder.Property(x => x.Question).HasColumnName("question").HasMaxLength(1000).IsRequired();
            builder.Property(x => x.CreatedAt).HasColumnName("created_at");

            builder.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Recipient).WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
