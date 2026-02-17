using OvensHug.Models;

namespace OvensHug.Services
{
    /// <summary>
    /// Service for generating and validating OTP codes
    /// </summary>
    public interface IOtpService
    {
        /// <summary>
        /// Generates a new OTP for the user and stores the hash
        /// </summary>
        /// <param name="userId">User ID</param>
        /// <param name="purpose">Purpose of the OTP</param>
        /// <param name="ipAddress">IP address of the requester</param>
        /// <param name="expiryMinutes">Minutes until expiry (default 5)</param>
        /// <returns>The plaintext OTP code to send to the user</returns>
        Task<string> GenerateOtpAsync(string userId, OtpPurpose purpose, string? ipAddress = null, int expiryMinutes = 5);
        
        /// <summary>
        /// Validates an OTP code for the user
        /// </summary>
        /// <param name="userId">User ID</param>
        /// <param name="otpCode">The OTP code to validate</param>
        /// <param name="purpose">Expected purpose</param>
        /// <returns>True if valid, false otherwise</returns>
        Task<OtpValidationResult> ValidateOtpAsync(string userId, string otpCode, OtpPurpose purpose);
        
        /// <summary>
        /// Invalidates all pending OTPs for a user (after successful login, etc.)
        /// </summary>
        Task InvalidateUserOtpsAsync(string userId, OtpPurpose? purpose = null);
    }
    
    public class OtpValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public int RemainingAttempts { get; set; }
        
        public static OtpValidationResult Success() => new() { IsValid = true };
        public static OtpValidationResult Failed(string message, int remaining = 0) => 
            new() { IsValid = false, ErrorMessage = message, RemainingAttempts = remaining };
    }
}
