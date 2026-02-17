using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using Asp.Versioning;
using OvensHug.Services;

namespace OvensHug.Controllers
{
    [ApiController]
    [ApiVersionNeutral]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IPaymentHealthService _paymentHealthService;
        private readonly IPaymentConfigService _paymentConfigService;
        private readonly ISecurityAuditService _auditService;
        private readonly ILogger<HealthController> _logger;

        public HealthController(
            ApplicationDbContext db,
            IPaymentHealthService paymentHealthService,
            IPaymentConfigService paymentConfigService,
            ISecurityAuditService auditService,
            ILogger<HealthController> logger)
        {
            _db = db;
            _paymentHealthService = paymentHealthService;
            _paymentConfigService = paymentConfigService;
            _auditService = auditService;
            _logger = logger;
        }

        [HttpGet("/healthz")]
        [AllowAnonymous]
        public IActionResult GetPublicHealth()
        {
            return Ok(new
            {
                status = "OK",
                timestamp = DateTime.UtcNow.ToString("o")
            });
        }

        [HttpGet("/health/diagnostics")]
        [Authorize(Policy = "CanViewDiagnostics")]
        [EnableRateLimiting("fixed-per-ip")]
        public async Task<ActionResult<HealthDetailDTO>> GetDetailedHealth(CancellationToken ct)
        {
            var result = new HealthDetailDTO
            {
                Timestamp = DateTime.UtcNow,
                Checks = new Dictionary<string, ComponentHealthDTO>()
            };

            result.Checks["database"] = await CheckDatabaseHealthAsync(ct);
            result.Checks["payments"] = await CheckPaymentsHealthAsync(ct);

            var allHealthy = result.Checks.Values.All(c => c.Status == "Healthy");
            result.Status = allHealthy ? "Healthy" : "Degraded";

            return Ok(result);
        }

        [HttpGet("/health/payments")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPaymentHealth(CancellationToken ct)
        {
            var configEnabled = await _paymentConfigService.IsOnlinePaymentEnabledAsync();

            if (!configEnabled)
            {
                var config = await _paymentConfigService.GetConfigAsync();
                return Ok(new
                {
                    available = false,
                    message = config.DisabledMessage ?? "Online payments are currently disabled."
                });
            }

            var healthResult = await _paymentHealthService.CheckHealthAsync(ct);

            return Ok(new
            {
                available = healthResult.IsHealthy,
                message = healthResult.IsHealthy
                    ? "Online payments are available."
                    : healthResult.Message ?? "Payment service is temporarily unavailable."
            });
        }

        [HttpPost("/health/payments/toggle")]
        [Authorize(Policy = "CanManageSettings")]
        public async Task<IActionResult> TogglePayments([FromBody] PaymentConfigUpdateDTO model, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            var previousConfig = await _paymentConfigService.GetConfigAsync();
            var previousState = previousConfig.OnlinePaymentEnabled;

            var updatedConfig = await _paymentConfigService.UpdateConfigAsync(
                model.OnlinePaymentEnabled,
                model.DisabledMessage);

            await _auditService.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                ActorEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value,
                Action = "PaymentConfigToggled",
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.FirstOrDefault(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new
                {
                    previousState,
                    newState = model.OnlinePaymentEnabled,
                    disabledMessage = model.DisabledMessage
                })
            }, ct);

            _logger.LogInformation(
                "Payment config toggled by {UserId}: {PreviousState} -> {NewState}",
                User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                previousState,
                model.OnlinePaymentEnabled);

            return Ok(new
            {
                onlinePaymentEnabled = updatedConfig.OnlinePaymentEnabled,
                disabledMessage = updatedConfig.DisabledMessage,
                updatedAt = updatedConfig.UpdatedAt
            });
        }

        private async Task<ComponentHealthDTO> CheckDatabaseHealthAsync(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                await _db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
                sw.Stop();

                return new ComponentHealthDTO
                {
                    Name = "Database",
                    Status = "Healthy",
                    Duration = $"{sw.ElapsedMilliseconds}ms",
                    Description = "Database connection successful"
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogError(ex, "Database health check failed");

                return new ComponentHealthDTO
                {
                    Name = "Database",
                    Status = "Unhealthy",
                    Duration = $"{sw.ElapsedMilliseconds}ms",
                    Description = "Database connection failed"
                };
            }
        }

        private async Task<ComponentHealthDTO> CheckPaymentsHealthAsync(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var healthResult = await _paymentHealthService.CheckHealthAsync(ct);
                sw.Stop();

                return new ComponentHealthDTO
                {
                    Name = "Payments",
                    Status = healthResult.IsHealthy ? "Healthy" : "Unhealthy",
                    Duration = healthResult.ResponseTimeMs.HasValue
                        ? $"{healthResult.ResponseTimeMs}ms"
                        : $"{sw.ElapsedMilliseconds}ms",
                    Description = healthResult.Message ?? (healthResult.IsHealthy
                        ? "Payment service is operational"
                        : "Payment service is unavailable")
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogError(ex, "Payment health check failed");

                return new ComponentHealthDTO
                {
                    Name = "Payments",
                    Status = "Unhealthy",
                    Duration = $"{sw.ElapsedMilliseconds}ms",
                    Description = "Payment health check failed"
                };
            }
        }
    }
}
