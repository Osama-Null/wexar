using System.ComponentModel.DataAnnotations;

namespace Wexar.Models
{
    public class Store
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = null!;

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(500)]
        public string? LogoUrl { get; set; }

        [StringLength(500)]
        public string? WebsiteUrl { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsApproved { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public string? ManagerUserId { get; set; }
        public ApplicationUser? Manager { get; set; }

        public ICollection<Product> Products { get; set; } = new List<Product>();
        public ICollection<StoreInventory> Inventories { get; set; } = new List<StoreInventory>();
        public ICollection<StoreUser> StoreUsers { get; set; } = new List<StoreUser>();
    }
}
