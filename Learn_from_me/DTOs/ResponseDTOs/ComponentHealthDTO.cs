namespace OvensHug.DTOs.ResponseDTOs
{
    public class ComponentHealthDTO
    {
        public string Name { get; set; } = null!;

        public string Status { get; set; } = null!;

        public string Duration { get; set; } = null!;

        public string? Description { get; set; }
    }
}
