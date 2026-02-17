using System.Collections.Generic;
using System.Linq;

namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Represents a user record returned from the admin management API.  It
    /// includes basic identity information along with the roles assigned to
    /// the user.  Sensitive fields such as password hashes are never
    /// exposed.
    /// </summary>
    public class AdminUserResponseDTO
    {
        public string Id { get; set; } = default!;
        public string Email { get; set; } = default!;
        public string FirstName { get; set; } = default!;
        public string LastName { get; set; } = default!;
        public string Phone { get; set; } = default!;
        public IEnumerable<string> Roles { get; set; } = Enumerable.Empty<string>();
    }
}