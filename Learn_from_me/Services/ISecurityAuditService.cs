using OvensHug.Models;

namespace OvensHug.Services
{
    public record SecurityAuditEvent
    {
        public string? ActorUserId { get; init; }
        public string? ActorEmail { get; init; }
        public string? TargetUserId { get; init; }
        public string? TargetEmail { get; init; }
        public required string Action { get; init; }
        public AuditResult Result { get; init; } = AuditResult.Success;
        public AuditSeverity Severity { get; init; } = AuditSeverity.Low;
        public string? IpAddress { get; init; }
        public string? UserAgent { get; init; }
        public string? CorrelationId { get; init; }
        public string? MetadataJson { get; init; }
        public string? RequestPath { get; init; }
        public string? Controller { get; init; }
        public string? Category { get; init; }
    }

    public record SecurityAuditQuery
    {
        public DateTime? StartDate { get; init; }
        public DateTime? EndDate { get; init; }
        public string? ActorUserId { get; init; }
        public string? TargetUserId { get; init; }
        public string? Action { get; init; }
        public AuditSeverity? MinSeverity { get; init; }
        public string? Controller { get; init; }
        public string? Category { get; init; }
        public int PageNumber { get; init; } = 1;
        public int PageSize { get; init; } = 50;
    }

    public interface ISecurityAuditService
    {
        Task LogAsync(SecurityAuditEvent evt, CancellationToken ct = default);
        Task<List<SecurityAuditLog>> GetLogsAsync(SecurityAuditQuery query, CancellationToken ct = default);
        Task<int> GetTotalCountAsync(SecurityAuditQuery query, CancellationToken ct = default);
    }
}
