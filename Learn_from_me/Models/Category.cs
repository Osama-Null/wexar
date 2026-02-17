using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a product category.  Categories are stored in the database
    /// rather than being defined as an enum so that new categories can be
    /// added or removed without recompiling the application.  Only owners
    /// and developers are allowed to create, update, or delete categories.
    /// </summary>
    public class Category
    {
        public int Id { get; set; }
        [Required, StringLength(100)]
        public string Name { get; set; } = null!;
        [StringLength(500)]
        public string? Description { get; set; }
        public ICollection<Product> Products { get; set; } = new List<Product>();

        // Concurrency token removed: categories are updated without
        // requiring If-Match headers. If concurrent updates occur,
        // the last write wins. To restore optimistic concurrency
        // handling, add a RowVersion property with the [Timestamp]
        // attribute.
        // public byte[] RowVersion { get; set; }
    }
}
