using OvensHug.Models;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class ProductInputDTO
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = null!;
        [StringLength(500)]
        public string? Description { get; set; }

        /// <summary>
        /// Optional category identifier. Products may be created without a
        /// category. When null the product is uncategorized.
        /// </summary>
        public int? CategoryId { get; set; }

        /// <summary>
        /// Legacy single option group for backward compatibility.
        /// Use OptionGroups (plural) for multiple groups.
        /// If both are provided, OptionGroups takes precedence.
        /// </summary>
        [Obsolete("Use OptionGroups instead for multiple option group support")]
        public OptionGroupInputDTO? OptionGroup { get; set; }

        /// <summary>
        /// Multiple option groups for this product. Each product can have
        /// multiple groups (e.g., "Size", "Flavor", "Toppings").
        /// Each group contains options with individual pricing.
        /// The customer selects one option from each required group.
        /// </summary>
        public List<OptionGroupInputDTO>? OptionGroups { get; set; }

        /// <summary>
        /// Indicates whether the product is currently in stock.  When set to
        /// false the product will not appear in search results and cannot be
        /// added to the cart.  Defaults to true.
        /// </summary>
        public bool InStock { get; set; } = true;
    }
}
