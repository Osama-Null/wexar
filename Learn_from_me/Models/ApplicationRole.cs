using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Extends IdentityRole to support system vs custom role distinction.
    /// System roles (Owner, Developer, Admin, Employee, DeliveryAgent, User) 
    /// are protected and cannot be modified or deleted.
    /// Custom roles can be created, renamed, and deleted by administrators.
    /// </summary>
    public class ApplicationRole : IdentityRole
    {
        /// <summary>
        /// System roles are predefined and immutable. They cannot be renamed,
        /// deleted, or have their permissions directly modified.
        /// </summary>
        public bool IsSystem { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        public ApplicationRole() : base() { }

        public ApplicationRole(string roleName) : base(roleName) { }

        public ApplicationRole(string roleName, bool isSystem, string? description = null) : base(roleName)
        {
            IsSystem = isSystem;
            Description = description;
        }
    }
}
