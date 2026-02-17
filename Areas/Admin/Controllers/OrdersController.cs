using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wexar.Authorization;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class OrdersController : Controller
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        public async Task<IActionResult> Index(string? status)
        {
            var orders = await _orderService.GetAllOrdersAsync(status);
            var model = orders.Select(o => new AdminOrderListVm
            {
                Id = o.Id,
                CustomerName = o.CustomerName,
                CustomerEmail = o.CustomerEmail,
                Status = o.Status.ToString(),
                TotalAmount = o.TotalAmount,
                IsPaid = o.IsPaid,
                CreatedAt = o.CreatedAt,
                ItemCount = o.OrderItems.Count
            }).ToList();

            ViewBag.SelectedStatus = status;
            ViewBag.Statuses = Enum.GetNames<OrderStatus>();
            return View(model);
        }

        public async Task<IActionResult> Details(int id)
        {
            var order = await _orderService.GetByIdAsync(id);
            if (order == null) return NotFound();

            var model = new AdminOrderDetailsVm
            {
                Id = order.Id,
                CustomerName = order.CustomerName,
                CustomerEmail = order.CustomerEmail,
                CustomerPhone = order.CustomerPhone,
                ShippingAddress = order.ShippingAddress,
                Status = order.Status.ToString(),
                PaymentMethod = order.PaymentMethod,
                IsPaid = order.IsPaid,
                Subtotal = order.Subtotal,
                Tax = order.Tax,
                ShippingFee = order.ShippingFee,
                TotalAmount = order.TotalAmount,
                CreatedAt = order.CreatedAt,
                Items = order.OrderItems.Select(oi => new AdminOrderItemVm
                {
                    ProductName = oi.ProductName,
                    StoreName = oi.Product?.Store?.Name ?? "",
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
