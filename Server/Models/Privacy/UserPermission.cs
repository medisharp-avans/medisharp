
namespace Server.Models.Privacy
{
    /// <summary>Permission granted to or taken from one user (table user_permissions).</summary>
    public class UserPermission
    {
        public int UserId { get; set; }

        public User User { get; set; } = null!;

        public int PermissionId { get; set; }

        public Permission Permission { get; set; } = null!;

        public bool IsGranted { get; set; }
    }
}
