namespace OvensHug.DTOs.ResponseDTOs
{
    public class SecurityAuditLogDTO
    {
        public int Id { get; set; }

        public string? ActorEmail { get; set; }

        public string? TargetEmail { get; set; }

        public string Action { get; set; } = null!;

        public string Result { get; set; } = null!;

        public string Severity { get; set; } = null!;

        public DateTime TimestampUtc { get; set; }

        public string? IpAddress { get; set; }

        public string? CorrelationId { get; set; }

        public string? Controller { get; set; }

        public string? Category { get; set; }
    }
}
