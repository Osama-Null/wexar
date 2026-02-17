using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request DTO used when creating or updating a product category.  Validates
    /// that the name is provided and within the maximum length.  Description
    /// is optional.
    /// </summary>
    public class CategoryRequestDTO
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = null!;
        [StringLength(500)]
        public string? Description { get; set; }
    }
}
