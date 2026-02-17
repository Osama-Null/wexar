namespace OvensHug.Models
{
    /// <summary>
    /// Join entity linking a CartItem to a selected Option.
    /// Allows a cart item to have multiple selected options (one per OptionGroup).
    /// </summary>
    public class CartItemOption
    {
        public int Id { get; set; }

        public int CartItemId { get; set; }
        public CartItem CartItem { get; set; } = default!;

        public int OptionId { get; set; }
        public Option Option { get; set; } = default!;
    }
}
