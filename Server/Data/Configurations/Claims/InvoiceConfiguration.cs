using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations.Claims
{
    public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
    {
        public void Configure(EntityTypeBuilder<Invoice> builder)
        {
            builder.ToTable("invoices", table =>
            {
                table.HasCheckConstraint("CK_invoices_due_date",
                    "([status] IN (N'Draft', N'Sending') AND [due_date] IS NULL) OR ([due_date] IS NOT NULL AND [due_date] >= CAST([invoice_datetime] AS date))");
                table.HasCheckConstraint("CK_invoices_invoice_number",
                    "[status] IN (N'Draft', N'Sending') OR [invoice_number] IS NOT NULL");
                table.HasCheckConstraint("CK_invoices_reason", DbEnum<InvoiceReason>.CheckSql("reason"));
                table.HasCheckConstraint("CK_invoices_status", DbEnum<InvoiceStatus>.CheckSql("status"));
            });

            builder.HasKey(i => i.Id);
            builder.Property(i => i.Id).HasColumnName("id");
            builder.Property(i => i.InvoiceNumber).HasColumnName("invoice_number").HasMaxLength(20);
            builder.Property(i => i.Reason).HasColumnName("reason").HasMaxLength(30).HasConversion<string>();
            builder.Property(i => i.InvoiceDateTime).HasColumnName("invoice_datetime");
            builder.Property(i => i.DueDate).HasColumnName("due_date");
            builder.Property(i => i.Status).HasColumnName("status").HasMaxLength(50).HasConversion<string>().IsConcurrencyToken();
            builder.Property(i => i.PaidAt).HasColumnName("paid_at");

            builder.HasIndex(i => i.InvoiceNumber)
                .IsUnique()
                .HasDatabaseName("UX_invoices_invoice_number");
        }
    }
}
