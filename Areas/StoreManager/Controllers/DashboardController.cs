using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.StoreManager;

namespace Wexar.Areas.StoreManager.Controllers
{
    [Area("StoreManager")]
    [Authorize(Roles = "StoreManager,Admin")]
    public class DashboardController : Controller
    {
        private readonly IStoreService _storeService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public DashboardController(IStoreService storeService, UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _storeService = storeService;
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            var stores = await _storeService.GetStoresByUserAsync(user.Id);
            if (!stores.Any())
                return RedirectToAction("Register", "Shop");

            var store = stores.First();
            var pendingOrders = await _context.Orders
                .Where(o => o.OrderItems.Any(oi => oi.Product.StoreId == store.Id) && o.Status == OrderStatus.Pending)
                .CountAsync();

            var totalOrders = await _context.Orders
                .Where(o => o.OrderItems.Any(oi => oi.Product.StoreId == store.Id))
                .CountAsync();

            var revenue = await _context.OrderItems
                .Where(oi => oi.Product.StoreId == store.Id)
                .SumAsync(oi => oi.TotalPrice);

            var lowStock = await _context.StoreInventories
                .Where(si => si.StoreId == store.Id && si.QuantityInStock <= si.ReorderLevel)
                .CountAsync();

            var model = new StoreDashboardVm
            {
                StoreId = store.Id,
                StoreName = store.Name,
                TotalProducts = store.Products.Count,
                TotalOrders = totalOrders,
                PendingOrders = pendingOrders,
                Revenue = revenue,
                LowStockCount = lowStock,
                StaffCount = store.StoreUsers?.Count ?? 0
            };

            return View(model);
        }
    }
}
