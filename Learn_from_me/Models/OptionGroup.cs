using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a group of options for a product, such as "Pack Size" or "Flavor".
    /// Each group belongs to a product and may be marked as required.  Option
    /// groups contain one or more options that the customer can select from
    /// when adding the product to their cart.
    /// </summary>
    public class OptionGroup
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product Product { get; set; } = default!;
        [Required, StringLength(100)]
        public string Name { get; set; } = default!;
        /// <summary>
        /// Indicates whether the customer must select an option from this group
        /// before adding the product to the cart.  Required groups cannot be
        /// left unselected.
        /// </summary>
        public bool IsRequired { get; set; } = true;
        public ICollection<Option> Options { get; set; } = new List<Option>();
    }
}