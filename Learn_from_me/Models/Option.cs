using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a selectable option within an option group for a product.
    /// Each option has its own price which determines the base price of the
    /// product when that option is selected.  Quantity multiplies this price
    /// during checkout.
    /// </summary>
    public class Option
    {
        public int Id { get; set; }
        public int OptionGroupId { get; set; }
        public OptionGroup OptionGroup { get; set; } = default!;
        [Required, StringLength(100)]
        public string Name { get; set; } = default!;
        [Range(0, double.MaxValue)]
        public decimal Price { get; set; }
    }
}