using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class Product
    {
        public int Id { get; set; }
        [Required, StringLength(100)]
        public string Name { get; set; } = null!;
        [StringLength(500)]
        public string? Description { get; set; }
        /// <summary>
        /// Optional category identifier for this product. Products may exist
        /// without being assigned to any category. When null, the product
        /// is considered uncategorized.
        /// </summary>
        public int? CategoryId { get; set; }

        /// <summary>
        /// Optional navigation to the category. This may be null when the
        /// product has not been assigned to a category. EF will handle the
        /// foreign key automatically based on <see cref="CategoryId"/>.
        /// </summary>
        public Category? Category { get; set; }

        public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
        // A legacy single image property retained for backward compatibility. New
        // APIs use the ProductImages collection instead. When adding multiple
        // images the first uploaded image will populate this field for clients
        // that have not yet been updated.
        public string? Image { get; set; }

        /// <summary>
        /// Collection of images associated with this product. Use this
        /// navigation property for retrieving all images. When creating
        /// or updating products the ProductsController will populate this
        /// collection.
        /// </summary>
        public ICollection<ProductImage> ProductImages { get; set; } = new List<ProductImage>();

        /// <summary>
        /// Collection of option groups associated with this product.  Each group
        /// contains multiple options with their own pricing.  The customer
        /// selects exactly one option from each required group before adding
        /// the product to the cart.
        /// </summary>
        public ICollection<OptionGroup> OptionGroups { get; set; } = new List<OptionGroup>();

        /// <summary>
        /// Indicates whether the product is currently in stock and available
        /// for purchase.  If false, the product should not appear in search
        /// results and cannot be added to the cart.  Stock quantity is
        /// maintained internally but exposed as a simple boolean to clients.
        /// </summary>
        public bool InStock { get; set; } = true;
        // Concurrency token removed: the application no longer uses
        // optimistic concurrency with ETags/If-Match. If concurrent
        // updates occur, the last write will win. Consider re-enabling
        // concurrency tokens in the future if needed.
        // public byte[] RowVersion { get; set; }
    }
}
