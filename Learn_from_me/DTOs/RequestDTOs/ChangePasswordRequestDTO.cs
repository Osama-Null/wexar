using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    public class ChangePasswordRequestDTO
    {
        [Required(ErrorMessage = "*Enter current password")]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = null!;

        [Required(ErrorMessage = "*Enter new password")]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long")]
        public string NewPassword { get; set; } = null!;

        [Required(ErrorMessage = "*Re-enter new password")]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long")]
        [Compare("NewPassword", ErrorMessage = "*Passwords do not match")]
        public string ConfirmNewPassword { get; set; } = null!;
    }
}
