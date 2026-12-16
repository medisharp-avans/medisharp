using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;
using Server.Models.Enums;

namespace Server.Data.Configurations
{
    public class ResearchResultConfiguration : IEntityTypeConfiguration<ResearchResult>
    {
        public void Configure(EntityTypeBuilder<ResearchResult> builder)
        {
            builder.ToTable("research_results", table =>
            {
                table.HasCheckConstraint(
                    "CK_research_results_status",
                    $"[status] IN ('{nameof(ResearchResultStatus.Concept)}', '{nameof(ResearchResultStatus.Definitief)}')");
            });

            builder.HasKey(r => r.Id);
            builder.Property(r => r.Id).HasColumnName("id");
            builder.Property(r => r.EnteredById).HasColumnName("entered_by_id").IsRequired();
            builder.Property(r => r.PatientId).HasColumnName("patient_id").IsRequired();
            builder.Property(r => r.Status).HasColumnName("status").HasMaxLength(30).HasConversion<string>().IsRequired();
            builder.Property(r => r.Type).HasColumnName("type").HasMaxLength(100).IsRequired();
            builder.Property(r => r.Note).HasColumnName("note").HasMaxLength(2000).IsRequired();
            builder.Property(r => r.Value).HasColumnName("value").HasMaxLength(255).IsRequired();
            builder.Property(r => r.ReleasedAt).HasColumnName("released_at").IsRequired();

            builder.HasIndex(r => r.EnteredById).HasDatabaseName("IX_research_results_entered_by_id");
            builder.HasIndex(r => r.PatientId).HasDatabaseName("IX_research_results_patient_id");

            builder.HasOne(r => r.EnteredBy).WithMany().HasForeignKey(r => r.EnteredById).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(r => r.Patient).WithMany(p => p.ResearchResults).HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.NoAction);
            builder.HasMany(r => r.Attachments).WithOne(a => a.ResearchResult).HasForeignKey(a => a.ResearchResultId).IsRequired(false).OnDelete(DeleteBehavior.NoAction);
        }
    }
}