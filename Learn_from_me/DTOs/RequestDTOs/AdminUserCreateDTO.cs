using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Represents the payload required to create a new user via the admin
    /// management API.  Administrators may specify one or more roles for
    /// the new user.  If no roles are provided the user will be assigned
    /// to the "User" role by default.  The password must meet the
    /// underlying Identity password policy.
    /// </summary>
    public class AdminUserCreateDTO
    {
        [Required(ErrorMessage = "*Enter first name")]
        [StringLength(10, ErrorMessage = "First name cannot exceed 10 characters")]
        public string FirstName { get; set; } = default!;

        [Required(ErrorMessage = "*Enter last name")]
        [StringLength(10, ErrorMessage = "Last name cannot exceed 10 characters")]
        public string LastName { get; set; } = default!;

        [Required(ErrorMessage = "*Enter email")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters")]
        public string Email { get; set; } = default!;

        [Required(ErrorMessage = "*Enter password")]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long")]
        public string Password { get; set; } = default!;

        [Required(ErrorMessage = "*Re-enter password")]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long")]
        [Compare("Password", ErrorMessage = "*Passwords do not match")]
        public string ConfirmPassword { get; set; } = default!;

        [Required(ErrorMessage = "*Enter phone number")]
        [Phone(ErrorMessage = "Invalid phone number format")]
        [StringLength(8, MinimumLength = 8, ErrorMessage = "Phone number must be exactly 8 digits")]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string Phone { get; set; } = default!;

        /// <summary>
        /// List of roles to assign to the user.  If omitted the user will
        /// automatically be assigned to the "User" role.
        /// </summary>
        public IEnumerable<string>? Roles { get; set; }
    }
}