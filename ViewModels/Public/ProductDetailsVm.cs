namespace Wexar.ViewModels.Public
{
    public class ProductDetailsVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public string? Currency { get; set; }
        public string? Brand { get; set; }
        public string? Size { get; set; }
        public string? Color { get; set; }
        public string? Gender { get; set; }
        public string? Material { get; set; }
        public string? ImageUrls { get; set; }
        public bool IsAvailable { get; set; }
        public int StoreId { get; set; }
        public string StoreName { get; set; } = null!;
        public string CategoryName { get; set; } = null!;
        public int StockQuantity { get; set; }
        public List<ProductCardVm> RelatedProducts { get; set; } = new();
    }
}
