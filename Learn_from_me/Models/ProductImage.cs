using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a single image associated with a product. Each product may have
    /// multiple images. The image path stores the relative URL under wwwroot. See
    /// Product.ProductImages navigation property for the relationship.
    /// </summary>
    public class ProductImage
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product Product { get; set; } = default!;
        /// <summary>
        /// Legacy field - stores relative URL under wwwroot for backward compatibility.
        /// New images should use <see cref="ImageKey"/> instead.
        /// </summary>
        [Required]
        public string Image { get; set; } = default!;
        /// <summary>
        /// R2 object key for the image (e.g., "products/123/main.webp").
        /// When set, signed URLs will be generated from this key instead of using
        /// the legacy <see cref="Image"/> field.
        /// </summary>
        public string? ImageKey { get; set; }
    }
}