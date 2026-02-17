using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class SecurityAuditLog
    {
        public int Id { get; set; }

        [StringLength(450)]
        public string? ActorUserId { get; set; }

        [StringLength(256)]
        public string? ActorEmail { get; set; }

        [StringLength(450)]
        public string? TargetUserId { get; set; }

        [StringLength(256)]
        public string? TargetEmail { get; set; }

        [Required]
        [StringLength(100)]
        public string Action { get; set; } = null!;

        public AuditResult Result { get; set; }

        public AuditSeverity Severity { get; set; }

        public DateTime Timestamp { get; set; }

        [StringLength(50)]
        public string? CorrelationId { get; set; }

        [StringLength(50)]
        public string? IpAddress { get; set; }

        [StringLength(500)]
        public string? UserAgent { get; set; }

        public string? MetadataJson { get; set; }

        [StringLength(200)]
        public string? RequestPath { get; set; }

        [StringLength(50)]
        public string? Controller { get; set; }

        [StringLength(50)]
        public string? Category { get; set; }
    }
}
