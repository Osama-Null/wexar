using System.ComponentModel.DataAnnotations;

namespace Wexar.Models
{
    /// <summary>
    /// Tracks inventory levels for products across different stores
    /// </summary>
    public class StoreInventory
    {
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }
        public Store Store { get; set; } = null!;

        [Required]
        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;

        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; } = 10;
        public bool IsAvailable { get; set; } = true;

        public DateTime LastStockUpdate { get; set; } = DateTime.UtcNow;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
