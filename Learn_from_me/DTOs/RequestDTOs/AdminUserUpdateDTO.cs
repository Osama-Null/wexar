using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Represents the payload used to update an existing user via the
    /// admin management API.  All fields are optional; any property left
    /// null will be ignored.  When providing a non‑null Roles collection
    /// the user's existing role assignments will be replaced by the new
    /// list.  To avoid unintended removal of roles, clients should send
    /// the complete desired set of roles on each update.
    /// </summary>
    public class AdminUserUpdateDTO
    {
        [StringLength(50, ErrorMessage = "First name cannot exceed 50 characters")]
        public string? FirstName { get; set; }

        [StringLength(50, ErrorMessage = "Last name cannot exceed 50 characters")]
        public string? LastName { get; set; }

        [EmailAddress(ErrorMessage = "Invalid email format")]
        [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters")]
        public string? Email { get; set; }

        [Phone(ErrorMessage = "Invalid phone number format")]
        [StringLength(8, MinimumLength = 8, ErrorMessage = "Phone number must be exactly 8 digits")]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? Phone { get; set; }

        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long")]
        public string? Password { get; set; }

        /// <summary>
        /// A collection of role names.  When provided, the user's role
        /// assignments will be updated to match exactly the roles in this
        /// collection.  When null the roles remain unchanged.
        /// </summary>
        public IEnumerable<string>? Roles { get; set; }
    }
}