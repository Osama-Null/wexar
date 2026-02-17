using Wexar.Models;

namespace Wexar.Services
{
    public interface IInventoryService
    {
        Task<List<StoreInventory>> GetByStoreAsync(int storeId);
        Task<StoreInventory?> GetByIdAsync(int id);
        Task UpdateAsync(int id, int newQuantity, int reorderLevel);
        Task<int> GetLowStockCountAsync(int storeId);
    }
}
