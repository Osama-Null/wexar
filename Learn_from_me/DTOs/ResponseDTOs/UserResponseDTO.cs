namespace OvensHug.DTOs.ResponseDTOs
{
    public class UserResponseDTO
    {
        public string? Email { get; set; }
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public string? Phone { get; set; }
    }
}
