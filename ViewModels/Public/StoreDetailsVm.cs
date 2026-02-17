using Wexar.ViewModels.Shared;

namespace Wexar.ViewModels.Public
{
    public class StoreDetailsVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public string? LogoUrl { get; set; }
        public string? WebsiteUrl { get; set; }
        public PagedResultVm<ProductCardVm> Products { get; set; } = new();
    }
}
