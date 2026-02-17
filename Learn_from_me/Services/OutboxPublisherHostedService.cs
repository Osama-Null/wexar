using Microsoft.EntityFrameworkCore;
using OvensHug.Data;

namespace OvensHug.Services
{
    /// <summary>
    /// Background service that processes outbox messages.  In a real system
    /// this would publish events to a message broker (e.g., RabbitMQ, Kafka)
    /// or invoke external integrations.  Here we simply mark messages as
    /// processed after logging them.  The pattern ensures reliable event
    /// delivery by decoupling message publishing from the request flow.
    /// </summary>
    public class OutboxPublisherHostedService : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<OutboxPublisherHostedService> _logger;
        public OutboxPublisherHostedService(IServiceProvider services, ILogger<OutboxPublisherHostedService> logger)
        {
            _services = services;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Outbox publisher started");
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _services.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var messages = await db.OutboxMessages
                        .Where(m => m.ProcessedOn == null)
                        .OrderBy(m => m.OccurredOn)
                        .Take(10)
                        .ToListAsync(stoppingToken);

                    foreach (var message in messages)
                    {
                        // Simulate publishing the event.  Replace this with
                        // real message bus publishing.
                        _logger.LogInformation("Publishing event {Type} with payload: {Payload}", message.Type, message.Payload);
                        // Mark as processed
                        message.ProcessedOn = DateTime.UtcNow;
                    }
                    if (messages.Any())
                    {
                        await db.SaveChangesAsync(stoppingToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing outbox messages");
                }
                // Wait before polling again
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            _logger.LogInformation("Outbox publisher stopping");
        }
    }
}
