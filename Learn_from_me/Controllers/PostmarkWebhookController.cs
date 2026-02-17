using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Handles Postmark webhook events for email delivery tracking.
    /// Endpoint: POST /api/v1/webhooks/postmark
    /// Secured with Basic Auth - configure in Postmark webhook settings.
    /// </summary>
    [ApiController]
    [Route("api/v1/webhooks/postmark")]
    [EnableRateLimiting("fixed-per-ip")]
    public class PostmarkWebhookController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PostmarkWebhookController> _logger;
        private readonly IConfiguration _configuration;
        
        public PostmarkWebhookController(
            ApplicationDbContext context,
            ILogger<PostmarkWebhookController> logger,
            IConfiguration configuration)
        {
            _context = context;
            _logger = logger;
            _configuration = configuration;
        }
        
        /// <summary>
        /// Receives Postmark webhook events (Delivery, Bounce, SpamComplaint, Open, Click, SubscriptionChange).
        /// Configure this URL in Postmark: https://api.ovenshugkw.com/api/v1/webhooks/postmark
        /// Enable Basic Auth in Postmark with username "postmark" and your configured password.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> HandleWebhook([FromBody] JsonElement rawPayload)
        {
            // Validate Basic Auth
            if (!ValidateBasicAuth())
            {
                _logger.LogWarning("[Postmark Webhook] Unauthorized request - invalid or missing Basic Auth");
                return Unauthorized(new { error = "Invalid credentials" });
            }
            
            PostmarkWebhookEvent? webhookEvent;
            try
            {
                webhookEvent = JsonSerializer.Deserialize<PostmarkWebhookEvent>(rawPayload.GetRawText(), 
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Postmark Webhook] Failed to deserialize payload");
                return BadRequest(new { error = "Invalid webhook payload" });
            }
            
            if (webhookEvent == null || string.IsNullOrEmpty(webhookEvent.RecordType))
            {
                return BadRequest(new { error = "Invalid webhook payload" });
            }
            
            _logger.LogInformation(
                "[Postmark Webhook] Received {RecordType} event for MessageID: {MessageId}, To: {Recipient}",
                webhookEvent.RecordType, webhookEvent.MessageID, webhookEvent.Recipient ?? webhookEvent.Email);
            
            try
            {
                // Store all events in EmailEvents table
                var emailEvent = await CreateEmailEventAsync(webhookEvent, rawPayload.GetRawText());
                
                // Handle specific event types that need additional processing
                switch (webhookEvent.RecordType.ToLowerInvariant())
                {
                    case "bounce":
                        HandleBounce(webhookEvent, emailEvent);
                        break;
                        
                    case "spamcomplaint":
                        await HandleSpamComplaintAsync(webhookEvent, emailEvent);
                        break;
                        
                    case "subscriptionchange":
                        await HandleSubscriptionChangeAsync(webhookEvent, emailEvent);
                        break;
                }
                
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing Postmark webhook for {MessageId}", webhookEvent.MessageID);
                // Still return 200 to prevent Postmark from retrying
            }
            
            return Ok(new { received = true });
        }
        
        /// <summary>
        /// Creates an EmailEvent record from the webhook payload.
        /// </summary>
        private async Task<EmailEvent> CreateEmailEventAsync(PostmarkWebhookEvent webhookEvent, string rawPayload)
        {
            var recipient = webhookEvent.Recipient ?? webhookEvent.Email ?? "";
            
            // Try to find the user for this email
            var user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email == recipient);
            
            var emailEvent = new EmailEvent
            {
                RecordType = webhookEvent.RecordType ?? "Unknown",
                MessageId = webhookEvent.MessageID ?? "",
                Recipient = recipient,
                MessageStream = webhookEvent.MessageStream,
                Tag = webhookEvent.Tag,
                EventTimestamp = GetEventTimestamp(webhookEvent),
                RawPayload = rawPayload,
                UserId = user?.Id,
                
                // Bounce/Spam specific
                BounceType = webhookEvent.Type,
                TypeCode = webhookEvent.TypeCode > 0 ? webhookEvent.TypeCode : null,
                Description = webhookEvent.Description,
                IsInactive = webhookEvent.Inactive,
                CanActivate = webhookEvent.CanActivate,
                Subject = webhookEvent.Subject,
                FromEmail = webhookEvent.From,
                
                // Open/Click specific
                IsFirstOpen = webhookEvent.FirstOpen,
                Platform = webhookEvent.Platform,
                UserAgent = webhookEvent.UserAgent,
                ClientName = webhookEvent.Client?.Name,
                OsName = webhookEvent.OS?.Name,
                Country = webhookEvent.Geo?.Country,
                City = webhookEvent.Geo?.City,
                IpAddress = webhookEvent.Geo?.IP,
                ClickedLink = webhookEvent.OriginalLink,
                ClickLocation = webhookEvent.ClickLocation,
                ReadSeconds = webhookEvent.ReadSeconds,
                
                // Subscription specific
                ChangeOrigin = webhookEvent.Origin,
                SuppressSending = webhookEvent.SuppressSending,
                SuppressionReason = webhookEvent.SuppressionReason,
                
                // Additional fields
                BounceId = webhookEvent.ID,
                ServerId = webhookEvent.ServerID,
                Details = webhookEvent.Details?.Length > 1000 ? webhookEvent.Details[..1000] : webhookEvent.Details,
                Metadata = webhookEvent.Metadata != null ? JsonSerializer.Serialize(webhookEvent.Metadata) : null
            };
            
            _context.EmailEvents.Add(emailEvent);
            return emailEvent;
        }
        
        private static DateTime GetEventTimestamp(PostmarkWebhookEvent webhookEvent)
        {
            return webhookEvent.DeliveredAt 
                ?? webhookEvent.BouncedAt 
                ?? webhookEvent.ReceivedAt 
                ?? webhookEvent.ChangedAt 
                ?? DateTime.UtcNow;
        }
        
        private void HandleBounce(PostmarkWebhookEvent webhookEvent, EmailEvent emailEvent)
        {
            _logger.LogWarning(
                "[Email Bounce] Type: {BounceType}, Email: {Email}, Description: {Description}",
                webhookEvent.Type, emailEvent.Recipient, webhookEvent.Description);
            
            // For hard bounces, log an audit entry
            if (webhookEvent.Type == "HardBounce" && emailEvent.UserId != null)
            {
                _context.AuditLogs.Add(new AuditLog
                {
                    EntityName = "User",
                    Action = $"EmailHardBounce: {webhookEvent.Description}",
                    Timestamp = DateTime.UtcNow,
                    UserId = emailEvent.UserId
                });
                
                _logger.LogWarning(
                    "Hard bounce detected for user {UserId} ({Email}). Consider marking email as undeliverable.",
                    emailEvent.UserId, emailEvent.Recipient);
            }
        }
        
        private Task HandleSpamComplaintAsync(PostmarkWebhookEvent webhookEvent, EmailEvent emailEvent)
        {
            _logger.LogWarning(
                "[Spam Complaint] Email: {Email}, MessageID: {MessageId}",
                emailEvent.Recipient, webhookEvent.MessageID);
            
            if (emailEvent.UserId != null)
            {
                _context.AuditLogs.Add(new AuditLog
                {
                    EntityName = "User",
                    Action = $"EmailSpamComplaint: Tag={webhookEvent.Tag}",
                    Timestamp = DateTime.UtcNow,
                    UserId = emailEvent.UserId
                });
            }
            
            return Task.CompletedTask;
        }
        
        private Task HandleSubscriptionChangeAsync(PostmarkWebhookEvent webhookEvent, EmailEvent emailEvent)
        {
            _logger.LogInformation(
                "[Subscription Change] Email: {Email}, Suppress: {Suppress}, Reason: {Reason}",
                emailEvent.Recipient, webhookEvent.SuppressSending, webhookEvent.SuppressionReason);
            
            if (emailEvent.UserId != null)
            {
                _context.AuditLogs.Add(new AuditLog
                {
                    EntityName = "User",
                    Action = $"EmailSubscriptionChange: Suppress={webhookEvent.SuppressSending}, Reason={webhookEvent.SuppressionReason}",
                    Timestamp = DateTime.UtcNow,
                    UserId = emailEvent.UserId
                });
            }
            
            return Task.CompletedTask;
        }
        
        /// <summary>
        /// Validates Basic Auth header against configured credentials.
        /// </summary>
        private bool ValidateBasicAuth()
        {
            var expectedPassword = _configuration["Postmark:WebhookPassword"];
            
            if (string.IsNullOrWhiteSpace(expectedPassword))
            {
                var env = _configuration["ASPNETCORE_ENVIRONMENT"] ?? "Production";
                if (env.Equals("Development", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogDebug("[Postmark Webhook] No WebhookPassword configured, skipping auth in Development");
                    return true;
                }
                _logger.LogError("[Postmark Webhook] WebhookPassword not configured in production");
                return false;
            }
            
            var authHeader = Request.Headers.Authorization.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            
            try
            {
                var encodedCredentials = authHeader["Basic ".Length..].Trim();
                var decodedBytes = Convert.FromBase64String(encodedCredentials);
                var credentials = Encoding.UTF8.GetString(decodedBytes);
                var parts = credentials.Split(':', 2);
                
                if (parts.Length != 2) return false;
                
                return string.Equals(parts[0], "postmark", StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(parts[1], expectedPassword, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }
    }
    
    #region Postmark Webhook DTOs
    
    public class PostmarkWebhookEvent
    {
        [JsonPropertyName("RecordType")]
        public string? RecordType { get; set; }
        
        [JsonPropertyName("ID")]
        public long? ID { get; set; }
        
        [JsonPropertyName("ServerID")]
        public int? ServerID { get; set; }
        
        [JsonPropertyName("MessageID")]
        public string? MessageID { get; set; }
        
        [JsonPropertyName("Recipient")]
        public string? Recipient { get; set; }
        
        [JsonPropertyName("Email")]
        public string? Email { get; set; }
        
        [JsonPropertyName("Type")]
        public string? Type { get; set; }
        
        [JsonPropertyName("TypeCode")]
        public int TypeCode { get; set; }
        
        [JsonPropertyName("Tag")]
        public string? Tag { get; set; }
        
        [JsonPropertyName("MessageStream")]
        public string? MessageStream { get; set; }
        
        [JsonPropertyName("Description")]
        public string? Description { get; set; }
        
        [JsonPropertyName("Details")]
        public string? Details { get; set; }
        
        [JsonPropertyName("Subject")]
        public string? Subject { get; set; }
        
        [JsonPropertyName("From")]
        public string? From { get; set; }
        
        [JsonPropertyName("Inactive")]
        public bool? Inactive { get; set; }
        
        [JsonPropertyName("CanActivate")]
        public bool? CanActivate { get; set; }
        
        // Timestamps
        [JsonPropertyName("DeliveredAt")]
        public DateTime? DeliveredAt { get; set; }
        
        [JsonPropertyName("BouncedAt")]
        public DateTime? BouncedAt { get; set; }
        
        [JsonPropertyName("ReceivedAt")]
        public DateTime? ReceivedAt { get; set; }
        
        [JsonPropertyName("ChangedAt")]
        public DateTime? ChangedAt { get; set; }
        
        // Open tracking
        [JsonPropertyName("FirstOpen")]
        public bool? FirstOpen { get; set; }
        
        [JsonPropertyName("Platform")]
        public string? Platform { get; set; }
        
        [JsonPropertyName("ReadSeconds")]
        public int? ReadSeconds { get; set; }
        
        [JsonPropertyName("UserAgent")]
        public string? UserAgent { get; set; }
        
        // Click tracking
        [JsonPropertyName("OriginalLink")]
        public string? OriginalLink { get; set; }
        
        [JsonPropertyName("ClickLocation")]
        public string? ClickLocation { get; set; }
        
        // Subscription change
        [JsonPropertyName("Origin")]
        public string? Origin { get; set; }
        
        [JsonPropertyName("SuppressSending")]
        public bool? SuppressSending { get; set; }
        
        [JsonPropertyName("SuppressionReason")]
        public string? SuppressionReason { get; set; }
        
        // Metadata (custom data sent with email)
        [JsonPropertyName("Metadata")]
        public Dictionary<string, string>? Metadata { get; set; }
        
        // Nested objects
        [JsonPropertyName("OS")]
        public PostmarkOsInfo? OS { get; set; }
        
        [JsonPropertyName("Client")]
        public PostmarkClientInfo? Client { get; set; }
        
        [JsonPropertyName("Geo")]
        public PostmarkGeoInfo? Geo { get; set; }
    }
    
    public class PostmarkOsInfo
    {
        [JsonPropertyName("Name")]
        public string? Name { get; set; }
        
        [JsonPropertyName("Family")]
        public string? Family { get; set; }
        
        [JsonPropertyName("Company")]
        public string? Company { get; set; }
    }
    
    public class PostmarkClientInfo
    {
        [JsonPropertyName("Name")]
        public string? Name { get; set; }
        
        [JsonPropertyName("Family")]
        public string? Family { get; set; }
        
        [JsonPropertyName("Company")]
        public string? Company { get; set; }
    }
    
    public class PostmarkGeoInfo
    {
        [JsonPropertyName("IP")]
        public string? IP { get; set; }
        
        [JsonPropertyName("City")]
        public string? City { get; set; }
        
        [JsonPropertyName("Country")]
        public string? Country { get; set; }
        
        [JsonPropertyName("CountryISOCode")]
        public string? CountryISOCode { get; set; }
        
        [JsonPropertyName("Region")]
        public string? Region { get; set; }
        
        [JsonPropertyName("RegionISOCode")]
        public string? RegionISOCode { get; set; }
        
        [JsonPropertyName("Zip")]
        public string? Zip { get; set; }
        
        [JsonPropertyName("Coords")]
        public string? Coords { get; set; }
    }
    
    #endregion
}
