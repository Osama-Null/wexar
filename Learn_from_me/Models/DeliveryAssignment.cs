using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Associates a delivery agent with an order. Tracks the delivery task lifecycle
    /// separately from the order lifecycle. Only orders that have been processed
    /// should be assigned to delivery agents.
    /// </summary>
    public class DeliveryAssignment
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        /// <summary>
        /// The delivery agent currently assigned to this order.
        /// </summary>
        [MaxLength(450)]
        public string DeliveryAgentId { get; set; } = null!;
        public ApplicationUser DeliveryAgent { get; set; } = null!;

        /// <summary>
        /// When the assignment was created.
        /// </summary>
        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the agent accepted the assignment (if acceptance flow is used).
        /// </summary>
        public DateTime? AcceptedAt { get; set; }

        /// <summary>
        /// When the agent physically picked up the order.
        /// </summary>
        public DateTime? PickedUpAt { get; set; }

        /// <summary>
        /// When the order was delivered to the customer.
        /// </summary>
        public DateTime? DeliveredAt { get; set; }

        /// <summary>
        /// When a delivery attempt failed (if applicable).
        /// </summary>
        public DateTime? FailedAt { get; set; }

        /// <summary>
        /// Current status of this delivery assignment.
        /// </summary>
        public DeliveryStatus Status { get; set; } = DeliveryStatus.Assigned;

        /// <summary>
        /// Reason for failure if Status is Failed.
        /// </summary>
        public DeliveryFailureReason? FailureReason { get; set; }

        /// <summary>
        /// Additional notes about failure.
        /// </summary>
        [MaxLength(500)]
        public string? FailureNotes { get; set; }

        /// <summary>
        /// Proof of delivery (e.g., photo URL, signature data).
        /// </summary>
        [MaxLength(1000)]
        public string? DeliveryProof { get; set; }

        /// <summary>
        /// Concurrency token for optimistic locking.
        /// </summary>
        [Timestamp]
        public byte[]? RowVersion { get; set; }

        /// <summary>
        /// History of changes to this assignment (reassignments, status changes).
        /// </summary>
        public ICollection<DeliveryAssignmentHistory> History { get; set; } = new List<DeliveryAssignmentHistory>();
    }
}
