using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.Public
{
    public class CheckoutVm
    {
        [Required]
        [StringLength(200)]
        [Display(Name = "Full Name")]
        public string CustomerName { get; set; } = null!;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        [Phone]
        public string Phone { get; set; } = null!;

        [Required]
        [StringLength(500)]
        [Display(Name = "Shipping Address")]
        public string ShippingAddress { get; set; } = null!;

        [Required]
        [Display(Name = "Payment Method")]
        public string PaymentMethod { get; set; } = "COD";

        public int? DeliveryMethodId { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }

        public CartVm? Cart { get; set; }
        public List<DeliveryMethodVm>? DeliveryMethods { get; set; }
    }

    public class DeliveryMethodVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public decimal Fee { get; set; }
    }

    public class CheckoutResultVm
    {
        public int OrderId { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; }
        public string PaymentMethod { get; set; } = null!;
    }
}
