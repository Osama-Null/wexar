using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request DTO for updating payment configuration.
    /// </summary>
    public class PaymentConfigUpdateDTO
    {
        /// <summary>
        /// Whether online payment should be enabled.
        /// </summary>
        [Required]
        public bool OnlinePaymentEnabled { get; set; }

        /// <summary>
        /// Optional message to show customers when online payment is disabled.
        /// </summary>
        [MaxLength(500)]
        public string? DisabledMessage { get; set; }
    }
}
