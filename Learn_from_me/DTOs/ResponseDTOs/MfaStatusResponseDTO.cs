namespace OvensHug.DTOs.ResponseDTOs
{
    public class MfaStatusResponseDTO
    {
        public bool MfaEnabled { get; set; }
        public DateTimeOffset? LastMfaAt { get; set; }
    }
}
