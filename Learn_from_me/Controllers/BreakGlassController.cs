using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Serves the Break-Glass emergency admin console.
    /// This endpoint is restricted by IP allowlist for security.
    /// Uses a Razor view for clean separation of concerns.
    /// </summary>
    public class BreakGlassController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly ISecurityAuditService _auditService;
        private readonly IClientIpResolver _ipResolver;
        private readonly ILogger<BreakGlassController> _logger;

        public BreakGlassController(
            IConfiguration configuration,
            ISecurityAuditService auditService,
            IClientIpResolver ipResolver,
            ILogger<BreakGlassController> logger)
        {
            _configuration = configuration;
            _auditService = auditService;
            _ipResolver = ipResolver;
            _logger = logger;
        }

        /// <summary>
        /// Serves the Break-Glass console page.
        /// Restricted to localhost and configured IP allowlist.
        /// </summary>
        [HttpGet("/__breakglass")]
        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            var clientIp = _ipResolver.GetClientIp(HttpContext);

            if (!IsBreakGlassIpAllowed(clientIp))
            {
                await _auditService.LogAsync(new SecurityAuditEvent
                {
                    Action = "BreakGlassConsoleBlocked",
                    Result = AuditResult.Blocked,
                    Severity = AuditSeverity.Critical,
                    IpAddress = clientIp,
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    RequestPath = Request.Path,
                    MetadataJson = System.Text.Json.JsonSerializer.Serialize(new { Reason = "IP not in allowlist" })
                });

                _logger.LogWarning("Break-Glass console access blocked from IP: {ClientIp}", clientIp);

                // Return 404 to hide endpoint existence
                return NotFound();
            }

            // Log console access
            await _auditService.LogAsync(new SecurityAuditEvent
            {
                Action = "BreakGlassConsoleAccessed",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = clientIp,
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path
            });

            // Security headers
            Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["X-Frame-Options"] = "DENY";
            Response.Headers["X-XSS-Protection"] = "1; mode=block";
            var nonce = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
            Response.Headers["Content-Security-Policy"] =
                $"default-src 'self'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; connect-src 'self';";
            ViewData["CspNonce"] = nonce;
            Response.Headers["Referrer-Policy"] = "no-referrer";

            return View();
        }

        /// <summary>
        /// Health check for the Break-Glass endpoint.
        /// </summary>
        [HttpGet("/__breakglass/health")]
        [AllowAnonymous]
        public IActionResult Health()
        {
            var clientIp = _ipResolver.GetClientIp(HttpContext);

            if (!IsBreakGlassIpAllowed(clientIp))
            {
                return NotFound();
            }

            return Ok(new
            {
                status = "OK",
                message = "Break-Glass console is operational",
                timestamp = DateTime.UtcNow
            });
        }

        private bool IsBreakGlassIpAllowed(string? clientIp)
        {
            if (string.IsNullOrEmpty(clientIp))
                return false;

            // Always allow localhost/loopback for local access
            var loopbackAddresses = new[] { "127.0.0.1", "::1", "localhost" };
            if (loopbackAddresses.Contains(clientIp, StringComparer.OrdinalIgnoreCase))
                return true;

            // Check configured allowlist
            var allowedIps = _configuration.GetSection("Security:BreakGlassAllowedIPs").Get<string[]>();
            if (allowedIps != null && allowedIps.Length > 0)
            {
                if (allowedIps.Contains(clientIp, StringComparer.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
