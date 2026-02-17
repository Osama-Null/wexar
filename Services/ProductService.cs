using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;

namespace Wexar.Services
{
    public class ProductService : IProductService
    {
        private readonly ApplicationDbContext _context;

        public ProductService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Product>> SearchAsync(string? query, int? categoryId, int? storeId, string? gender, decimal? minPrice, decimal? maxPrice, string? sortBy, int page, int pageSize)
        {
            var q = BuildSearchQuery(query, categoryId, storeId, gender, minPrice, maxPrice);

            q = sortBy switch
            {
                "price_asc" => q.OrderBy(p => p.Price),
                "price_desc" => q.OrderByDescending(p => p.Price),
                "name" => q.OrderBy(p => p.Name),
                "newest" => q.OrderByDescending(p => p.CreatedAt),
                _ => q.OrderByDescending(p => p.CreatedAt)
            };

            return await q
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        public async Task<int> GetSearchCountAsync(string? query, int? categoryId, int? storeId, string? gender, decimal? minPrice, decimal? maxPrice)
        {
            return await BuildSearchQuery(query, categoryId, storeId, gender, minPrice, maxPrice).CountAsync();
        }

        private IQueryable<Product> BuildSearchQuery(string? query, int? categoryId, int? storeId, string? gender, decimal? minPrice, decimal? maxPrice)
        {
            var q = _context.Products
                .Include(p => p.Store)
                .Include(p => p.Category)
                .Where(p => p.IsAvailable && p.Store.IsActive && p.Store.IsApproved);

            if (!string.IsNullOrWhiteSpace(query))
                q = q.Where(p => p.Name.Contains(query) || (p.Description != null && p.Description.Contains(query)) || (p.Brand != null && p.Brand.Contains(query)));

            if (categoryId.HasValue)
                q = q.Where(p => p.CategoryId == categoryId.Value);

            if (storeId.HasValue)
                q = q.Where(p => p.StoreId == storeId.Value);

            if (!string.IsNullOrWhiteSpace(gender))
                q = q.Where(p => p.Gender == gender);

            if (minPrice.HasValue)
                q = q.Where(p => p.Price >= minPrice.Value);

            if (maxPrice.HasValue)
                q = q.Where(p => p.Price <= maxPrice.Value);

            return q;
        }

        public async Task<Product?> GetByIdAsync(int id)
        {
            return await _context.Products
                .Include(p => p.Store)
                .Include(p => p.Category)
                .Include(p => p.Inventories)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public async Task<List<Product>> GetByStoreAsync(int storeId)
        {
            return await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Inventories)
                .Where(p => p.StoreId == storeId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<Product>> GetFeaturedAsync(int count = 8)
        {
            return await _context.Products
                .Include(p => p.Store)
                .Include(p => p.Category)
                .Where(p => p.IsAvailable && p.Store.IsActive && p.Store.IsApproved)
                .OrderByDescending(p => p.CreatedAt)
                .Take(count)
                .ToListAsync();
        }

        public async Task<Product> CreateAsync(Product product, int storeId)
        {
            product.StoreId = storeId;
            product.CreatedAt = DateTime.UtcNow;
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            _context.StoreInventories.Add(new StoreInventory
            {
                StoreId = storeId,
                ProductId = product.Id,
                QuantityInStock = 0,
                IsAvailable = product.IsAvailable
            });
            await _context.SaveChangesAsync();

            return product;
        }

        public async Task UpdateAsync(Product product)
        {
            product.UpdatedAt = DateTime.UtcNow;
            _context.Products.Update(product);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null) return false;
            product.IsAvailable = false;
            product.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
