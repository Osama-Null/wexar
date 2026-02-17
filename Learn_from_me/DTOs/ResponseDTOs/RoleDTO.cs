namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Represents a role with its permissions and system status.
    /// </summary>
    public class RoleDTO
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public List<PermissionDTO> Permissions { get; set; } = new();
        public int UserCount { get; set; }
    }

    /// <summary>
    /// Represents a role with permission names (simplified for API responses).
    /// </summary>
    public class RoleWithPermissionsDTO
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public List<string> Permissions { get; set; } = new();
    }

    /// <summary>
    /// Represents a permission with its system status.
    /// </summary>
    public class PermissionDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
    }
}
