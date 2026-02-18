using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Wexar.Models
{
    public class Product
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = null!;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Required]
        public int StoreId { get; set; }
        public Store Store { get; set; } = null!;

        [Required]
        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;

        [Column(TypeName = "decimal(18,3)")]
        public decimal Price { get; set; }

        [StringLength(10)]
        public string? Currency { get; set; } = "KWD";

        [StringLength(100)]
        public string? Brand { get; set; }

        [StringLength(50)]
        public string? Size { get; set; }

        [StringLength(50)]
        public string? Color { get; set; }

        [StringLength(20)]
        public string? Gender { get; set; } // Male, Female, Unisex

        [StringLength(50)]
        public string? Material { get; set; }

        public string? ImageUrls { get; set; } // JSON array of image URLs

        public bool IsAvailable { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // Navigation properties
        public ICollection<StoreInventory> Inventories { get; set; } = new List<StoreInventory>();
        public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    }
}
