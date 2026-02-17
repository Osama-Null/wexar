using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OvensHug.Data;
using OvensHug.Models;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace OvensHug.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class AuthController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IConfiguration _configuration;
        private readonly ApplicationDbContext _db;
        private readonly ISecurityAuditService _securityAudit;
        private readonly IEmailService _emailService;
        private readonly IClientIpResolver _ipResolver;
        private readonly ILogger<AuthController> _logger;
        private readonly IOtpService _otpService;

        public AuthController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            RoleManager<ApplicationRole> roleManager,
            IConfiguration configuration,
            ApplicationDbContext db,
            ISecurityAuditService securityAudit,
            IEmailService emailService,
            IClientIpResolver ipResolver,
            ILogger<AuthController> logger,
            IOtpService otpService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _configuration = configuration;
            _db = db;
            _securityAudit = securityAudit;
            _emailService = emailService;
            _ipResolver = ipResolver;
            _logger = logger;
            _otpService = otpService;
        }

        [HttpPost("login")]
        [EnableRateLimiting("auth-login")]
        public async Task<IActionResult> Login([FromBody] LoginDTO model)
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
            if (user == null)
            {
                return Unauthorized("Invalid credentials.");
            }

            if (!user.IsActive)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "LoginBlocked",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Medium,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Account is inactive. Please contact support.");
            }

            if (await _userManager.IsLockedOutAsync(user))
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "LoginBlocked",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Medium,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Account is locked. Please reset your password.");
            }

            bool lockoutOnFailure = !user.IsBreakGlass;
            var signInResult = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure);

            if (!signInResult.Succeeded)
            {
                if (signInResult.IsLockedOut)
                {
                    await _securityAudit.LogAsync(new SecurityAuditEvent
                    {
                        ActorUserId = user.Id,
                        ActorEmail = user.Email,
                        Action = "AccountLocked",
                        Result = AuditResult.Blocked,
                        Severity = AuditSeverity.High,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                        UserAgent = Request.Headers.UserAgent.ToString(),
                        RequestPath = Request.Path
                    });
                    return Unauthorized("Account has been locked due to multiple failed attempts. Please reset your password.");
                }

                var severity = user.IsBreakGlass ? AuditSeverity.Critical : AuditSeverity.Low;
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "LoginFailed",
                    Result = AuditResult.Failure,
                    Severity = severity,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Invalid credentials.");
            }

            if (user.ForcePasswordReset)
            {
                return Unauthorized(new { Message = "Password reset required.", RequiresPasswordReset = true });
            }

            if (!user.EmailConfirmed)
            {
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var otp = await _otpService.GenerateOtpAsync(user.Id, OtpPurpose.EmailVerification, ip, expiryMinutes: 10);
                await _emailService.SendEmailVerificationOtpAsync(user.Email!, otp, 10, user.FirstName ?? "Customer");

                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "LoginBlockedEmailUnverified",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Medium,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });

                return Unauthorized(new VerificationRequiredResponseDTO { RequiresVerification = true, Email = user.Email });
            }

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "LoginSuccess",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            return await GenerateAuthResponseAsync(user);
        }

        [HttpPost("register")]
        [EnableRateLimiting("auth-register")]
        [ProducesResponseType(typeof(VerificationRequiredResponseDTO), StatusCodes.Status200OK)]
        public async Task<IActionResult> Register([FromForm] RegisterDTO model)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { Errors = errors });
            }

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                PhoneNumber = model.Phone,
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            var addToRoleResult = await _userManager.AddToRoleAsync(user, "User");
            if (!addToRoleResult.Succeeded)
            {
                return BadRequest(addToRoleResult.Errors);
            }

            // Create a corresponding Customer record so that order endpoints can locate the customer
            var customer = new Customer
            {
                ApplicationUserId = user.Id,
                Name = $"{model.FirstName} {model.LastName}",
                Email = user.Email!,
                PhoneNumber = model.Phone
            };

            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var otp = await _otpService.GenerateOtpAsync(user.Id, OtpPurpose.EmailVerification, ip, expiryMinutes: 10);

            try
            {
                await _emailService.SendEmailVerificationOtpAsync(user.Email!, otp, 10, user.FirstName ?? "Customer");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send verification OTP to {Email}", user.Email);
            }

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "RegisterSuccess",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            return Ok(new VerificationRequiredResponseDTO { RequiresVerification = true, Email = user.Email });
        }

        [HttpPost("verify-email")]
        [AllowAnonymous]
        [EnableRateLimiting("fixed-per-ip")]
        [ProducesResponseType(typeof(AuthResponseDTO), StatusCodes.Status200OK)]
        public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailDTO model)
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
            if (user == null)
            {
                return BadRequest("Invalid verification request.");
            }

            if (!user.IsActive)
            {
                return Unauthorized("Account is inactive.");
            }

            if (user.EmailConfirmed)
            {
                return await GenerateAuthResponseAsync(user);
            }

            var result = await _otpService.ValidateOtpAsync(user.Id, model.OtpCode, OtpPurpose.EmailVerification);
            if (!result.IsValid)
            {
                return BadRequest(result.ErrorMessage);
            }

            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "EmailVerified",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            return await GenerateAuthResponseAsync(user);
        }

        [HttpPost("resend-verification")]
        [AllowAnonymous]
        [EnableRateLimiting("fixed-per-ip")]
        [ProducesResponseType(typeof(VerificationRequiredResponseDTO), StatusCodes.Status200OK)]
        public async Task<IActionResult> ResendVerification([FromBody] ResendVerificationDTO model)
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
            if (user == null)
            {
                return Ok(new VerificationRequiredResponseDTO { RequiresVerification = true });
            }

            if (user.EmailConfirmed)
            {
                return Ok(new VerificationRequiredResponseDTO { RequiresVerification = true });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var otp = await _otpService.GenerateOtpAsync(user.Id, OtpPurpose.EmailVerification, ip, expiryMinutes: 10);

            try
            {
                await _emailService.SendEmailVerificationOtpAsync(user.Email!, otp, 10, user.FirstName ?? "Customer");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send verification OTP to {Email}", user.Email);
            }

            return Ok(new VerificationRequiredResponseDTO { RequiresVerification = true });
        }

        /// <summary>
        /// Get current authenticated user's profile and permissions.
        /// Use this endpoint to refresh permissions after they may have changed.
        /// </summary>
        [Authorize]
        [HttpGet("me")]
        public async Task<ActionResult<CurrentUserDTO>> GetCurrentUser()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { Message = "User not found." });
            }

            var roles = await _userManager.GetRolesAsync(user);
            var permissions = await GetUserPermissionsAsync(roles.ToList());

            // Get customer ID if exists
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);

            return Ok(new CurrentUserDTO
            {
                UserId = user.Id,
                Email = user.Email ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                Role = roles.FirstOrDefault(),
                Roles = roles.ToList(),
                Permissions = permissions,
                CustomerId = customer?.Id
            });
        }

        [HttpPost("breakglass-token")]
        [AllowAnonymous]
        [EnableRateLimiting("auth-strict")]
        public async Task<IActionResult> BreakGlassLogin([FromBody] BreakGlassLoginDTO model)
        {
            // Break-Glass is restricted to local/allowlisted IPs only
            var clientIp = _ipResolver.GetClientIp(HttpContext);
            if (!IsBreakGlassIpAllowed(clientIp))
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    Action = "BreakGlassIpBlocked",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Critical,
                    IpAddress = clientIp,
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path,
                    MetadataJson = System.Text.Json.JsonSerializer.Serialize(new { Reason = "IP not in allowlist" })
                });
                return NotFound(); // Return 404 to hide endpoint existence from unauthorized IPs
            }

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return BadRequest(new { Errors = errors });
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                return Unauthorized("Invalid credentials.");
            }

            if (!user.IsBreakGlass)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "BreakGlassAttemptNonBreakGlassUser",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.High,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Invalid credentials.");
            }

            if (!user.IsActive)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "BreakGlassBlocked",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Critical,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Account is inactive.");
            }

            var signInResult = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: false);
            if (!signInResult.Succeeded)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "BreakGlassLoginFailed",
                    Result = AuditResult.Failure,
                    Severity = AuditSeverity.Critical,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Invalid credentials.");
            }

            var totpValid = await _userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, model.TotpCode);
            if (!totpValid)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "BreakGlassMfaFailed",
                    Result = AuditResult.Failure,
                    Severity = AuditSeverity.Critical,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return Unauthorized("Invalid TOTP code.");
            }

            user.LastMfaAt = DateTimeOffset.UtcNow;
            await _userManager.UpdateAsync(user);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "BreakGlassLoginSuccess",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Critical,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            var authClaims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Role, "BreakGlass"),
                new Claim("breakglass", "true")
            };

            var roles = await _userManager.GetRolesAsync(user);
            foreach (var role in roles)
            {
                authClaims.Add(new Claim(ClaimTypes.Role, role));
            }

            var token = GetToken(authClaims, expiryMinutes: 5);

            var permissions = await GetUserPermissionsAsync(roles.ToList());

            return Ok(new AuthResponseDTO
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                Expiration = token.ValidTo,
                UserId = user.Id,
                Role = "BreakGlass",
                Roles = roles.Append("BreakGlass").ToList(),
                Permissions = permissions
            });
        }

        [HttpPost("mfa/setup")]
        [Authorize]
        [ProducesResponseType(typeof(MfaSetupResponseDTO), StatusCodes.Status200OK)]
        public async Task<ActionResult<MfaSetupResponseDTO>> SetupMfa([FromBody] MfaSetupDTO model)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { Message = "User not found." });
            }

            var passwordValid = await _userManager.CheckPasswordAsync(user, model.Password);
            if (!passwordValid)
            {
                return Unauthorized("Invalid password.");
            }

            if (await _userManager.GetTwoFactorEnabledAsync(user))
            {
                return BadRequest(new { Message = "MFA is already enabled. Disable it first before setting up again." });
            }

            var secretKey = await _userManager.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(secretKey))
            {
                await _userManager.ResetAuthenticatorKeyAsync(user);
                secretKey = await _userManager.GetAuthenticatorKeyAsync(user);
            }
            var email = user.Email ?? user.UserName ?? "user";
            var issuer = _configuration["Jwt:Issuer"] ?? "OvensHug";
            var encodedIssuer = UrlEncoder.Default.Encode(issuer);
            var encodedEmail = UrlEncoder.Default.Encode(email);
            var qrCodeUri = $"otpauth://totp/{encodedIssuer}:{encodedEmail}?secret={secretKey}&issuer={encodedIssuer}&digits=6";

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "MfaSetupInitiated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            return Ok(new MfaSetupResponseDTO
            {
                SecretKey = secretKey ?? string.Empty,
                QrCodeUri = qrCodeUri,
                RecoveryCodes = new List<string>()
            });
        }

        [HttpPost("mfa/verify")]
        [Authorize]
        [ProducesResponseType(typeof(MfaResponseDTO), StatusCodes.Status200OK)]
        public async Task<IActionResult> VerifyMfa([FromBody] MfaVerifyDTO model)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { Message = "User not found." });
            }

            var totpValid = await _userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, model.TotpCode);
            if (!totpValid)
            {
                await _securityAudit.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = user.Id,
                    ActorEmail = user.Email,
                    Action = "MfaVerifyFailed",
                    Result = AuditResult.Failure,
                    Severity = AuditSeverity.Medium,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path
                });
                return BadRequest(new { Message = "Invalid TOTP code." });
            }

            await _userManager.SetTwoFactorEnabledAsync(user, true);
            user.MfaEnabled = true;
            user.LastMfaAt = DateTimeOffset.UtcNow;
            await _userManager.UpdateAsync(user);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "MfaEnabled",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            return Ok(new MfaResponseDTO { Message = "MFA has been enabled successfully." });
        }

        [HttpGet("mfa/status")]
        [Authorize]
        [ProducesResponseType(typeof(MfaStatusResponseDTO), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMfaStatus()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { Message = "User not found." });
            }

            return Ok(new MfaStatusResponseDTO
            {
                MfaEnabled = user.MfaEnabled,
                LastMfaAt = user.LastMfaAt
            });
        }

        [HttpPost("mfa/disable")]
        [Authorize]
        [ProducesResponseType(typeof(MfaResponseDTO), StatusCodes.Status200OK)]
        public async Task<IActionResult> DisableMfa([FromBody] MfaSetupDTO model)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(new { Message = "User not found." });
            }

            var passwordValid = await _userManager.CheckPasswordAsync(user, model.Password);
            if (!passwordValid)
            {
                return Unauthorized("Invalid password.");
            }

            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _userManager.ResetAuthenticatorKeyAsync(user);
            user.MfaEnabled = false;
            user.LastMfaAt = null;
            await _userManager.UpdateAsync(user);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = user.Id,
                ActorEmail = user.Email,
                Action = "MfaDisabled",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            return Ok(new MfaResponseDTO { Message = "MFA has been disabled successfully." });
        }

        private async Task<IActionResult> GenerateAuthResponseAsync(ApplicationUser user)
        {
            var authClaims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var roles = await _userManager.GetRolesAsync(user);
            foreach (var role in roles)
            {
                authClaims.Add(new Claim(ClaimTypes.Role, role));
            }

            var token = GetToken(authClaims);
            var permissions = await GetUserPermissionsAsync(roles.ToList());

            return Ok(new AuthResponseDTO
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                Expiration = token.ValidTo,
                UserId = user.Id,
                Role = roles.FirstOrDefault(),
                Roles = roles.ToList(),
                Permissions = permissions
            });
        }

        private JwtSecurityToken GetToken(IEnumerable<Claim> claims, int? expiryMinutes = null)
        {
            var authSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured")));

            var expiry = expiryMinutes.HasValue
                ? DateTime.UtcNow.AddMinutes(expiryMinutes.Value)
                : DateTime.UtcNow.AddHours(3);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                expires: expiry,
                claims: claims,
                signingCredentials: new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256)
            );

            return token;
        }

        /// <summary>
        /// All system permissions - used as fallback for Owner/Developer roles.
        /// </summary>
        private static readonly List<string> AllSystemPermissions = new()
        {
            "CanManageAll",
            "CanManageUsers",
            "CanManageRoles",
            "CanManageProducts",
            "CanManageCategories",
            "CanManageOrders",
            "CanViewOrders",
            "CanManageDeliveries",
            "CanDeliverAssignedOrders",
            "CanViewReports",
            "CanViewDashboard",
            "CanManageSettings",
            "CanManageCatalog",
            "CanManageSelf",
            "CanCustomRefund"
        };

        /// <summary>
        /// Gets all permission names for the given roles.
        /// Owner and Developer roles always get all permissions as a fallback.
        /// </summary>
        private async Task<List<string>> GetUserPermissionsAsync(List<string> roleNames)
        {
            if (roleNames.Count == 0)
            {
                return new List<string>();
            }

            // Owner and Developer always have all permissions (fallback if DB not seeded)
            if (roleNames.Any(r => r.Equals("Owner", StringComparison.OrdinalIgnoreCase) ||
                                   r.Equals("Developer", StringComparison.OrdinalIgnoreCase)))
            {
                return AllSystemPermissions.ToList();
            }

            // Get role IDs for the user's roles
            var roleIds = await _roleManager.Roles
                .Where(r => r.Name != null && roleNames.Contains(r.Name))
                .Select(r => r.Id)
                .ToListAsync();

            if (roleIds.Count == 0)
            {
                return new List<string>();
            }

            // Get distinct permission names for these roles
            var permissions = await _db.RolePermissions
                .Include(rp => rp.Permission)
                .Where(rp => roleIds.Contains(rp.RoleId))
                .Select(rp => rp.Permission.Name)
                .Distinct()
                .ToListAsync();

            return permissions;
        }

        /// <summary>
        /// Checks if the client IP is allowed to access Break-Glass endpoints.
        /// By default, only localhost/loopback and configured IPs are allowed.
        /// Configure via "Security:BreakGlassAllowedIPs" in appsettings.
        /// </summary>
        private bool IsBreakGlassIpAllowed(string? clientIp)
        {
            if (string.IsNullOrEmpty(clientIp))
                return false;

            // Always allow localhost/loopback for local access
            var loopbackAddresses = new[] { "127.0.0.1", "::1", "localhost" };
            if (loopbackAddresses.Contains(clientIp, StringComparer.OrdinalIgnoreCase))
                return true;

            // Check configured allowlist (for VPN/admin network access)
            var allowedIps = _configuration.GetSection("Security:BreakGlassAllowedIPs").Get<string[]>();
            if (allowedIps != null && allowedIps.Length > 0)
            {
                // Support exact IP or CIDR notation (simplified: exact match only for now)
                if (allowedIps.Contains(clientIp, StringComparer.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
