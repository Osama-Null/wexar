namespace OvensHug.DTOs.ResponseDTOs
{
    public class RefundDTO
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = null!;
        public string Status { get; set; } = null!;

        /// <summary>
        /// The type of refund that was issued (ProductRefund, FullRefund, CustomRefund).
        /// </summary>
        public string RefundType { get; set; } = null!;

        /// <summary>
        /// Portion of the refund attributed to product subtotal.
        /// </summary>
        public decimal SubtotalRefunded { get; set; }

        /// <summary>
        /// Portion of the refund attributed to delivery fee.
        /// </summary>
        public decimal DeliveryFeeRefunded { get; set; }

        public string? Reason { get; set; }
        public string? RefundOrderId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
    }
}
