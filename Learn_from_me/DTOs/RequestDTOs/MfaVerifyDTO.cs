using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class MfaVerifyDTO
    {
        [Required(ErrorMessage = "TOTP code is required")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "TOTP code must be exactly 6 digits")]
        public string TotpCode { get; set; } = null!;
    }
}
