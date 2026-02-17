using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace OvensHug.Models
{
    public class ApplicationUser: IdentityUser
    {
        [Required(ErrorMessage = "*Enter first name")]
        [StringLength(15, ErrorMessage = "First name cannot exceed 15 characters")]
        public string FirstName { get; set; } = null!;

        [Required(ErrorMessage = "*Enter last name")]
        [StringLength(15, ErrorMessage = "Last name cannot exceed 15 characters")]
        public string LastName { get; set; } = null!;

        public bool IsActive { get; set; } = true;

        public bool IsBreakGlass { get; set; } = false;

        public bool PasswordResetDisabled { get; set; } = false;

        public DateTimeOffset? LastMfaAt { get; set; }

        [StringLength(500)]
        public string? TotpSecretKey { get; set; }

        public bool MfaEnabled { get; set; } = false;

        public bool ForcePasswordReset { get; set; } = false;

        public Customer? Customer { get; set; }
    }
}
