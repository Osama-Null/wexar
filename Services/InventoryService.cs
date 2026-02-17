using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;

namespace Wexar.Services
{
    public class InventoryService : IInventoryService
    {
        private readonly ApplicationDbContext _context;

        public InventoryService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<StoreInventory>> GetByStoreAsync(int storeId)
        {
            return await _context.StoreInventories
                .Include(si => si.Product)
                .Where(si => si.StoreId == storeId)
                .OrderBy(si => si.Product.Name)
                .ToListAsync();
        }

        public async Task<StoreInventory?> GetByIdAsync(int id)
        {
            return await _context.StoreInventories
                .Include(si => si.Product)
                .Include(si => si.Store)
                .FirstOrDefaultAsync(si => si.Id == id);
        }

        public async Task UpdateAsync(int id, int newQuantity, int reorderLevel)
        {
            var inventory = await _context.StoreInventories.FindAsync(id);
            if (inventory == null) return;

            inventory.QuantityInStock = newQuantity;
            inventory.ReorderLevel = reorderLevel;
            inventory.IsAvailable = newQuantity > 0;
            inventory.LastStockUpdate = DateTime.UtcNow;

            await _context.SaveChangesAsync();
        }

        public async Task<int> GetLowStockCountAsync(int storeId)
        {
            return await _context.StoreInventories
                .Where(si => si.StoreId == storeId && si.QuantityInStock <= si.ReorderLevel)
                .CountAsync();
        }
    }
}
