using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.StoreManager;

namespace Wexar.Areas.StoreManager.Controllers
{
    [Area("StoreManager")]
    [Authorize(Roles = "StoreManager,Admin")]
    public class OrdersController : Controller
    {
        private readonly IOrderService _orderService;
        private readonly IStoreService _storeService;
        private readonly UserManager<ApplicationUser> _userManager;

        public OrdersController(IOrderService orderService, IStoreService storeService, UserManager<ApplicationUser> userManager)
        {
            _orderService = orderService;
            _storeService = storeService;
            _userManager = userManager;
        }

        private async Task<int?> GetCurrentStoreIdAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return null;
            var stores = await _storeService.GetStoresByUserAsync(user.Id);
            return stores.FirstOrDefault()?.Id;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = await GetCurrentStoreIdAsync();
            if (storeId == null) return RedirectToAction("Register", "Shop");

            var orders = await _orderService.GetOrdersByStoreAsync(storeId.Value);
            var model = orders.Select(o => new StoreOrderListVm
            {
                Id = o.Id,
                CustomerName = o.CustomerName,
                Status = o.Status.ToString(),
                TotalAmount = o.TotalAmount,
                CreatedAt = o.CreatedAt,
                ItemCount = o.OrderItems.Count(oi => oi.Product.StoreId == storeId)
            }).ToList();

            return View(model);
        }

        public async Task<IActionResult> Details(int id)
        {
            var storeId = await GetCurrentStoreIdAsync();
            var order = await _orderService.GetByIdAsync(id);
            if (order == null) return NotFound();

            var model = new StoreOrderDetailsVm
            {
                Id = order.Id,
                CustomerName = order.CustomerName,
                CustomerEmail = order.CustomerEmail,
                CustomerPhone = order.CustomerPhone,
                ShippingAddress = order.ShippingAddress,
                Status = order.Status.ToString(),
                PaymentMethod = order.PaymentMethod,
                TotalAmount = order.TotalAmount,
                CreatedAt = order.CreatedAt,
                Items = order.OrderItems
                    .Where(oi => oi.Product.StoreId == storeId)
                    .Select(oi => new StoreOrderItemVm
                    {
                        ProductName = oi.ProductName,
                        Quantity = oi.Quantity,
                        UnitPrice = oi.UnitPrice,
                        TotalPrice = oi.TotalPrice
                    }).ToList()
            };

            ViewBag.Statuses = Enum.GetNames<OrderStatus>();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            if (Enum.TryParse<OrderStatus>(status, out var orderStatus))
            {
                await _orderService.UpdateStatusAsync(id, orderStatus);
                TempData["Success"] = "Order status updated.";
            }
            return RedirectToAction("Details", new { id });
        }
    }
}
