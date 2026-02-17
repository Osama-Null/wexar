namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Represents a selectable option returned in product responses.  Includes
    /// the option identifier, name, and price.  Clients use this DTO to
    /// display available options and determine the price when an option is
    /// selected.
    /// </summary>
    public class OptionDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public decimal Price { get; set; }
    }
}