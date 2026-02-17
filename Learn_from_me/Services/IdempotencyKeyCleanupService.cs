using Microsoft.EntityFrameworkCore;
using OvensHug.Data;

namespace OvensHug.Services
{
    /// <summary>
    /// Background service that periodically removes old idempotency key records
    /// to prevent unbounded table growth. Keys older than the retention period
    /// (default 7 days) are deleted.
    /// </summary>
    public class IdempotencyKeyCleanupService : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<IdempotencyKeyCleanupService> _logger;
        private readonly TimeSpan _retentionPeriod = TimeSpan.FromDays(7);
        private readonly TimeSpan _cleanupInterval = TimeSpan.FromHours(1);

        public IdempotencyKeyCleanupService(
            IServiceProvider services,
            ILogger<IdempotencyKeyCleanupService> logger)
        {
            _services = services;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("IdempotencyKey cleanup service started");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await CleanupOldKeysAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during idempotency key cleanup");
                }

                await Task.Delay(_cleanupInterval, stoppingToken);
            }

            _logger.LogInformation("IdempotencyKey cleanup service stopping");
        }

        private async Task CleanupOldKeysAsync(CancellationToken stoppingToken)
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var cutoff = DateTime.UtcNow - _retentionPeriod;

            var deletedCount = await db.IdempotencyKeys
                .Where(k => k.CreatedAt < cutoff)
                .ExecuteDeleteAsync(stoppingToken);

            if (deletedCount > 0)
            {
                _logger.LogInformation("Deleted {Count} expired idempotency keys", deletedCount);
            }
        }
    }
}
