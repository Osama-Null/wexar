namespace OvensHug.DTOs.ResponseDTOs
{
    public class AuthResponseDTO
    {
        public string Token { get; set; } = null!;
        public DateTime Expiration { get; set; }
        public string UserId { get; set; } = null!;
        public string? Role { get; set; }

        /// <summary>
        /// List of all roles assigned to the user.
        /// </summary>
        public List<string> Roles { get; set; } = new();

        /// <summary>
        /// List of permission names the user has (derived from their roles).
        /// Frontend can use this to show/hide admin sections.
        /// </summary>
        public List<string> Permissions { get; set; } = new();
    }
}

