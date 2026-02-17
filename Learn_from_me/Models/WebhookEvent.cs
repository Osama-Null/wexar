using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class WebhookEvent
    {
        public int Id { get; set; }

        [Required, StringLength(50)]
        public string Provider { get; set; } = "upayments";

        [Required, StringLength(50)]
        public string EventType { get; set; } = string.Empty;  // CAPTURED, FAILED, etc.

        [Required, StringLength(100)]
        public string TrackId { get; set; } = string.Empty;

        [StringLength(100)]
        public string? PaymentId { get; set; }

        public int? OrderId { get; set; }  // Our internal order ID

        [Required]
        public string RawPayload { get; set; } = string.Empty;  // JSON payload (sanitized)

        public bool Processed { get; set; }

        public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ProcessedAt { get; set; }

        [StringLength(500)]
        public string? ProcessingError { get; set; }
    }
}
