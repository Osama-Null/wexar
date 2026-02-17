using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;

namespace Wexar.Services
{
    public class OrderService : IOrderService
    {
        private readonly ApplicationDbContext _context;

        public OrderService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Order>> GetAllOrdersAsync(string? statusFilter = null)
        {
            var query = _context.Orders
                .Include(o => o.OrderItems).ThenInclude(oi => oi.Product).ThenInclude(p => p.Store)
                .Include(o => o.DeliveryMethod)
                .AsQueryable();

            if (!string.IsNullOrEmpty(statusFilter) && Enum.TryParse<OrderStatus>(statusFilter, out var status))
                query = query.Where(o => o.Status == status);

            return await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
        }

        public async Task<List<Order>> GetOrdersByCustomerAsync(string userId)
        {
            var customer = await _context.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null) return new List<Order>();

            return await _context.Orders
                .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
                .Where(o => o.CustomerId == customer.Id)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<Order>> GetOrdersByStoreAsync(int storeId)
        {
            return await _context.Orders
                .Include(o => o.OrderItems).ThenInclude(oi => oi.Product)
                .Where(o => o.OrderItems.Any(oi => oi.Product.StoreId == storeId))
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();
        }

        public async Task<Order?> GetByIdAsync(int id)
        {
            return await _context.Orders
                .Include(o => o.OrderItems).ThenInclude(oi => oi.Product).ThenInclude(p => p.Store)
                .Include(o => o.Customer)
                .Include(o => o.DeliveryMethod)
                .FirstOrDefaultAsync(o => o.Id == id);
        }

        public async Task<Order> CreateAsync(Order order)
        {
            decimal subtotal = 0;
            foreach (var item in order.OrderItems)
            {
                var product = await _context.Products.FindAsync(item.ProductId);
                if (product != null)
                {
                    item.ProductName = product.Name;
                    item.UnitPrice = product.Price;
                    item.TotalPrice = product.Price * item.Quantity;
                    subtotal += item.TotalPrice;
                }
            }

            order.Subtotal = subtotal;
            order.Tax = subtotal * 0.05m;

            var deliveryMethod = order.DeliveryMethodId.HasValue
                ? await _context.DeliveryMethods.FindAsync(order.DeliveryMethodId)
                : null;
            order.ShippingFee = deliveryMethod?.Fee ?? 0;

            order.TotalAmount = order.Subtotal + order.Tax + order.ShippingFee;
            order.CreatedAt = DateTime.UtcNow;

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            return order;
        }

        public async Task<bool> UpdateStatusAsync(int id, OrderStatus status)
        {
            var order = await _context.Orders.FindAsync(id);
            if (order == null) return false;

            order.Status = status;
            order.UpdatedAt = DateTime.UtcNow;
            if (status == OrderStatus.Delivered)
                order.IsPaid = true;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> CancelAsync(int id)
        {
            return await UpdateStatusAsync(id, OrderStatus.Cancelled);
        }

        public async Task<decimal> GetTotalRevenueAsync()
        {
            return await _context.Orders.Where(o => o.IsPaid).SumAsync(o => o.TotalAmount);
        }

        public async Task<int> GetPendingCountAsync()
        {
            return await _context.Orders.CountAsync(o => o.Status == OrderStatus.Pending);
        }
    }
}
