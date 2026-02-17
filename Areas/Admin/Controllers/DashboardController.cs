using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Authorization;
using Wexar.Data;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var model = new AdminOverviewVm
            {
                TotalUsers = await _context.Users.CountAsync(),
                TotalStores = await _context.Stores.CountAsync(),
                ActiveStores = await _context.Stores.CountAsync(s => s.IsActive),
                TotalProducts = await _context.Products.CountAsync(),
                TotalOrders = await _context.Orders.CountAsync(),
                PendingOrders = await _context.Orders.CountAsync(o => o.Status == Models.OrderStatus.Pending),
                TotalRevenue = await _context.Orders.Where(o => o.IsPaid).SumAsync(o => o.TotalAmount),
                RecentOrders = await _context.Orders
                    .OrderByDescending(o => o.CreatedAt)
                    .Take(10)
                    .Select(o => new RecentOrderVm
                    {
                        Id = o.Id,
                        CustomerName = o.CustomerName,
                        Status = o.Status.ToString(),
                        TotalAmount = o.TotalAmount,
                        CreatedAt = o.CreatedAt
                    }).ToListAsync(),
                TopStores = await _context.Stores
                    .Where(s => s.IsActive)
                    .Select(s => new TopStoreVm
                    {
                        Id = s.Id,
                        Name = s.Name,
                        OrderCount = s.Products.SelectMany(p => p.OrderItems).Count(),
                        Revenue = s.Products.SelectMany(p => p.OrderItems).Sum(oi => oi.TotalPrice)
                    })
                    .OrderByDescending(s => s.Revenue)
                    .Take(5)
                    .ToListAsync()
            };

            return View(model);
        }
    }
}
