using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.StoreManager
{
    public class StoreInventoryListVm
    {
        public int Id { get; set; }
        public string ProductName { get; set; } = null!;
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public bool IsAvailable { get; set; }
        public DateTime LastStockUpdate { get; set; }
    }

    public class InventoryAdjustVm
    {
        public int Id { get; set; }
        public string ProductName { get; set; } = null!;
        public int CurrentQuantity { get; set; }

        [Required]
        [Display(Name = "New Quantity")]
        public int NewQuantity { get; set; }

        [Display(Name = "Reorder Level")]
        public int ReorderLevel { get; set; }
    }
}
