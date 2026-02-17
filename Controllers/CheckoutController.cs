using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.Public;

namespace Wexar.Controllers
{
    [Authorize]
    public class CheckoutController : Controller
    {
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public CheckoutController(ICartService cartService, IOrderService orderService,
            UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _cartService = cartService;
            _orderService = orderService;
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var cart = _cartService.GetCart();
            if (!cart.Items.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index", "Cart");
            }

            var user = await _userManager.GetUserAsync(User);
            var deliveryMethods = await _context.DeliveryMethods
                .Where(d => d.IsActive)
                .Select(d => new DeliveryMethodVm { Id = d.Id, Name = d.Name, Description = d.Description, Fee = d.Fee })
                .ToListAsync();

            var model = new CheckoutVm
            {
                CustomerName = user != null ? $"{user.FirstName} {user.LastName}" : "",
                Email = user?.Email ?? "",
                Phone = user?.PhoneNumber ?? "",
                Cart = cart,
                DeliveryMethods = deliveryMethods
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(CheckoutVm model)
        {
            var cart = _cartService.GetCart();
            if (!cart.Items.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index", "Cart");
            }

            if (!ModelState.IsValid)
            {
                model.Cart = cart;
                model.DeliveryMethods = await _context.DeliveryMethods
                    .Where(d => d.IsActive)
                    .Select(d => new DeliveryMethodVm { Id = d.Id, Name = d.Name, Description = d.Description, Fee = d.Fee })
                    .ToListAsync();
                return View("Index", model);
            }

            var user = await _userManager.GetUserAsync(User);
            var customer = user != null
                ? await _context.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == user.Id)
                : null;

            var order = new Order
            {
                CustomerId = customer?.Id,
                CustomerName = model.CustomerName,
                CustomerEmail = model.Email,
                CustomerPhone = model.Phone,
                ShippingAddress = model.ShippingAddress,
                PaymentMethod = model.PaymentMethod,
                DeliveryMethodId = model.DeliveryMethodId,
                OrderItems = cart.Items.Select(i => new OrderItem
                {
                    ProductId = i.ProductId,
                    ProductName = i.ProductName,
                    Quantity = i.Quantity,
                    UnitPrice = i.Price,
                    TotalPrice = i.Price * i.Quantity,
                    Size = i.Size,
                    Color = i.Color
                }).ToList()
            };

            var createdOrder = await _orderService.CreateAsync(order);
            _cartService.ClearCart();

            return RedirectToAction("Success", new { id = createdOrder.Id });
        }

        public async Task<IActionResult> Success(int id)
        {
            var order = await _orderService.GetByIdAsync(id);
            if (order == null) return NotFound();

            var model = new CheckoutResultVm
            {
                OrderId = order.Id,
                TotalAmount = order.TotalAmount,
                CreatedAt = order.CreatedAt,
                PaymentMethod = order.PaymentMethod
            };

            return View(model);
        }
    }
}
