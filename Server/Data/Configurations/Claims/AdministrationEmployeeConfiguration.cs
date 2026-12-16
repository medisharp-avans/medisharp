using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Models;
using Server.Models.Claims;

namespace Server.Data.Configurations.Claims
{
    public class AdministrationEmployeeConfiguration : IEntityTypeConfiguration<AdministrationEmployee>
    {
        public void Configure(EntityTypeBuilder<AdministrationEmployee> builder)
        {
            builder.ToTable("administration_employees");
            builder.HasKey(h => h.Id);
            builder.Property(h => h.Id).HasColumnName("id");
            builder.Property(h => h.UserId).HasColumnName("user_id");

            builder.HasIndex(h => h.UserId)
                .IsUnique()
                .HasDatabaseName("UX_administration_employees_user_id");

            builder.HasOne(h => h.User).WithOne(u => u.AdministrationEmployeeDetails).HasForeignKey<AdministrationEmployee>(h => h.UserId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
