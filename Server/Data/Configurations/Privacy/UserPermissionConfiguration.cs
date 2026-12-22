using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Server.Data.Configurations.Privacy
{
    /// <summary>Maps <see cref="UserPermission"/> to the table user_permissions.</summary>
    public class UserPermissionConfiguration : IEntityTypeConfiguration<UserPermission>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<UserPermission> builder)
        {
            builder.ToTable("user_permissions");

            builder.Property(x => x.UserId).HasColumnName("user_id");
            builder.Property(x => x.PermissionId).HasColumnName("permission_id");
            builder.Property(x => x.IsGranted).HasColumnName("is_granted");

            builder.HasKey(x => new { x.UserId, x.PermissionId });
            builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
