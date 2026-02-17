using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// DTO used for updating an existing product. All fields are optional;
    /// only supplied values will be applied. When ImageFiles is provided,
    /// the existing images will be replaced entirely. If no ImageFiles
    /// are supplied, the existing images remain unchanged.
    /// </summary>
    public class ProductUpdateDTO
    {
        [StringLength(100)]
        public string? Name { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        public int? CategoryId { get; set; }

        /// <summary>
        /// Legacy single option group for backward compatibility.
        /// Use OptionGroups (plural) for multiple groups.
        /// If both are provided, OptionGroups takes precedence.
        /// </summary>
        [Obsolete("Use OptionGroups instead for multiple option group support")]
        public OptionGroupInputDTO? OptionGroup { get; set; }

        /// <summary>
        /// Replacement option groups for this product. When provided, all
        /// existing option groups and options will be removed and
        /// replaced with the supplied groups. Each group must include at
        /// least one option. When null the option groups remain unchanged.
        /// </summary>
        public List<OptionGroupInputDTO>? OptionGroups { get; set; }

        /// <summary>
        /// When provided this value toggles the in-stock status of the
        /// product. A value of true marks the product as available for
        /// purchase; false hides it from listing and prevents new orders.
        /// If null, the current in-stock status remains unchanged.
        /// </summary>
        public bool? InStock { get; set; }
    }
}