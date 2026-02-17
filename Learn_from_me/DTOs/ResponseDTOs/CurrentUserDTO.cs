namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Response DTO for the current authenticated user's profile and permissions.
    /// </summary>
    public class CurrentUserDTO
    {
        public string UserId { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// The primary role (first role in the list, for backward compatibility).
        /// </summary>
        public string? Role { get; set; }

        /// <summary>
        /// List of all roles assigned to the user.
        /// </summary>
        public List<string> Roles { get; set; } = new();

        /// <summary>
        /// List of permission names the user has (derived from their roles).
        /// Frontend uses this to show/hide admin sections.
        /// </summary>
        public List<string> Permissions { get; set; } = new();

        /// <summary>
        /// Customer ID if the user has a customer record (for order history, etc.)
        /// </summary>
        public int? CustomerId { get; set; }
    }
}
