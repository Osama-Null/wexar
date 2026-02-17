using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request DTO used when updating a product category. All fields are optional
    /// to support partial updates. When a property is null it will be left
    /// unchanged on the entity.
    /// </summary>
    public class CategoryUpdateDTO
    {
        /// <summary>
        /// New name for the category. Leave null to keep the current name. If
        /// provided, it must not exceed 100 characters.
        /// </summary>
        [StringLength(100)]
        public string? Name { get; set; }

        /// <summary>
        /// New description for the category. Leave null to keep the current
        /// description. If provided, it must not exceed 500 characters.
        /// </summary>
        [StringLength(500)]
        public string? Description { get; set; }
    }
}