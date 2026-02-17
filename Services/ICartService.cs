using Wexar.ViewModels.Public;

namespace Wexar.Services
{
    public interface ICartService
    {
        CartVm GetCart();
        Task AddToCartAsync(int productId, int quantity, string? size, string? color);
        void UpdateQuantity(int productId, int quantity);
        void RemoveFromCart(int productId);
        void ClearCart();
        int GetCartItemCount();
    }
}
