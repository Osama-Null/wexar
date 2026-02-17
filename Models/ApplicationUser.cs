using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Wexar.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastLoginAt { get; set; }

        [StringLength(500)]
        public string? ProfileImageUrl { get; set; }

        public Customer? Customer { get; set; }
        public ICollection<StoreUser> StoreUsers { get; set; } = new List<StoreUser>();
    }
}
