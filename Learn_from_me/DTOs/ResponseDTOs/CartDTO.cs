using OvensHug.DTOs.Shared;

namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// DTO returned when fetching a cart.  Contains cart identifier, optional
    /// customer association and a list of items with product information.
    /// </summary>
    public class CartDTO
    {
        public Guid Id { get; set; }
        public int? CustomerId { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<CartItemDTO> Items { get; set; } = new List<CartItemDTO>();
    }
}
