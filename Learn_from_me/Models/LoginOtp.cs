using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OvensHug.Models
{
    /// <summary>
    /// Stores hashed OTP codes for email-based login verification.
    /// OTP codes are never stored in plaintext for security.
    /// </summary>
    public class LoginOtp
    {
        [Key]
        public int Id { get; set; }
        
        /// <summary>
        /// User ID this OTP belongs to
        /// </summary>
        [Required]
        public string UserId { get; set; } = string.Empty;
        
        [ForeignKey(nameof(UserId))]
        public ApplicationUser? User { get; set; }
        
        /// <summary>
        /// HMAC-SHA256 hash of the OTP code
        /// </summary>
        [Required]
        [MaxLength(64)]
        public string OtpHash { get; set; } = string.Empty;
        
        /// <summary>
        /// When this OTP expires
        /// </summary>
        public DateTime ExpiresAt { get; set; }
        
        /// <summary>
        /// Number of verification attempts made
        /// </summary>
        public int AttemptCount { get; set; }
        
        /// <summary>
        /// Maximum allowed attempts before invalidation
        /// </summary>
        public int MaxAttempts { get; set; } = 5;
        
        /// <summary>
        /// Whether this OTP has been used or invalidated
        /// </summary>
        public bool IsUsed { get; set; }
        
        /// <summary>
        /// When this OTP was created
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        
        /// <summary>
        /// IP address that requested the OTP (for audit)
        /// </summary>
        [MaxLength(45)]
        public string? RequestIpAddress { get; set; }
        
        /// <summary>
        /// Purpose of this OTP (Login, PasswordReset, EmailVerification)
        /// </summary>
        public OtpPurpose Purpose { get; set; } = OtpPurpose.Login;
    }
    
    public enum OtpPurpose
    {
        Login = 0,
        PasswordReset = 1,
        EmailVerification = 2,
        AccountUnlock = 3
    }
}
