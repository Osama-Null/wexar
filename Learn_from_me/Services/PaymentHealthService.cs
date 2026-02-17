using System.Diagnostics;
using OvensHug.Models;

namespace OvensHug.Services
{
    public class PaymentHealthService : IPaymentHealthService
    {
        private readonly IUpaymentsService _upaymentsService;
        private readonly IPaymentConfigService _paymentConfigService;
        private readonly ISecurityAuditService _auditService;
        private readonly ILogger<PaymentHealthService> _logger;

        private PaymentHealthResult? _cachedResult;
        private DateTime _cacheExpiry = DateTime.MinValue;
        private readonly object _cacheLock = new();
        private const int CacheDurationSeconds = 60;

        public PaymentHealthService(
            IUpaymentsService upaymentsService,
            IPaymentConfigService paymentConfigService,
            ISecurityAuditService auditService,
            ILogger<PaymentHealthService> logger)
        {
            _upaymentsService = upaymentsService;
            _paymentConfigService = paymentConfigService;
            _auditService = auditService;
            _logger = logger;
        }

        public async Task<PaymentHealthResult> CheckHealthAsync(CancellationToken ct = default)
        {
            lock (_cacheLock)
            {
                if (_cachedResult != null && DateTime.UtcNow < _cacheExpiry)
                {
                    return _cachedResult;
                }
            }

            var result = await PerformHealthCheckAsync(ct);

            lock (_cacheLock)
            {
                _cachedResult = result;
                _cacheExpiry = DateTime.UtcNow.AddSeconds(CacheDurationSeconds);
            }

            return result;
        }

        public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
        {
            var result = await CheckHealthAsync(ct);
            return result.IsHealthy;
        }

        private async Task<PaymentHealthResult> PerformHealthCheckAsync(CancellationToken ct)
        {
            var stopwatch = Stopwatch.StartNew();
            var timestamp = DateTime.UtcNow;

            try
            {
                var isEnabled = await _paymentConfigService.IsOnlinePaymentEnabledAsync();
                if (!isEnabled)
                {
                    return new PaymentHealthResult
                    {
                        IsHealthy = false,
                        Message = "Online payments are disabled",
                        LastChecked = timestamp,
                        ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds
                    };
                }

                var statusResult = await _upaymentsService.GetPaymentStatusAsync("health-check-probe");
                stopwatch.Stop();

                var isHealthy = statusResult != null && 
                    (statusResult.Success || !string.IsNullOrEmpty(statusResult.ErrorMessage));

                if (!isHealthy)
                {
                    await _auditService.LogAsync(new SecurityAuditEvent
                    {
                        Action = "PaymentHealthCheckFailed",
                        Result = AuditResult.Failure,
                        Severity = AuditSeverity.High,
                        Controller = "Health",
                        Category = "Health",
                        MetadataJson = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds,
                            ErrorMessage = statusResult?.ErrorMessage ?? "No response"
                        })
                    }, ct);
                }

                return new PaymentHealthResult
                {
                    IsHealthy = isHealthy,
                    Message = isHealthy ? "UPayments API is reachable" : (statusResult?.ErrorMessage ?? "UPayments API unreachable"),
                    LastChecked = timestamp,
                    ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds
                };
            }
            catch (Exception ex)
            {
                stopwatch.Stop();

                _logger.LogError(ex, "Payment health check failed");

                await _auditService.LogAsync(new SecurityAuditEvent
                {
                    Action = "PaymentHealthCheckError",
                    Result = AuditResult.Error,
                    Severity = AuditSeverity.Critical,
                    Controller = "Health",
                    Category = "Health",
                    MetadataJson = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        ExceptionType = ex.GetType().Name,
                        ExceptionMessage = ex.Message
                    })
                }, ct);

                return new PaymentHealthResult
                {
                    IsHealthy = false,
                    Message = $"Health check error: {ex.Message}",
                    LastChecked = timestamp,
                    ResponseTimeMs = (int)stopwatch.ElapsedMilliseconds
                };
            }
        }
    }
}
