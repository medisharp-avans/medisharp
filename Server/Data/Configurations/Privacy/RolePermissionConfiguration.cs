using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations.Privacy
{
    /// <summary>Maps <see cref="RolePermission"/> to the table role_permissions.</summary>
    public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<RolePermission> builder)
        {
            builder.ToTable("role_permissions", table =>
            {
                table.HasCheckConstraint("CK_role_permissions_role", DbEnum<UserRole>.CheckSql("role"));
            });

            builder.Property(x => x.Role).HasColumnName("role").HasMaxLength(50).HasConversion<string>();
            builder.Property(x => x.PermissionId).HasColumnName("permission_id");

            builder.HasKey(x => new { x.Role, x.PermissionId });
            builder.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
