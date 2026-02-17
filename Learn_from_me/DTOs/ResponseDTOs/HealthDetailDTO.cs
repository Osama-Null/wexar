namespace OvensHug.DTOs.ResponseDTOs
{
    public class HealthDetailDTO
    {
        public string Status { get; set; } = null!;

        public Dictionary<string, ComponentHealthDTO> Checks { get; set; } = new();

        public DateTime Timestamp { get; set; }
    }
}
