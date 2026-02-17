using OvensHug.Models;

namespace OvensHug.DTOs.ResponseDTOs
{
    public class ProductDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Description { get; set; } = null!;
        // DisplayPrice has been removed. Clients should calculate prices
        // based on the selected option's price when applicable.
        /// <summary>
        /// Optional category identifier. When null the product is uncategorized.
        /// </summary>
        public int? CategoryId { get; set; }

        /// <summary>
        /// Optional category name. When the product is not assigned to a
        /// category, this value will be null or empty.
        /// </summary>
        public string? CategoryName { get; set; }
        public bool InStock { get; set; }

        // Image has been removed. Clients should use the Images
        // collection to access all image URLs. The first entry in
        // Images may be treated as the primary image by clients.

        /// <summary>
        /// Collection of all image URLs associated with the product. The first
        /// entry should be treated as the primary image.
        /// </summary>
        public IEnumerable<string>? Images { get; set; }

        /// <summary>
        /// Option groups for this product.  Each product may have multiple
        /// groups of options (e.g., Size, Flavor) with individual pricing.
        /// When empty, the product has no selectable options.  Clients must
        /// display all options contained within each group.
        /// </summary>
        public List<OptionGroupDTO> OptionGroups { get; set; } = new();
    }
}
