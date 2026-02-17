using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Represents an option supplied when creating or updating a product.  Each
    /// option has its own name and price which determines the unit price of
    /// the product when the option is selected.
    /// </summary>
    public class OptionInputDTO
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = default!;

        [Range(0, double.MaxValue, ErrorMessage = "Price must be non-negative.")]
        public decimal Price { get; set; }
    }
}