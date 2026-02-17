namespace OvensHug.DTOs.ResponseDTOs
{
    public class VerificationRequiredResponseDTO
    {
        public bool RequiresVerification { get; set; }
        public string? Email { get; set; }
    }
}
