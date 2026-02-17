using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a single product entry in a shopping cart.  Each item references
    /// a product and stores the quantity selected.  Pricing is calculated at the
    /// time of order creation based on the selected options.
    /// </summary>
    public class CartItem
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public Guid CartId { get; set; }
        public Cart Cart { get; set; } = default!;
        public int ProductId { get; set; }
        public Product Product { get; set; } = default!;
        public int Quantity { get; set; }

        /// <summary>
        /// Collection of selected options for this cart item.  Each required
        /// OptionGroup must have exactly one option selected.  The sum of
        /// option prices determines the unit price at checkout.
        /// </summary>
        public ICollection<CartItemOption> SelectedOptions { get; set; } = new List<CartItemOption>();
    }
}
