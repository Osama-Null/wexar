namespace Wexar.ViewModels.Public
{
    public class CartVm
    {
        public List<CartItemVm> Items { get; set; } = new();
        public decimal Subtotal => Items.Sum(i => i.TotalPrice);
        public decimal DeliveryFee { get; set; }
        public decimal Tax => Subtotal * 0.05m;
        public decimal Total => Subtotal + DeliveryFee + Tax;
    }

    public class CartItemVm
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = null!;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public decimal TotalPrice => Price * Quantity;
        public string? Size { get; set; }
        public string? Color { get; set; }
        public string? ImageUrl { get; set; }
        public int StoreId { get; set; }
        public string StoreName { get; set; } = null!;
    }
}
