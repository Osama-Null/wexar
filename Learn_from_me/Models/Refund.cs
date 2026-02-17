namespace OvensHug.Models
{
    public enum RefundStatus
    {
        Pending,
        Processing,
        Completed,
        Failed,
        Cancelled
    }

    /// <summary>
    /// Defines the type of refund, which determines how the amount is calculated
    /// and what authorization is required.
    /// </summary>
    public enum RefundType
    {
        /// <summary>
        /// Refunds the product subtotal only (excludes delivery fee).
        /// Available to any admin with order management permissions.
        /// </summary>
        ProductRefund = 0,

        /// <summary>
        /// Refunds the full order amount including delivery fee.
        /// Not allowed if order status is Delivered (delivery service was provided).
        /// Available to any admin with order management permissions.
        /// </summary>
        FullRefund = 1,

        /// <summary>
        /// Refunds a custom amount specified by the admin.
        /// Only available to Owner role. Amount cannot exceed remaining refundable.
        /// For delivered orders, cannot exceed remaining subtotal (no delivery fee refund).
        /// </summary>
        CustomRefund = 2
    }

    public class Refund
    {
        public int Id { get; set; }
        public int PaymentId { get; set; }
        public Payment Payment { get; set; } = null!;
        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        /// <summary>
        /// Total refund amount = SubtotalRefunded + DeliveryFeeRefunded.
        /// </summary>
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "KWD";
        public RefundStatus Status { get; set; } = RefundStatus.Pending;

        /// <summary>
        /// The type of refund that was issued.
        /// </summary>
        public RefundType RefundType { get; set; } = RefundType.ProductRefund;

        /// <summary>
        /// Portion of the refund attributed to product subtotal.
        /// </summary>
        public decimal SubtotalRefunded { get; set; }

        /// <summary>
        /// Portion of the refund attributed to delivery fee.
        /// </summary>
        public decimal DeliveryFeeRefunded { get; set; }

        public string? UpOrderId { get; set; }
        public string? RefundOrderId { get; set; }
        public string? RefundArn { get; set; }

        public string? Reason { get; set; }
        public string? InitiatedBy { get; set; }
        public string? ErrorMessage { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ProcessedAt { get; set; }
    }
}
