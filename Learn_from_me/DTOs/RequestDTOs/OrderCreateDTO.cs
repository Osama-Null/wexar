using System.ComponentModel.DataAnnotations;
using OvensHug.DTOs.Shared;
using OvensHug.Models;

namespace OvensHug.DTOs.RequestDTOs
{
    public class OrderCreateDTO
    {
        /// <summary>
        /// Items being purchased when not converting from an existing cart.
        /// Only used when CartId is null.  Each item specifies the product,
        /// selected option and quantity.
        /// </summary>
        public List<OrderItemDTO>? OrderItems { get; set; }

        /// <summary>
        /// Optional identifier of a previously created cart to convert into an
        /// order.  When provided, OrderItems should be null.
        /// </summary>
        public Guid? CartId { get; set; }

        /// <summary>
        /// Required shipping address for the order.
        /// </summary>
        public ShippingAddressDTO ShippingAddress { get; set; } = null!;

        /// <summary>
        /// Guest name used when the order is placed by an unauthenticated user.
        /// Ignored for authenticated customers. Must be 2-100 characters.
        /// </summary>
        [StringLength(100, MinimumLength = 2, ErrorMessage = "GuestName must be between 2 and 100 characters")]
        [RegularExpression(@"^[^_]+$", ErrorMessage = "GuestName cannot contain underscores")]
        public string? GuestName { get; set; }

        /// <summary>
        /// Guest email used when the order is placed by an unauthenticated user.
        /// Ignored for authenticated customers.
        /// </summary>
        public string? GuestEmail { get; set; }

        /// <summary>
        /// Guest phone number used when the order is placed by an unauthenticated user.
        /// Must be exactly 8 digits (Kuwait phone number format).
        /// </summary>
        [Phone(ErrorMessage = "Invalid phone number format")]
        [StringLength(8, MinimumLength = 8, ErrorMessage = "Phone number must be exactly 8 digits")]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? GuestPhone { get; set; }

        /// <summary>
        /// Method of payment for the order.  Cash orders are paid upon
        /// delivery.  Online orders require a subsequent payment callback.
        /// Defaults to cash when not specified.
        /// </summary>
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

        /// <summary>
        /// Optional instructions or notes provided by the customer when
        /// placing the order.  Examples include requests to call upon
        /// arrival or specific handling instructions.
        /// </summary>
        public string? Note { get; set; }

        /// <summary>
        /// Optional requested delivery date.  When specified, the
        /// dispatch/delivery service should aim to deliver the order at or
        /// around this moment.  If null, the order will be delivered as
        /// soon as possible.  The date should be provided in the
        /// customer's local timezone and encoded as ISO 8601 (e.g., "2025-09-30T14:30:00").
        /// </summary>
        public DateOnly? RequestedDeliveryDate { get; set; }
    }
}
