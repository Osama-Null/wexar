using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;

namespace Wexar.Services
{
    public class StoreService : IStoreService
    {
        private readonly ApplicationDbContext _context;

        public StoreService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Store>> GetAllStoresAsync(bool includeInactive = false)
        {
            var query = _context.Stores
                .Include(s => s.Manager)
                .Include(s => s.Products)
                .AsQueryable();

            if (!includeInactive)
                query = query.Where(s => s.IsActive);

            return await query.OrderByDescending(s => s.CreatedAt).ToListAsync();
        }

        public async Task<List<Store>> GetActiveApprovedStoresAsync()
        {
            return await _context.Stores
                .Where(s => s.IsActive && s.IsApproved)
                .Include(s => s.Products.Where(p => p.IsAvailable))
                .OrderBy(s => s.Name)
                .ToListAsync();
        }

        public async Task<Store?> GetByIdAsync(int id)
        {
            return await _context.Stores
                .Include(s => s.Manager)
                .Include(s => s.Products)
                .Include(s => s.StoreUsers).ThenInclude(su => su.User)
                .Include(s => s.Inventories)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<Store> CreateAsync(Store store, string ownerUserId)
        {
            store.ManagerUserId = ownerUserId;
            store.CreatedAt = DateTime.UtcNow;

            _context.Stores.Add(store);
            await _context.SaveChangesAsync();

            _context.StoreUsers.Add(new StoreUser
            {
                StoreId = store.Id,
                UserId = ownerUserId,
                StoreRole = StoreRole.Owner,
                IsActive = true
            });
            await _context.SaveChangesAsync();

            return store;
        }

        public async Task UpdateAsync(Store store)
        {
            store.UpdatedAt = DateTime.UtcNow;
            _context.Stores.Update(store);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> ToggleActiveAsync(int id)
        {
            var store = await _context.Stores.FindAsync(id);
            if (store == null) return false;

            store.IsActive = !store.IsActive;
            store.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ApproveAsync(int id)
        {
            var store = await _context.Stores.FindAsync(id);
            if (store == null) return false;

            store.IsApproved = true;
            store.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<Store>> GetStoresByUserAsync(string userId)
        {
            return await _context.StoreUsers
                .Where(su => su.UserId == userId && su.IsActive)
                .Include(su => su.Store).ThenInclude(s => s.Products)
                .Select(su => su.Store)
                .ToListAsync();
        }
    }
}
