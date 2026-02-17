using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request DTO for a delivery agent to self-claim an available order.
    /// </summary>
    public class ClaimOrderRequestDTO
    {
        /// <summary>
        /// The ID of the order to claim.
        /// </summary>
        [Required]
        public int OrderId { get; set; }
    }
}
