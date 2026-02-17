using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    public class WebhookOutboxProcessor : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<WebhookOutboxProcessor> _logger;
        private readonly IWebhookUrlValidator _urlValidator;
        private readonly TimeSpan _interval = TimeSpan.FromSeconds(30);
        private readonly int _maxRetries = 5;

        public WebhookOutboxProcessor(
            IServiceScopeFactory scopeFactory,
            IHttpClientFactory httpClientFactory,
            ILogger<WebhookOutboxProcessor> logger,
            IWebhookUrlValidator urlValidator)
        {
            _scopeFactory = scopeFactory;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _urlValidator = urlValidator;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("WebhookOutboxProcessor started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessPendingWebhooksAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing webhook outbox.");
                }

                await Task.Delay(_interval, stoppingToken);
            }
        }

        private async Task ProcessPendingWebhooksAsync(CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var pendingEntries = await db.WebhookOutboxEntries
                .Where(e => e.Status == WebhookOutboxStatus.Pending && e.RetryCount < _maxRetries)
                .OrderBy(e => e.CreatedAt)
                .Take(10)
                .ToListAsync(cancellationToken);

            foreach (var entry in pendingEntries)
            {
                if (!_urlValidator.IsAllowedUrl(entry.WebhookUrl))
                {
                    _logger.LogWarning(
                        "Webhook URL validation failed for outbox entry {EventId}. Marking as failed. URL: {Url}",
                        entry.EventId, entry.WebhookUrl);
                    entry.Status = WebhookOutboxStatus.Failed;
                    entry.LastError = "URL validation failed: SSRF protection blocked this URL";
                    continue;
                }

                try
                {
                    var client = _httpClientFactory.CreateClient("Webhooks");
                    client.Timeout = TimeSpan.FromSeconds(30);

                    var payload = JsonSerializer.Deserialize<WebhookPayload>(entry.Payload);
                    var response = await client.PostAsJsonAsync(entry.WebhookUrl, payload, cancellationToken);

                    if (response.IsSuccessStatusCode)
                    {
                        entry.Status = WebhookOutboxStatus.Completed;
                        entry.ProcessedAt = DateTime.UtcNow;
                        _logger.LogInformation(
                            "Successfully delivered webhook {EventId} for {EventType}.",
                            entry.EventId, entry.EventType);
                    }
                    else
                    {
                        entry.RetryCount++;
                        entry.LastError = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
                        
                        if (entry.RetryCount >= _maxRetries)
                        {
                            entry.Status = WebhookOutboxStatus.Failed;
                            _logger.LogWarning(
                                "Webhook {EventId} exceeded max retries. Marking as failed.",
                                entry.EventId);
                        }
                    }
                }
                catch (Exception ex)
                {
                    entry.RetryCount++;
                    entry.LastError = ex.Message;
                    
                    if (entry.RetryCount >= _maxRetries)
                    {
                        entry.Status = WebhookOutboxStatus.Failed;
                        _logger.LogWarning(ex,
                            "Webhook {EventId} exceeded max retries due to exception. Marking as failed.",
                            entry.EventId);
                    }
                    else
                    {
                        _logger.LogWarning(ex,
                            "Webhook {EventId} failed (attempt {Attempt}/{MaxRetries}).",
                            entry.EventId, entry.RetryCount, _maxRetries);
                    }
                }
            }

            if (pendingEntries.Count > 0)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
