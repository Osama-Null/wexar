using Wexar.Models;

namespace Wexar.Services
{
    public interface IStoreService
    {
        Task<List<Store>> GetAllStoresAsync(bool includeInactive = false);
        Task<List<Store>> GetActiveApprovedStoresAsync();
        Task<Store?> GetByIdAsync(int id);
        Task<Store> CreateAsync(Store store, string ownerUserId);
        Task UpdateAsync(Store store);
        Task<bool> ToggleActiveAsync(int id);
        Task<bool> ApproveAsync(int id);
        Task<List<Store>> GetStoresByUserAsync(string userId);
    }
}
