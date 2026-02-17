namespace Wexar.ViewModels.Public
{
    public class ProductCardVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public string? Currency { get; set; }
        public string? ImageUrl { get; set; }
        public string StoreName { get; set; } = null!;
        public string CategoryName { get; set; } = null!;
        public string? Brand { get; set; }
        public bool IsAvailable { get; set; }
    }
}
