using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a saved address for a customer.  Users may store multiple
    /// addresses for shipping or contact purposes, each with its own phone
    /// number.  This is separate from ShippingAddress which is tied to
    /// individual orders.
    /// </summary>
    public class Address
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public Customer Customer { get; set; } = null!;
        [Required, StringLength(100)]
        public string Governorate { get; set; } = null!;
        [Required, StringLength(100)]
        public string Area { get; set; } = null!;
        [StringLength(50)]
        public string? Block { get; set; }
        [StringLength(100)]
        public string? Street { get; set; }
        [Required, StringLength(50)]
        public string HouseNumber { get; set; } = null!;
        [StringLength(200)]
        public string? AdditionalDetails { get; set; }
        [StringLength(8, MinimumLength = 8)]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? PhoneNumber { get; set; }
    }
}
