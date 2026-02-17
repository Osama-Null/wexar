using Wexar.Models;

namespace Wexar.Services
{
    public interface IOrderService
    {
        Task<List<Order>> GetAllOrdersAsync(string? statusFilter = null);
        Task<List<Order>> GetOrdersByCustomerAsync(string userId);
        Task<List<Order>> GetOrdersByStoreAsync(int storeId);
        Task<Order?> GetByIdAsync(int id);
        Task<Order> CreateAsync(Order order);
        Task<bool> UpdateStatusAsync(int id, OrderStatus status);
        Task<bool> CancelAsync(int id);
        Task<decimal> GetTotalRevenueAsync();
        Task<int> GetPendingCountAsync();
    }
}
