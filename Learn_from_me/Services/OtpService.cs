using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OvensHug.Data;
using OvensHug.Models;
using System.Security.Cryptography;
using System.Text;

namespace OvensHug.Services
{
    public class OtpService : IOtpService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<OtpService> _logger;
        private static readonly byte[] HmacKey;
        
        static OtpService()
        {
            var keySource = Environment.GetEnvironmentVariable("OTP_HMAC_KEY");
            if (string.IsNullOrWhiteSpace(keySource))
            {
                var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";
                if (!env.Equals("Development", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "OTP_HMAC_KEY environment variable is required in production. " +
                        "Generate a strong random key (32+ characters) and set it in your environment.");
                }
                // Use default key only in Development
                keySource = "OvensHug-OTP-Dev-Key-NOT-FOR-PRODUCTION";
            }
            HmacKey = SHA256.HashData(Encoding.UTF8.GetBytes(keySource));
        }
        
        public OtpService(ApplicationDbContext context, ILogger<OtpService> logger)
        {
            _context = context;
            _logger = logger;
        }
        
        public async Task<string> GenerateOtpAsync(string userId, OtpPurpose purpose, string? ipAddress = null, int expiryMinutes = 5)
        {
            await InvalidateUserOtpsAsync(userId, purpose);
            
            var otpCode = GenerateSecureOtp();
            var otpHash = ComputeHmac(otpCode);
            
            var otp = new LoginOtp
            {
                UserId = userId,
                OtpHash = otpHash,
                ExpiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes),
                Purpose = purpose,
                RequestIpAddress = ipAddress,
                MaxAttempts = 5
            };
            
            _context.LoginOtps.Add(otp);
            await _context.SaveChangesAsync();
            
            _logger.LogInformation("Generated OTP for user {UserId}, purpose {Purpose}, expires in {Minutes} minutes", 
                userId, purpose, expiryMinutes);
            
            return otpCode;
        }
        
        public async Task<OtpValidationResult> ValidateOtpAsync(string userId, string otpCode, OtpPurpose purpose)
        {
            var otp = await _context.LoginOtps
                .Where(o => o.UserId == userId && o.Purpose == purpose && !o.IsUsed)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();
            
            if (otp == null)
            {
                _logger.LogWarning("No pending OTP found for user {UserId}", userId);
                return OtpValidationResult.Failed("No pending verification code found. Please request a new one.");
            }
            
            if (DateTime.UtcNow > otp.ExpiresAt)
            {
                otp.IsUsed = true;
                await _context.SaveChangesAsync();
                _logger.LogWarning("OTP expired for user {UserId}", userId);
                return OtpValidationResult.Failed("Verification code has expired. Please request a new one.");
            }
            
            if (otp.AttemptCount >= otp.MaxAttempts)
            {
                otp.IsUsed = true;
                await _context.SaveChangesAsync();
                _logger.LogWarning("OTP max attempts exceeded for user {UserId}", userId);
                return OtpValidationResult.Failed("Too many failed attempts. Please request a new code.");
            }
            
            var inputHash = ComputeHmac(otpCode);
            if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(inputHash), 
                Encoding.UTF8.GetBytes(otp.OtpHash)))
            {
                otp.AttemptCount++;
                await _context.SaveChangesAsync();
                
                var remaining = otp.MaxAttempts - otp.AttemptCount;
                _logger.LogWarning("Invalid OTP attempt for user {UserId}, {Remaining} attempts remaining", 
                    userId, remaining);
                
                return OtpValidationResult.Failed(
                    $"Invalid verification code. {remaining} attempts remaining.", 
                    remaining);
            }
            
            otp.IsUsed = true;
            await _context.SaveChangesAsync();
            
            _logger.LogInformation("OTP validated successfully for user {UserId}", userId);
            return OtpValidationResult.Success();
        }
        
        public async Task InvalidateUserOtpsAsync(string userId, OtpPurpose? purpose = null)
        {
            var query = _context.LoginOtps.Where(o => o.UserId == userId && !o.IsUsed);
            
            if (purpose.HasValue)
            {
                query = query.Where(o => o.Purpose == purpose.Value);
            }
            
            await query.ExecuteUpdateAsync(s => s.SetProperty(o => o.IsUsed, true));
        }
        
        private static string GenerateSecureOtp()
        {
            using var rng = RandomNumberGenerator.Create();
            var bytes = new byte[4];
            rng.GetBytes(bytes);
            var number = BitConverter.ToUInt32(bytes, 0) % 1000000;
            return number.ToString("D6");
        }
        
        private static string ComputeHmac(string input)
        {
            using var hmac = new HMACSHA256(HmacKey);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(hash);
        }
    }
}
