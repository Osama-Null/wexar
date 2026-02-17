using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    public class UnpaidOrderExpiryService : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<UnpaidOrderExpiryService> _logger;
        private readonly IConfiguration _configuration;

        public UnpaidOrderExpiryService(
            IServiceProvider services,
            ILogger<UnpaidOrderExpiryService> logger,
            IConfiguration configuration)
        {
            _services = services;
            _logger = logger;
            _configuration = configuration;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var checkIntervalMinutes = _configuration.GetValue("Payment:ExpiryCheckIntervalMinutes", 5);
            var checkInterval = TimeSpan.FromMinutes(checkIntervalMinutes);

            _logger.LogInformation(
                "UnpaidOrderExpiryService started. Check interval: {Interval} minutes",
                checkIntervalMinutes);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ExpireUnpaidOrdersAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during unpaid order expiry check");
                }

                await Task.Delay(checkInterval, stoppingToken);
            }

            _logger.LogInformation("UnpaidOrderExpiryService stopping");
        }

        private async Task ExpireUnpaidOrdersAsync(CancellationToken stoppingToken)
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var securityAudit = scope.ServiceProvider.GetRequiredService<ISecurityAuditService>();

            var expiryMinutes = _configuration.GetValue("Payment:OrderExpiryMinutes", 30);
            var cutoff = DateTime.UtcNow.AddMinutes(-expiryMinutes);

            var expiredOrders = await db.Orders
                .Include(o => o.PaymentTransactions)
                .Where(o => o.PaymentMethod == PaymentMethod.Online
                    && !o.IsPaid
                    && o.Status == OrderStatus.Pending
                    && o.OrderDate < cutoff
                    && !o.PaymentTransactions.Any(t => t.Status == PaymentTransactionStatus.Succeeded))
                .ToListAsync(stoppingToken);

            if (expiredOrders.Count == 0)
                return;

            _logger.LogInformation("Found {Count} unpaid orders to expire", expiredOrders.Count);

            foreach (var order in expiredOrders)
            {
                try
                {
                    var orderAge = DateTime.UtcNow - order.OrderDate;
                    var activeTransactions = order.PaymentTransactions
                        .Where(t => t.Status == PaymentTransactionStatus.Initiated
                            || t.Status == PaymentTransactionStatus.Processing)
                        .ToList();

                    order.Status = OrderStatus.Cancelled;

                    foreach (var transaction in activeTransactions)
                    {
                        transaction.Status = PaymentTransactionStatus.Cancelled;
                        transaction.UpdatedAt = DateTime.UtcNow;
                    }

                    var metadata = new
                    {
                        orderId = order.Id,
                        orderAge = $"{orderAge.TotalMinutes:F1} minutes",
                        transactionCount = order.PaymentTransactions.Count
                    };

                    await securityAudit.LogAsync(new SecurityAuditEvent
                    {
                        Action = "OrderAutoExpired",
                        Result = AuditResult.Success,
                        Severity = AuditSeverity.Medium,
                        MetadataJson = JsonSerializer.Serialize(metadata),
                        Controller = "UnpaidOrderExpiryService",
                        Category = "Orders"
                    }, stoppingToken);

                    _logger.LogInformation(
                        "Expired unpaid order {OrderId} after {AgeMinutes:F1} minutes, cancelled {TxCount} transactions",
                        order.Id, orderAge.TotalMinutes, activeTransactions.Count);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error expiring order {OrderId}", order.Id);
                }
            }

            await db.SaveChangesAsync(stoppingToken);
        }
    }
}
