namespace Wexar.ViewModels.Public
{
    public class HomeIndexVm
    {
        public List<ProductCardVm> FeaturedProducts { get; set; } = new();
        public List<StoreCardVm> TopStores { get; set; } = new();
        public List<CategoryVm> Categories { get; set; } = new();
    }

    public class CategoryVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public int ProductCount { get; set; }
    }
}
