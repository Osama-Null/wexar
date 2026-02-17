using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// DTO used for updating an existing option (variant) on a product.  All
    /// properties are optional; only supplied values will be updated.  At
    /// least one of Name or Price must be provided when sending a request.
    /// </summary>
    public class OptionUpdateDTO
    {
        [StringLength(100)]
        public string? Name { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Price must be non-negative.")]
        public decimal? Price { get; set; }
    }
}