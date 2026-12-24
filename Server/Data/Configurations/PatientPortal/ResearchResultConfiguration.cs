using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations.PatientPortal
{
    /// <summary>Maps <see cref="ResearchResult"/> to the table research_results.</summary>
    public class ResearchResultConfiguration : IEntityTypeConfiguration<ResearchResult>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<ResearchResult> builder)
        {
            builder.ToTable("research_results", t => t.HasCheckConstraint("CK_research_results_status", DbEnum<ResearchResultStatus>.CheckSql("status")));

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.EnteredById).HasColumnName("entered_by_id");
            builder.Property(x => x.PatientId).HasColumnName("patient_id");
            builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(50).HasConversion<string>();
            builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(50).IsRequired();
            builder.Property(x => x.Note).HasColumnName("note").HasMaxLength(200);
            builder.Property(x => x.Value).HasColumnName("value").HasMaxLength(100);
            builder.Property(x => x.ReleasedAt).HasColumnName("released_at");

            builder.HasOne(x => x.EnteredBy).WithMany().HasForeignKey(x => x.EnteredById).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Patient).WithMany(x => x.ResearchResults).HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
