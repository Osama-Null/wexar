using Microsoft.AspNetCore.Identity;

namespace Wexar.Models
{
    public class ApplicationRole : IdentityRole
    {
        public ApplicationRole() : base() { }
        
        public ApplicationRole(string roleName) : base(roleName) 
        {
            IsSystem = true;
        }

        public bool IsSystem { get; set; }
        public string? Description { get; set; }
    }
}
