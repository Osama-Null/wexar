namespace OvensHug.DTOs.ResponseDTOs
{
    public class MfaSetupResponseDTO
    {
        public string SecretKey { get; set; } = null!;

        public string QrCodeUri { get; set; } = null!;

        public List<string> RecoveryCodes { get; set; } = new();
    }
}
