using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OvensHug.Models
{
    /// <summary>
    /// Stores Postmark webhook events for email tracking and analytics.
    /// Tracks delivery, bounces, spam complaints, opens, clicks, and subscription changes.
    /// </summary>
    public class EmailEvent
    {
        [Key]
        public int Id { get; set; }
        
        /// <summary>
        /// Type of event: Delivery, Bounce, SpamComplaint, Open, Click, SubscriptionChange
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string RecordType { get; set; } = string.Empty;
        
        /// <summary>
        /// Postmark Message ID (for correlation)
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string MessageId { get; set; } = string.Empty;
        
        /// <summary>
        /// Recipient email address
        /// </summary>
        [Required]
        [MaxLength(256)]
        public string Recipient { get; set; } = string.Empty;
        
        /// <summary>
        /// Message stream (outbound, broadcast, etc.)
        /// </summary>
        [MaxLength(50)]
        public string? MessageStream { get; set; }
        
        /// <summary>
        /// Email tag for categorization
        /// </summary>
        [MaxLength(100)]
        public string? Tag { get; set; }
        
        /// <summary>
        /// When the event occurred (from Postmark)
        /// </summary>
        public DateTime EventTimestamp { get; set; }
        
        /// <summary>
        /// When we received the webhook
        /// </summary>
        public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
        
        // ==================== BOUNCE/SPAM SPECIFIC ====================
        
        /// <summary>
        /// Bounce type: HardBounce, SoftBounce, Transient, etc.
        /// </summary>
        [MaxLength(50)]
        public string? BounceType { get; set; }
        
        /// <summary>
        /// Bounce type code from Postmark
        /// </summary>
        public int? TypeCode { get; set; }
        
        /// <summary>
        /// Human-readable bounce/complaint description
        /// </summary>
        [MaxLength(500)]
        public string? Description { get; set; }
        
        /// <summary>
        /// Whether the recipient is now inactive in Postmark
        /// </summary>
        public bool? IsInactive { get; set; }
        
        /// <summary>
        /// Whether the recipient can be reactivated
        /// </summary>
        public bool? CanActivate { get; set; }
        
        /// <summary>
        /// Email subject (for bounces/spam complaints)
        /// </summary>
        [MaxLength(500)]
        public string? Subject { get; set; }
        
        /// <summary>
        /// Sender email address
        /// </summary>
        [MaxLength(256)]
        public string? FromEmail { get; set; }
        
        // ==================== OPEN/CLICK SPECIFIC ====================
        
        /// <summary>
        /// Whether this is the first open
        /// </summary>
        public bool? IsFirstOpen { get; set; }
        
        /// <summary>
        /// Platform: Desktop, Mobile, WebMail, Unknown
        /// </summary>
        [MaxLength(50)]
        public string? Platform { get; set; }
        
        /// <summary>
        /// User agent string
        /// </summary>
        [MaxLength(500)]
        public string? UserAgent { get; set; }
        
        /// <summary>
        /// Client/browser name
        /// </summary>
        [MaxLength(100)]
        public string? ClientName { get; set; }
        
        /// <summary>
        /// OS name
        /// </summary>
        [MaxLength(100)]
        public string? OsName { get; set; }
        
        /// <summary>
        /// Country from geo data
        /// </summary>
        [MaxLength(100)]
        public string? Country { get; set; }
        
        /// <summary>
        /// City from geo data
        /// </summary>
        [MaxLength(100)]
        public string? City { get; set; }
        
        /// <summary>
        /// IP address
        /// </summary>
        [MaxLength(45)]
        public string? IpAddress { get; set; }
        
        /// <summary>
        /// Clicked link URL (for Click events)
        /// </summary>
        [MaxLength(2000)]
        public string? ClickedLink { get; set; }
        
        /// <summary>
        /// Click location: HTML, Text
        /// </summary>
        [MaxLength(20)]
        public string? ClickLocation { get; set; }
        
        /// <summary>
        /// Seconds spent reading (for Open events)
        /// </summary>
        public int? ReadSeconds { get; set; }
        
        // ==================== SUBSCRIPTION SPECIFIC ====================
        
        /// <summary>
        /// Who initiated the change: Recipient, Admin, API
        /// </summary>
        [MaxLength(50)]
        public string? ChangeOrigin { get; set; }
        
        /// <summary>
        /// Whether sending is now suppressed
        /// </summary>
        public bool? SuppressSending { get; set; }
        
        /// <summary>
        /// Reason for suppression
        /// </summary>
        [MaxLength(100)]
        public string? SuppressionReason { get; set; }
        
        // ==================== ADDITIONAL FIELDS ====================
        
        /// <summary>
        /// Postmark Bounce ID (for API correlation)
        /// </summary>
        public long? BounceId { get; set; }
        
        /// <summary>
        /// Postmark Server ID
        /// </summary>
        public int? ServerId { get; set; }
        
        /// <summary>
        /// Additional details from Postmark
        /// </summary>
        [MaxLength(1000)]
        public string? Details { get; set; }
        
        /// <summary>
        /// Custom metadata sent with the email (JSON)
        /// Useful for correlating emails to orders, users, etc.
        /// </summary>
        [Column(TypeName = "nvarchar(max)")]
        public string? Metadata { get; set; }
        
        /// <summary>
        /// Full JSON payload for reference/debugging
        /// </summary>
        [Column(TypeName = "nvarchar(max)")]
        public string? RawPayload { get; set; }
        
        /// <summary>
        /// Linked user ID (if recipient matches a user)
        /// </summary>
        public string? UserId { get; set; }
        
        [ForeignKey(nameof(UserId))]
        public ApplicationUser? User { get; set; }
    }
}
