namespace OvensHug.DTOs.ResponseDTOs
{
    public class UserAccessStatusDTO
    {
        public required string UserId { get; set; }
        public required string Email { get; set; }
        public bool IsActive { get; set; }
        public bool IsLockedOut { get; set; }
        public DateTimeOffset? LockoutEnd { get; set; }
        public bool ForcePasswordReset { get; set; }
        public bool EmailConfirmed { get; set; }
        public List<string> Roles { get; set; } = new();
        public bool IsPrivileged { get; set; }
        public bool MfaEnabled { get; set; }
        public int AccessFailedCount { get; set; }
    }
}
