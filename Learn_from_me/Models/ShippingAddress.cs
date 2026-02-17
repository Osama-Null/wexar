using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class ShippingAddress
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;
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
    }
}
