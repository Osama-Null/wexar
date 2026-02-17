using OvensHug.DTOs.Shared;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request object for creating or updating a cart.  When CartId is null, a
    /// new cart will be created.  When specified, the existing cart will be
    /// updated with the provided items.
    /// </summary>
    public class CartUpdateDTO
    {
        public Guid? CartId { get; set; }
        public List<CartItemDTO> Items { get; set; } = new List<CartItemDTO>();
    }
}
