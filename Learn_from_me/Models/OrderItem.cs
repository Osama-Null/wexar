using System.ComponentModel.DataAnnotations.Schema;

namespace OvensHug.Models
{
    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order Order { get; set; } = default!;
        public int ProductId { get; set; }
        public Product Product { get; set; } = default!;
        public int Quantity { get; set; }

        /// <summary>
        /// Collection of selected options for this order item.  Preserves
        /// the customer's option selections at the time of order creation.
        /// </summary>
        public ICollection<OrderItemOption> SelectedOptions { get; set; } = new List<OrderItemOption>();

        /// <summary>
        /// Unit price for the selected options (sum of all option prices).
        /// Stored here for historical accuracy; if option prices change later,
        /// existing orders retain the original price.
        /// </summary>
        public decimal Price { get; set; }
    }
}
