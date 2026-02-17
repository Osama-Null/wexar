using OvensHug.Models;

namespace OvensHug.Services
{
    public class PaymentHealthMonitorService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<PaymentHealthMonitorService> _logger;
        private const int CheckIntervalMinutes = 5;
        private const int ConsecutiveFailuresThreshold = 3;

        private int _consecutiveFailures = 0;

        public PaymentHealthMonitorService(
            IServiceScopeFactory scopeFactory,
            ILogger<PaymentHealthMonitorService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("PaymentHealthMonitorService started. Checking health every {Interval} minutes", CheckIntervalMinutes);

            await CheckHealthAndUpdateAsync(stoppingToken);

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(CheckIntervalMinutes));

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await timer.WaitForNextTickAsync(stoppingToken);
                    await CheckHealthAndUpdateAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in payment health monitor loop");
                }
            }

            _logger.LogInformation("PaymentHealthMonitorService stopped");
        }

        private async Task CheckHealthAndUpdateAsync(CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var healthService = scope.ServiceProvider.GetRequiredService<IPaymentHealthService>();
            var configService = scope.ServiceProvider.GetRequiredService<IPaymentConfigService>();
            var auditService = scope.ServiceProvider.GetRequiredService<ISecurityAuditService>();

            try
            {
                var result = await healthService.CheckHealthAsync(ct);

                if (result.IsHealthy)
                {
                    if (_consecutiveFailures > 0)
                    {
                        _logger.LogInformation(
                            "Payment health restored after {FailureCount} consecutive failures",
                            _consecutiveFailures);
                    }
                    _consecutiveFailures = 0;
                }
                else
                {
                    _consecutiveFailures++;
                    _logger.LogWarning(
                        "Payment health check failed. Consecutive failures: {FailureCount}. Message: {Message}",
                        _consecutiveFailures,
                        result.Message);

                    if (_consecutiveFailures >= ConsecutiveFailuresThreshold)
                    {
                        var isEnabled = await configService.IsOnlinePaymentEnabledAsync();
                        if (isEnabled)
                        {
                            _logger.LogCritical(
                                "Disabling online payments due to {FailureCount} consecutive health check failures",
                                _consecutiveFailures);

                            await configService.UpdateConfigAsync(false, "Automatically disabled due to consecutive health check failures");

                            await auditService.LogAsync(new SecurityAuditEvent
                            {
                                Action = "PaymentAutoDisabled",
                                Result = AuditResult.Success,
                                Severity = AuditSeverity.High,
                                ActorUserId = "system",
                                Controller = "Health",
                                Category = "Health",
                                MetadataJson = System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    ConsecutiveFailures = _consecutiveFailures,
                                    LastHealthCheckMessage = result.Message,
                                    Reason = "Automatic disable due to consecutive health check failures"
                                })
                            }, ct);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _consecutiveFailures++;
                _logger.LogError(ex, "Exception during payment health check. Consecutive failures: {FailureCount}", _consecutiveFailures);

                if (_consecutiveFailures >= ConsecutiveFailuresThreshold)
                {
                    var isEnabled = await configService.IsOnlinePaymentEnabledAsync();
                    if (isEnabled)
                    {
                        _logger.LogCritical(
                            "Disabling online payments due to {FailureCount} consecutive errors",
                            _consecutiveFailures);

                        await configService.UpdateConfigAsync(false, "Automatically disabled due to consecutive health check exceptions");

                        await auditService.LogAsync(new SecurityAuditEvent
                        {
                            Action = "PaymentAutoDisabled",
                            Result = AuditResult.Success,
                            Severity = AuditSeverity.High,
                            ActorUserId = "system",
                            Controller = "Health",
                            Category = "Health",
                            MetadataJson = System.Text.Json.JsonSerializer.Serialize(new
                            {
                                ConsecutiveFailures = _consecutiveFailures,
                                ExceptionType = ex.GetType().Name,
                                ExceptionMessage = ex.Message,
                                Reason = "Automatic disable due to consecutive health check exceptions"
                            })
                        }, ct);
                    }
                }
            }
        }
    }
}
