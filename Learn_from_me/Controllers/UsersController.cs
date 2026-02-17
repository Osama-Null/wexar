using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using OvensHug.Data;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.Services;

namespace OvensHug.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class UsersController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConfiguration _configuration;
        private readonly ApplicationDbContext _db;
        private readonly IEmailService _emailService;
        private readonly ISecurityAuditService _securityAudit;
        private readonly IUserAccessService _userAccess;

        public UsersController(
            UserManager<ApplicationUser> userManager, 
            IConfiguration configuration, 
            ApplicationDbContext db,
            IEmailService emailService,
            ISecurityAuditService securityAudit,
            IUserAccessService userAccess)
        {
            _userManager = userManager;
            _configuration = configuration;
            _db = db;
            _emailService = emailService;
            _securityAudit = securityAudit;
            _userAccess = userAccess;
        }

        // GET: api/v{version}/user/profile
        [HttpGet("profile")]
        [Authorize]
        public async Task<ActionResult> GetProfile()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound("User not found");

            var userDto = new UserResponseDTO
            {
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Phone = user.PhoneNumber,
            };

            return Ok(userDto);
        }

        // PUT: api/v{version}/user/edit-profile
        [HttpPut("edit-profile")]
        [Authorize]
        public async Task<ActionResult<UserResponseDTO>> UpdateProfile([FromForm] UserRequestDTO model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { Errors = errors });
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound("User not found");

            // Verify password
            if (string.IsNullOrEmpty(model.Password) || !await _userManager.CheckPasswordAsync(user, model.Password))
            {
                return BadRequest(new { Errors = new[] { "Invalid password" } });
            }

            // Update user fields only if provided
            if (!string.IsNullOrEmpty(model.Email))
            {
                user.Email = model.Email;
                user.UserName = model.Email; // Ensure UserName is updated to match Email (Identity requirement)
            }

            if (!string.IsNullOrEmpty(model.Phone))
            {
                user.PhoneNumber = model.Phone;
            }

            // Validate the updated user
            var validationResults = new List<ValidationResult>();
            var validationContext = new ValidationContext(user);
            bool isValid = Validator.TryValidateObject(user, validationContext, validationResults, true);

            if (!isValid)
            {
                var errors = validationResults.Select(vr => vr.ErrorMessage).ToList();
                return BadRequest(new { Errors = errors });
            }

            // Update user in database
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
            }

            // Return updated user data
            var updatedUserDto = new UserResponseDTO
            {
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Phone = user.PhoneNumber,
            };

            return Ok(updatedUserDto);
        }

        // PUT: api/v{version}/user/change-password
        [HttpPut("change-password")]
        [Authorize]
        public async Task<ActionResult> ChangePassword([FromBody] ChangePasswordRequestDTO model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { Errors = errors });
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound("User not found");

            // Verify current password
            if (!await _userManager.CheckPasswordAsync(user, model.CurrentPassword))
            {
                return BadRequest(new { Errors = new[] { "Invalid current password" } });
            }

            // Change password
            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
            }

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                TargetUserId = user.Id,
                TargetEmail = user.Email,
                Action = "ChangePasswordSuccess",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info
            });

            return Ok(new { Message = "Password changed successfully" });
        }

        /// <summary>
        /// Step 1: Request a password reset. Sends a reset link to the email if it exists.
        /// Always returns success to prevent account enumeration.
        /// </summary>
        [HttpPost("forgot-password")]
        [AllowAnonymous]
        [EnableRateLimiting("password-reset")]
        public async Task<ActionResult> ForgotPassword([FromBody] ForgotPasswordInitiateDTO model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { Errors = errors });
            }

            var user = await _userManager.FindByEmailAsync(model.Email);

            // Always return success to prevent account enumeration
            if (user == null)
            {
                return Ok(new { Message = "If an account exists for this email, a reset link has been sent." });
            }

            // Block password reset for BreakGlass or PasswordResetDisabled users
            if (user.IsBreakGlass || user.PasswordResetDisabled)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    TargetUserId = user.Id,
                    TargetEmail = user.Email,
                    Action = "PasswordResetBlocked",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.High,
                    MetadataJson = JsonSerializer.Serialize(new { Reason = "BreakGlass or PasswordResetDisabled" })
                });
                return Ok(new { Message = "If an account exists for this email, a reset link has been sent." });
            }

            // Block password reset for inactive users
            if (!user.IsActive)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    TargetUserId = user.Id,
                    TargetEmail = user.Email,
                    Action = "PasswordResetBlockedInactive",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Medium
                });
                return Ok(new { Message = "If an account exists for this email, a reset link has been sent." });
            }

            // Generate ASP.NET Identity password reset token
            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);

            // Build reset URL for frontend
            var frontendBaseUrl = _configuration["Frontend:BaseUrl"] ?? "https://ovenshug.com";
            var resetUrl = $"{frontendBaseUrl}/reset-password?email={Uri.EscapeDataString(user.Email ?? "")}&token={Uri.EscapeDataString(resetToken)}";

            // Send password reset email
            await _emailService.SendPasswordResetEmailAsync(user.Email ?? "", resetUrl);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                TargetUserId = user.Id,
                TargetEmail = user.Email,
                Action = "PasswordResetEmailSent",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info
            });

            return Ok(new { Message = "If an account exists for this email, a reset link has been sent." });
        }

        /// <summary>
        /// Step 2: Complete password reset using the token from the email link.
        /// </summary>
        [HttpPost("reset-password")]
        [AllowAnonymous]
        [EnableRateLimiting("password-reset")]
        public async Task<ActionResult> ResetPassword([FromBody] ResetPasswordDTO model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { Errors = errors });
            }

            var user = await _userManager.FindByEmailAsync(model.Email);

            // Do not reveal whether account exists
            if (user == null)
            {
                return Ok(new { Message = "Password reset processed." });
            }

            // Use ASP.NET Identity's secure token-based reset
            var result = await _userManager.ResetPasswordAsync(user, model.Token, model.NewPassword);
            if (!result.Succeeded)
            {
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
            }

            // Clear lockout after successful password reset
            await _userAccess.ClearLockoutAfterPasswordResetAsync(user);

            // Clear ForcePasswordReset flag if set
            if (user.ForcePasswordReset)
            {
                user.ForcePasswordReset = false;
                await _userManager.UpdateAsync(user);
            }

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                TargetUserId = user.Id,
                TargetEmail = user.Email,
                Action = "PasswordResetSuccess",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium
            });

            return Ok(new { Message = "Password reset successfully." });
        }
    }
}
