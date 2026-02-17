using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Tracks the history of delivery assignment changes including reassignments
    /// and status transitions. Provides full audit trail for delivery operations.
    /// </summary>
    public class DeliveryAssignmentHistory
    {
        public int Id { get; set; }

        /// <summary>
        /// The assignment this history entry belongs to.
        /// </summary>
        public int AssignmentId { get; set; }
        public DeliveryAssignment Assignment { get; set; } = null!;

        /// <summary>
        /// The order ID for quick lookups without joining to assignment.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Previous agent ID (null for initial assignment).
        /// </summary>
        [MaxLength(450)]
        public string? FromAgentId { get; set; }

        /// <summary>
        /// New agent ID (null if this is just a status change, not reassignment).
        /// </summary>
        [MaxLength(450)]
        public string? ToAgentId { get; set; }

        /// <summary>
        /// Previous delivery status (null for initial assignment).
        /// </summary>
        public DeliveryStatus? FromStatus { get; set; }

        /// <summary>
        /// New delivery status.
        /// </summary>
        public DeliveryStatus? ToStatus { get; set; }

        /// <summary>
        /// Type of change: "Assignment", "Reassignment", "StatusChange", "InitialImport".
        /// </summary>
        [MaxLength(50)]
        public string ChangeType { get; set; } = "StatusChange";

        /// <summary>
        /// Optional reason for the change (especially for reassignments or failures).
        /// </summary>
        [MaxLength(500)]
        public string? Reason { get; set; }

        /// <summary>
        /// Failure reason code if the status changed to Failed.
        /// </summary>
        public DeliveryFailureReason? FailureReason { get; set; }

        /// <summary>
        /// User who made the change.
        /// </summary>
        [MaxLength(450)]
        public string? ChangedByUserId { get; set; }

        /// <summary>
        /// When the change occurred.
        /// </summary>
        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Request/correlation ID for tracing.
        /// </summary>
        [MaxLength(100)]
        public string? CorrelationId { get; set; }
    }
}
