using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class Customer
    {
        public int Id { get; set; }
        [Required, StringLength(100)]
        public string Name { get; set; } = null!;
        [Required, EmailAddress, StringLength(255)]
        public string Email { get; set; } = null!;
        [StringLength(8, MinimumLength = 8)]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? PhoneNumber { get; set; }
        public string ApplicationUserId { get; set; } = null!;
        public ApplicationUser ApplicationUser { get; set; } = null!;
        public ICollection<Order> Orders { get; set; } = new List<Order>();
        public ICollection<Cart> Carts { get; set; } = new List<Cart>();
        public ICollection<Address> Addresses { get; set; } = new List<Address>();
    }
}
