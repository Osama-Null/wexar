using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    public interface IDeliveryEventPublisher
    {
        Task PublishAsync(DeliveryLifecycleEvent evt, CancellationToken cancellationToken = default);
    }

    public class DeliveryEventPublisher : IDeliveryEventPublisher
    {
        private readonly ILogger<DeliveryEventPublisher> _logger;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IWebhookUrlValidator _urlValidator;

        public DeliveryEventPublisher(
            ILogger<DeliveryEventPublisher> logger,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            IServiceScopeFactory scopeFactory,
            IWebhookUrlValidator urlValidator)
        {
            _logger = logger;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _scopeFactory = scopeFactory;
            _urlValidator = urlValidator;
        }

        public async Task PublishAsync(DeliveryLifecycleEvent evt, CancellationToken cancellationToken = default)
        {
            var webhookUrl = _configuration["Webhooks:DeliveryEvents"];
            
            if (string.IsNullOrEmpty(webhookUrl))
            {
                _logger.LogDebug(
                    "No webhook URL configured for delivery events. Event {EventType} for Order {OrderId} not published.",
                    evt.EventType, evt.OrderId);
                return;
            }

            if (!_urlValidator.IsAllowedUrl(webhookUrl))
            {
                _logger.LogWarning(
                    "Webhook URL validation failed for delivery events. Event {EventType} for Order {OrderId} not published. URL: {Url}",
                    evt.EventType, evt.OrderId, webhookUrl);
                return;
            }

            var payload = new WebhookPayload
            {
                EventId = Guid.NewGuid().ToString(),
                EventType = evt.EventType,
                OccurredAt = evt.OccurredAt,
                Data = new DeliveryEventData
                {
                    OrderId = evt.OrderId,
                    AssignmentId = evt.AssignmentId,
                    OldStatus = evt.OldStatus?.ToString(),
                    NewStatus = evt.NewStatus.ToString(),
                    AgentId = evt.AgentId,
                    ChangedByUserId = evt.ChangedByUserId,
                    CorrelationId = evt.CorrelationId,
                    Metadata = evt.Metadata
                }
            };

            await StoreOutboxEventAsync(payload, webhookUrl, cancellationToken);

            _ = Task.Run(async () =>
            {
                try
                {
                    await SendWebhookAsync(payload, webhookUrl, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to send webhook for event {EventType}. Will be retried by outbox processor.",
                        evt.EventType);
                }
            }, CancellationToken.None);
        }

        private async Task StoreOutboxEventAsync(WebhookPayload payload, string webhookUrl, CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var outboxEntry = new WebhookOutboxEntry
            {
                EventId = payload.EventId,
                EventType = payload.EventType,
                WebhookUrl = webhookUrl,
                Payload = JsonSerializer.Serialize(payload),
                CreatedAt = DateTime.UtcNow,
                Status = WebhookOutboxStatus.Pending
            };

            db.WebhookOutboxEntries.Add(outboxEntry);
            await db.SaveChangesAsync(cancellationToken);

            _logger.LogDebug(
                "Stored outbox entry {EventId} for event {EventType}",
                payload.EventId, payload.EventType);
        }

        private async Task SendWebhookAsync(WebhookPayload payload, string webhookUrl, CancellationToken cancellationToken)
        {
            var client = _httpClientFactory.CreateClient("Webhooks");
            client.Timeout = TimeSpan.FromSeconds(30);

            var response = await client.PostAsJsonAsync(webhookUrl, payload, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Successfully sent webhook for event {EventType}, EventId={EventId}",
                    payload.EventType, payload.EventId);

                await MarkOutboxEntryCompletedAsync(payload.EventId, cancellationToken);
            }
            else
            {
                _logger.LogWarning(
                    "Webhook failed for event {EventType}: {StatusCode}",
                    payload.EventType, response.StatusCode);
                throw new HttpRequestException($"Webhook returned {response.StatusCode}");
            }
        }

        private async Task MarkOutboxEntryCompletedAsync(string eventId, CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var entry = await db.WebhookOutboxEntries
                .FirstOrDefaultAsync(e => e.EventId == eventId, cancellationToken);
            
            if (entry != null)
            {
                entry.Status = WebhookOutboxStatus.Completed;
                entry.ProcessedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    public class WebhookPayload
    {
        public string EventId { get; set; } = null!;
        public string EventType { get; set; } = null!;
        public DateTime OccurredAt { get; set; }
        public DeliveryEventData Data { get; set; } = null!;
    }

    public class DeliveryEventData
    {
        public int OrderId { get; set; }
        public int AssignmentId { get; set; }
        public string? OldStatus { get; set; }
        public string NewStatus { get; set; } = null!;
        public string? AgentId { get; set; }
        public string? ChangedByUserId { get; set; }
        public string? CorrelationId { get; set; }
        public Dictionary<string, object>? Metadata { get; set; }
    }
}
