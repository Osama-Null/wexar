using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// DTO for updating an existing option group.
    /// All fields are optional; only supplied values will be applied.
    /// </summary>
    public class OptionGroupUpdateDTO
    {
        [StringLength(100)]
        public string? Name { get; set; }

        public bool? IsRequired { get; set; }
    }
}
