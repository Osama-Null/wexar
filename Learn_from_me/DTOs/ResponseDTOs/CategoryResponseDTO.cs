namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Response DTO for a product category.  Exposes the identifier,
    /// name and optional description of a category to clients.  Does not
    /// include associated products.
    /// </summary>
    public class CategoryResponseDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
    }
}
