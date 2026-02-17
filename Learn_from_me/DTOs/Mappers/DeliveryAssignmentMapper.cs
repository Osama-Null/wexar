using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;

namespace OvensHug.DTOs.Mappers
{
    public static class DeliveryAssignmentMapper
    {
        public static DeliveryAssignmentDTO ToDTO(this DeliveryAssignment assignment)
        {
            string? agentName = null;
            if (assignment.DeliveryAgent != null)
            {
                var first = (assignment.DeliveryAgent.FirstName ?? string.Empty).Trim();
                var last = (assignment.DeliveryAgent.LastName ?? string.Empty).Trim();
                var fullName = string.Join(" ", new[] { first, last }.Where(s => !string.IsNullOrWhiteSpace(s)));
                agentName = !string.IsNullOrWhiteSpace(fullName)
                    ? fullName
                    : (assignment.DeliveryAgent.Email ?? assignment.DeliveryAgent.UserName);
            }

            return new DeliveryAssignmentDTO
            {
                Id = assignment.Id,
                OrderId = assignment.OrderId,
                DeliveryAgentId = assignment.DeliveryAgentId,
                DeliveryAgentName = agentName,
                AssignedAt = assignment.AssignedAt,
                AcceptedAt = assignment.AcceptedAt,
                PickedUpAt = assignment.PickedUpAt,
                DeliveredAt = assignment.DeliveredAt,
                FailedAt = assignment.FailedAt,
                Status = assignment.Status,
                FailureReason = assignment.FailureReason,
                FailureNotes = assignment.FailureNotes,
                HasDeliveryProof = !string.IsNullOrEmpty(assignment.DeliveryProof)
            };
        }
    }
}
