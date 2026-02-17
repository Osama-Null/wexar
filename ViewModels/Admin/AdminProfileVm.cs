using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Wexar.ViewModels.Admin
{
    public class AdminProfileVm
    {
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string? ProfileImageUrl { get; set; }
        public List<string> Roles { get; set; } = new();
        public DateTime MemberSince { get; set; }
    }

    public class ChangePasswordVm
    {
        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string CurrentPassword { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8)]
        [Display(Name = "New Password")]
        public string NewPassword { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm New Password")]
        [Compare("NewPassword")]
        public string ConfirmNewPassword { get; set; } = null!;
    }

    public class UpdateProfileVm
    {
        [Required]
        [Display(Name = "First Name")]
        public string FirstName { get; set; } = null!;

        [Required]
        [Display(Name = "Last Name")]
        public string LastName { get; set; } = null!;

        [Display(Name = "Profile Image")]
        public IFormFile? ProfileImage { get; set; }
    }
}
