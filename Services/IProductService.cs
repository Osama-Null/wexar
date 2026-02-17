using Wexar.Models;

namespace Wexar.Services
{
    public interface IProductService
    {
        Task<List<Product>> SearchAsync(string? query, int? categoryId, int? storeId, string? gender, decimal? minPrice, decimal? maxPrice, string? sortBy, int page, int pageSize);
        Task<int> GetSearchCountAsync(string? query, int? categoryId, int? storeId, string? gender, decimal? minPrice, decimal? maxPrice);
        Task<Product?> GetByIdAsync(int id);
        Task<List<Product>> GetByStoreAsync(int storeId);
        Task<List<Product>> GetFeaturedAsync(int count = 8);
        Task<Product> CreateAsync(Product product, int storeId);
        Task UpdateAsync(Product product);
        Task<bool> DeleteAsync(int id);
    }
}
