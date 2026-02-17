using OvensHug.DTOs.Shared;
using OvensHug.Models;

namespace OvensHug.DTOs.ResponseDTOs
{
    public class OrderDTO
    {
        public int Id { get; set; }
        // Nullable:  null indicates guest order.
        public int? CustomerId { get; set; }
        public DateTime OrderDate { get; set; }

        /// <summary>
        /// Sum of all order items (excluding delivery fee).
        /// </summary>
        public decimal Subtotal { get; set; }

        /// <summary>
        /// Delivery fee in KWD.
        /// </summary>
        public decimal DeliveryFee { get; set; }

        /// <summary>
        /// Total amount = Subtotal + DeliveryFee.
        /// </summary>
        public decimal TotalAmount { get; set; }
        public OrderStatus Status { get; set; }
        public ShippingAddressDTO? ShippingAddress { get; set; }
        public List<OrderItemDTO> OrderItems { get; set; } = null!;

        /// <summary>
        /// Method of payment for this order.  Cash indicates payment will be
        /// collected upon delivery.  Online indicates that payment is
        /// processed via an external provider.
        /// </summary>
        public PaymentMethod PaymentMethod { get; set; }

        /// <summary>
        /// True if the order has been fully paid.  For cash orders this
        /// remains false until payment is collected.
        /// </summary>
        public bool IsPaid { get; set; }

        /// <summary>
        /// Optional instructions or notes provided by the customer when
        /// placing the order.
        /// </summary>
        public string? Note { get; set; }

        // Contact snapshot (guest or denormalized user)
        public string? ContactName { get; set; }
        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }

        /// <summary>
        /// Requested delivery date provided at checkout.  Null if
        /// the customer requested immediate delivery (ASAP).  Represented in the
        /// customer's local timezone.
        /// </summary>
        public DateOnly? RequestedDeliveryDate { get; set; }

        /// <summary>
        /// Full delivery assignment details if one exists. Null if the order
        /// has not been assigned to any delivery agent.
        /// </summary>
        public DeliveryAssignmentDTO? DeliveryAssignment { get; set; }

        public List<OrderStatusHistoryDTO> StatusHistory { get; set; } = new();

        /// <summary>
        /// Role of the customer who placed the order.
        /// "Guest" for guest orders, or the actual role name (e.g., "User", "Admin", "Employee")
        /// for authenticated orders.
        /// </summary>
        public string? CustomerRole { get; set; }

        /// <summary>
        /// Summary of refund status for this order. Null for orders that have no refund activity.
        /// </summary>
        public RefundSummaryDTO? RefundSummary { get; set; }

        /// <summary>
        /// Payment transaction history for this order. Populated for admin endpoints.
        /// </summary>
        public List<PaymentTransactionDTO>? PaymentTransactions { get; set; }
    }
}
