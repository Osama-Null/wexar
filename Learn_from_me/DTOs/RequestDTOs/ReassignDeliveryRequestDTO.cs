using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class ReassignDeliveryRequestDTO
    {
        [Required]
        public string NewDeliveryAgentId { get; set; } = null!;

        public string? Reason { get; set; }
    }
}
