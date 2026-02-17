namespace OvensHug.Models
{
    /// <summary>
    /// Join entity linking ApplicationRole to permissions.  A role may
    /// have many permissions, and a permission may be assigned to many roles.
    /// </summary>
    public class RolePermission
    {
        public string RoleId { get; set; } = null!;
        public ApplicationRole Role { get; set; } = null!;

        public int PermissionId { get; set; }
        public Permission Permission { get; set; } = null!;
    }
}
