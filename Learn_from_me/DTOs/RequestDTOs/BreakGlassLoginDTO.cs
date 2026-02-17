using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class BreakGlassLoginDTO
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters")]
        public string Email { get; set; } = null!;

        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, ErrorMessage = "Password cannot exceed 100 characters")]
        public string Password { get; set; } = null!;

        [Required(ErrorMessage = "TOTP code is required")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "TOTP code must be exactly 6 digits")]
        public string TotpCode { get; set; } = null!;
    }
}
