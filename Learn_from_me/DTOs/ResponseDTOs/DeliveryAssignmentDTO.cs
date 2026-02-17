using OvensHug.Models;

namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Response DTO for delivery assignments.  Provides full details about the
    /// delivery assignment lifecycle.
    /// </summary>
    public class DeliveryAssignmentDTO
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string DeliveryAgentId { get; set; } = null!;
        public string? DeliveryAgentName { get; set; }
        public DateTime AssignedAt { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public DateTime? PickedUpAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? FailedAt { get; set; }
        public DeliveryStatus Status { get; set; }
        public DeliveryFailureReason? FailureReason { get; set; }
        public string? FailureNotes { get; set; }
        public bool HasDeliveryProof { get; set; }
    }
}
