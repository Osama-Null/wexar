namespace OvensHug.Models
{
    /// <summary>
    /// System-wide payment configuration. Only one record should exist.
    /// </summary>
    public class PaymentConfig
    {
        public int Id { get; set; }

        /// <summary>
        /// Whether online payment is enabled. When false, customers can only use cash.
        /// </summary>
        public bool OnlinePaymentEnabled { get; set; } = true;

        /// <summary>
        /// Optional message to show customers when online payment is disabled.
        /// </summary>
        public string? DisabledMessage { get; set; }

        /// <summary>
        /// When the configuration was last updated.
        /// </summary>
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
