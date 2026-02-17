using System.Collections.Generic;

namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Represents a group of options returned in product responses.  Contains
    /// the group identifier, name, required flag, and the available
    /// options within the group.
    /// </summary>
    public class OptionGroupDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public bool IsRequired { get; set; }
        public IEnumerable<OptionDTO> Options { get; set; } = new List<OptionDTO>();
    }
}