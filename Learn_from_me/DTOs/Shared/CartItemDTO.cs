namespace OvensHug.DTOs.Shared
{
    /// <summary>
    /// DTO for representing a cart item with multiple option selections.
    /// </summary>
    public class CartItemDTO
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }

        /// <summary>
        /// List of selected option IDs for this cart item.  Each required
        /// OptionGroup must have exactly one option selected.  The sum of
        /// option prices determines the unit price of the item.
        /// </summary>
        public List<int> SelectedOptionIds { get; set; } = new List<int>();
    }
}
