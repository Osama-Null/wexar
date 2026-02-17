using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public enum WebhookOutboxStatus
    {
        Pending = 0,
        Completed = 1,
        Failed = 2
    }

    public class WebhookOutboxEntry
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string EventId { get; set; } = null!;

        [Required]
        [MaxLength(100)]
        public string EventType { get; set; } = null!;

        [Required]
        [MaxLength(500)]
        public string WebhookUrl { get; set; } = null!;

        [Required]
        public string Payload { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ProcessedAt { get; set; }

        public WebhookOutboxStatus Status { get; set; } = WebhookOutboxStatus.Pending;

        public int RetryCount { get; set; }

        [MaxLength(1000)]
        public string? LastError { get; set; }
    }
}
