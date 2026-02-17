namespace Wexar.ViewModels.Admin
{
    public class AdminRoleListVm
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public int UserCount { get; set; }
        public List<string> Permissions { get; set; } = new();
    }

    public class AdminRolePermissionsEditVm
    {
        public string RoleId { get; set; } = null!;
        public string RoleName { get; set; } = null!;
        public List<PermissionToggleVm> Permissions { get; set; } = new();
    }

    public class PermissionToggleVm
    {
        public int PermissionId { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsGranted { get; set; }
    }
}
