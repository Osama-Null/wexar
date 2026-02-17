using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Represents a group of options supplied when creating or updating a
    /// product.  Contains a name, a required flag, and a collection of
    /// options each with their own price.
    /// </summary>
    public class OptionGroupInputDTO
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = default!;
        public bool IsRequired { get; set; } = true;
        [MinLength(1, ErrorMessage = "At least one option is required.")]
        public List<OptionInputDTO> Options { get; set; } = new List<OptionInputDTO>();
    }
}