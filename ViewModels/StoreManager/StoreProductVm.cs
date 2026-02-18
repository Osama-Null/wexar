using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.StoreManager
{
    public class StoreProductListVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public decimal Price { get; set; }
        public string CategoryName { get; set; } = null!;
        public bool IsAvailable { get; set; }
        public int StockQuantity { get; set; }
    }

    public class StoreProductCreateVm
    {
        [Required]
        [StringLength(200)]
        public string Name { get; set; } = null!;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Required]
        [Display(Name = "Category")]
        public int CategoryId { get; set; }

        [Required]
        public decimal Price { get; set; }

        [StringLength(10)]
        public string Currency { get; set; } = "KWD";

        [StringLength(100)]
        public string? Brand { get; set; }

        [StringLength(50)]
        public string? Size { get; set; }

        [StringLength(50)]
        public string? Color { get; set; }

        [StringLength(20)]
        public string? Gender { get; set; }

        [StringLength(50)]
        public string? Material { get; set; }

        [Display(Name = "Image URLs (comma separated)")]
        public string? ImageUrls { get; set; }

        public bool IsAvailable { get; set; } = true;

        [Display(Name = "Stock Quantity")]
        public int StockQuantity { get; set; } = 0;

        public List<CategorySelectItem> Categories { get; set; } = new();
    }

    public class StoreProductEditVm : StoreProductCreateVm
    {
        public int Id { get; set; }
    }

    public class CategorySelectItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }
}
