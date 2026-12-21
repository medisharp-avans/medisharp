using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Server.Data.Utils;

namespace Server.Data.Configurations.Management
{
    /// <summary>Maps <see cref="Backup"/> to the table backups.</summary>
    public class BackupConfiguration : IEntityTypeConfiguration<Backup>
    {
        /// <inheritdoc />
        public void Configure(EntityTypeBuilder<Backup> builder)
        {
            builder.ToTable("backups", table =>
            {
                table.HasCheckConstraint("CK_backups_type", DbEnum<BackupType>.CheckSql("type"));
            });

            builder.Property(x => x.Id).HasColumnName("id");
            builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(50).HasConversion<string>();
            builder.Property(x => x.CreatedAt).HasColumnName("created_at");
            builder.Property(x => x.FilePath).HasColumnName("file_path").HasMaxLength(500).IsRequired();
            builder.Property(x => x.DeletedAt).HasColumnName("deleted_at");


        }
    }
}
