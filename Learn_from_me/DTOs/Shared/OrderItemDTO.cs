namespace OvensHug.DTOs.Shared
{
    /// <summary>
    /// DTO for representing an order item with multiple option selections.
    /// </summary>
    public class OrderItemDTO
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }

        /// <summary>
        /// List of selected option IDs for this order item.
        /// </summary>
        public List<int> SelectedOptionIds { get; set; } = new List<int>();

        /// <summary>
        /// Unit price for the selected options (sum of all option prices).
        /// Only populated in responses, not required in requests.
        /// </summary>
        public decimal? Price { get; set; }
    }
}
