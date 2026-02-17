using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a pending integration event to be processed by an outbox
    /// publisher.  The outbox pattern ensures that database state and
    /// event publication are part of the same transaction, providing
    /// reliable message delivery.  Each entry is processed exactly once.
    /// </summary>
    public class OutboxMessage
    {
        public int Id { get; set; }
        public DateTime OccurredOn { get; set; } = DateTime.UtcNow;
        [Required, StringLength(100)]
        public string Type { get; set; } = null!;
        [Required]
        public string Payload { get; set; } = null!;
        public DateTime? ProcessedOn { get; set; }
    }
}
