using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// DTO for creating a new custom role.
    /// </summary>
    public class RoleCreateDTO
    {
        [Required(ErrorMessage = "Role name is required")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Role name must be between 2 and 50 characters")]
        [RegularExpression(@"^[a-zA-Z][a-zA-Z0-9_]*$", ErrorMessage = "Role name must start with a letter and contain only letters, numbers, and underscores")]
        public string Name { get; set; } = null!;

        [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
        public string? Description { get; set; }

        /// <summary>
        /// Optional list of permission names to assign to the new role.
        /// </summary>
        public List<string>? Permissions { get; set; }
    }

    /// <summary>
    /// DTO for updating a custom role.
    /// </summary>
    public class RoleUpdateDTO
    {
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Role name must be between 2 and 50 characters")]
        [RegularExpression(@"^[a-zA-Z][a-zA-Z0-9_]*$", ErrorMessage = "Role name must start with a letter and contain only letters, numbers, and underscores")]
        public string? Name { get; set; }

        [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
        public string? Description { get; set; }
    }

    /// <summary>
    /// DTO for assigning permissions to a role.
    /// </summary>
    public class RolePermissionAssignDTO
    {
        [Required(ErrorMessage = "Permission names are required")]
        public List<string> Permissions { get; set; } = new();
    }
}
