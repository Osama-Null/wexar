using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a discrete permission that can be assigned to one or more roles.
    /// Permissions correspond to policies in the authorization layer.
    /// System permissions are predefined and immutable; they can only be assigned
    /// to custom roles but cannot be created, modified, or deleted.
    /// </summary>
    public class Permission
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = null!;

        [StringLength(500)]
        public string? Description { get; set; }

        /// <summary>
        /// System permissions are predefined and cannot be created, modified, or deleted.
        /// Only custom roles can have permissions assigned/unassigned.
        /// </summary>
        public bool IsSystem { get; set; } = true;

        public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    }
}
