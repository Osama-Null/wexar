using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.ViewModels.Public;

namespace Wexar.Services
{
    public class CartService : ICartService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ApplicationDbContext _context;
        private const string CartSessionKey = "WexarCart";

        public CartService(IHttpContextAccessor httpContextAccessor, ApplicationDbContext context)
        {
            _httpContextAccessor = httpContextAccessor;
            _context = context;
        }

        private ISession Session => _httpContextAccessor.HttpContext!.Session;

        public CartVm GetCart()
        {
            var cartJson = Session.GetString(CartSessionKey);
            if (string.IsNullOrEmpty(cartJson))
                return new CartVm();

            return JsonSerializer.Deserialize<CartVm>(cartJson) ?? new CartVm();
        }

        private void SaveCart(CartVm cart)
        {
            Session.SetString(CartSessionKey, JsonSerializer.Serialize(cart));
        }

        public async Task AddToCartAsync(int productId, int quantity, string? size, string? color)
        {
            var product = await _context.Products
                .Include(p => p.Store)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null) return;

            var cart = GetCart();
            var existingItem = cart.Items.FirstOrDefault(i => i.ProductId == productId && i.Size == size && i.Color == color);

            if (existingItem != null)
            {
                existingItem.Quantity += quantity;
            }
            else
            {
                var imageUrl = product.ImageUrls?.Split(',').FirstOrDefault()?.Trim();
                cart.Items.Add(new CartItemVm
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Price = product.Price,
                    Quantity = quantity,
                    Size = size,
                    Color = color,
                    ImageUrl = imageUrl,
                    StoreId = product.StoreId,
                    StoreName = product.Store.Name
                });
            }

            SaveCart(cart);
        }

        public void UpdateQuantity(int productId, int quantity)
        {
            var cart = GetCart();
            var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
            if (item != null)
            {
                if (quantity <= 0)
                    cart.Items.Remove(item);
                else
                    item.Quantity = quantity;
            }
            SaveCart(cart);
        }

        public void RemoveFromCart(int productId)
        {
            var cart = GetCart();
            cart.Items.RemoveAll(i => i.ProductId == productId);
            SaveCart(cart);
        }

        public void ClearCart()
        {
            Session.Remove(CartSessionKey);
        }

        public int GetCartItemCount()
        {
            return GetCart().Items.Sum(i => i.Quantity);
        }
    }
}
