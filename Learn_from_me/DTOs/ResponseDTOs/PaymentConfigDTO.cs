namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Response DTO for payment configuration.
    /// </summary>
    public class PaymentConfigDTO
    {
        /// <summary>
        /// Whether online payment is currently enabled.
        /// </summary>
        public bool OnlinePaymentEnabled { get; set; }

        /// <summary>
        /// Message shown to customers when online payment is disabled.
        /// </summary>
        public string? DisabledMessage { get; set; }

        /// <summary>
        /// When the configuration was last updated.
        /// </summary>
        public DateTime UpdatedAt { get; set; }
    }
}
