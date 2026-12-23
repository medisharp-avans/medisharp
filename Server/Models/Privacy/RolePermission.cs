namespace Server.Models.Privacy
{
    /// <summary>Default permission of a role (table role_permissions).</summary>
    public class RolePermission
    {
        public UserRole Role { get; set; }

        public int PermissionId { get; set; }

        public Permission Permission { get; set; } = null!;
    }
}
