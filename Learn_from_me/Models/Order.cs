using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class Order
    {
        public int Id { get; set; }
        /// <summary>
        /// Customer identifier if the order was placed by an authenticated user.  Null
        /// for guest orders.  Guests do not have a Customer record but instead store
        /// their contact snapshot on the order.
        /// </summary>
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public DateTime OrderDate { get; set; }

        /// <summary>
        /// Sum of all order items (excluding delivery fee).
        /// </summary>
        public decimal Subtotal { get; set; }

        /// <summary>
        /// Delivery fee in KWD (3 decimal places).
        /// </summary>
        public decimal DeliveryFee { get; set; }

        /// <summary>
        /// Total amount = Subtotal + DeliveryFee.
        /// </summary>
        public decimal TotalAmount { get; set; }
        [Required]
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public int ShippingAddressId { get; set; }
        public ShippingAddress ShippingAddress { get; set; } = null!;
        public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>(); // Initialized
        public Payment? Payment { get; set; }

        /// <summary>
        /// Contact snapshot for the party who placed the order.  For guest
        /// checkouts the CustomerId will be null and these fields contain
        /// the guest's details.  For authenticated users these fields are a
        /// denormalized copy of their customer profile at the time of
        /// ordering.
        /// </summary>
        [MaxLength(200)]
        public string? ContactName { get; set; }
        [MaxLength(256)]
        public string? ContactEmail { get; set; }
        [MaxLength(8)]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? ContactPhone { get; set; }

        /// <summary>
        /// Indicates how the customer intends to pay for this order.  Cash
        /// payments are collected upon delivery.  Online payments require
        /// external processing via the configured provider and will be
        /// confirmed via a callback.
        /// </summary>
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

        /// <summary>
        /// True if the order has been fully paid.  For cash orders this will
        /// remain false until the delivery agent records payment.  For
        /// online orders this is updated by the payment callback when the
        /// provider confirms successful payment.
        /// </summary>
        public bool IsPaid { get; set; } = false;

        /// <summary>
        /// Optional instructions or notes provided by the customer when
        /// placing the order.  Examples include requests to call upon
        /// arrival or specific handling instructions.
        /// </summary>
        public string? Note { get; set; }

        /// <summary>
        /// Optional requested delivery date.  When specified, the dispatch/delivery
        /// service should aim to deliver the order on this date.  If null, the
        /// order should be delivered as soon as possible.  This value is stored
        /// as a date without time information.
        /// </summary>
        public DateOnly? RequestedDeliveryDate { get; set; }
        public ICollection<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
        public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();

        /// <summary>
        /// A unique, high-entropy token generated when initiating payment.  This token
        /// is embedded in the callback URL and verified when the payment provider
        /// redirects back to prevent spoofed callbacks.
        /// </summary>
        [MaxLength(64)]
        public string? CallbackToken { get; set; }

        /// <summary>
        /// The TrackId returned by the payment provider when initiating payment.
        /// Used to verify callback authenticity and retrieve payment status.
        /// </summary>
        [MaxLength(128)]
        public string? PaymentTrackId { get; set; }
    }
}
public enum OrderStatus
{
    Pending = 0,
    Processing = 1,
    PickedUp = 2,
    Delivered = 3,
    Cancelled = 4
}

/// <summary>
/// How the customer will pay for the order.
/// Cash  = pay-on-delivery/collection.
/// Online = pay via payment gateway (e.g., KNET/Upayment).
/// </summary>
public enum PaymentMethod
{
    Cash = 0,
    Online = 1
}
