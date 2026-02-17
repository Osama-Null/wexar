using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services
{
    /// <summary>
    /// Result of a delivery lifecycle operation.
    /// </summary>
    public class DeliveryOperationResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
        public DeliveryAssignment? Assignment { get; set; }
        public DeliveryLifecycleEvent? Event { get; set; }

        public static DeliveryOperationResult Ok(DeliveryAssignment assignment, DeliveryLifecycleEvent? evt = null)
            => new() { Success = true, Assignment = assignment, Event = evt };

        public static DeliveryOperationResult Error(string message)
            => new() { Success = false, ErrorMessage = message };
    }

    /// <summary>
    /// Represents a delivery lifecycle event for webhooks and logging.
    /// </summary>
    public class DeliveryLifecycleEvent
    {
        public string EventType { get; set; } = null!;
        public int OrderId { get; set; }
        public int AssignmentId { get; set; }
        public DeliveryStatus? OldStatus { get; set; }
        public DeliveryStatus NewStatus { get; set; }
        public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
        public string? AgentId { get; set; }
        public string? ChangedByUserId { get; set; }
        public string? CorrelationId { get; set; }
        public Dictionary<string, object>? Metadata { get; set; }
    }

    /// <summary>
    /// Centralizes all delivery lifecycle logic including status transitions,
    /// history tracking, and event emission.
    /// </summary>
    public interface IDeliveryLifecycleService
    {
        /// <summary>
        /// Assign a delivery agent to an order.
        /// </summary>
        Task<DeliveryOperationResult> AssignAsync(int orderId, string agentId, string changedByUserId, string? correlationId = null);

        /// <summary>
        /// Reassign an order to a different agent.
        /// </summary>
        Task<DeliveryOperationResult> ReassignAsync(int orderId, string newAgentId, string changedByUserId, string? reason = null, string? correlationId = null);

        /// <summary>
        /// Agent accepts the assignment.
        /// </summary>
        Task<DeliveryOperationResult> AcceptAsync(int assignmentId, string agentId, string? correlationId = null);

        /// <summary>
        /// Agent confirms physical pickup of the order.
        /// </summary>
        Task<DeliveryOperationResult> PickupAsync(int assignmentId, string agentId, string? correlationId = null);

        /// <summary>
        /// Agent confirms delivery to customer.
        /// </summary>
        Task<DeliveryOperationResult> DeliverAsync(int assignmentId, string agentId, string? deliveryProof = null, string? correlationId = null);

        /// <summary>
        /// Agent reports delivery failure.
        /// </summary>
        Task<DeliveryOperationResult> FailAsync(int assignmentId, string agentId, DeliveryFailureReason reason, string? notes = null, string? correlationId = null);

        /// <summary>
        /// Get assignment by ID.
        /// </summary>
        Task<DeliveryAssignment?> GetAssignmentAsync(int assignmentId);

        /// <summary>
        /// Get assignment for an order.
        /// </summary>
        Task<DeliveryAssignment?> GetAssignmentByOrderAsync(int orderId);
    }

    public class DeliveryLifecycleService : IDeliveryLifecycleService
    {
        private readonly ApplicationDbContext _db;
        private readonly IFeatureFlagService _featureFlags;
        private readonly IDeliveryEventPublisher _eventPublisher;
        private readonly ILogger<DeliveryLifecycleService> _logger;

        public DeliveryLifecycleService(
            ApplicationDbContext db,
            IFeatureFlagService featureFlags,
            IDeliveryEventPublisher eventPublisher,
            ILogger<DeliveryLifecycleService> logger)
        {
            _db = db;
            _featureFlags = featureFlags;
            _eventPublisher = eventPublisher;
            _logger = logger;
        }

        public async Task<DeliveryOperationResult> AssignAsync(int orderId, string agentId, string changedByUserId, string? correlationId = null)
        {
            var order = await _db.Orders.FindAsync(orderId);
            if (order == null)
            {
                return DeliveryOperationResult.Error("Order not found.");
            }

            if (order.Status != OrderStatus.Processing && order.Status != OrderStatus.PickedUp)
            {
                return DeliveryOperationResult.Error("Order must be Processing or PickedUp to assign delivery.");
            }

            var existing = await _db.DeliveryAssignments.FirstOrDefaultAsync(d => d.OrderId == orderId);
            if (existing != null)
            {
                return DeliveryOperationResult.Error("Order already has a delivery assignment. Use reassign instead.");
            }

            var assignment = new DeliveryAssignment
            {
                OrderId = orderId,
                DeliveryAgentId = agentId,
                Status = DeliveryStatus.Assigned,
                AssignedAt = DateTime.UtcNow
            };

            _db.DeliveryAssignments.Add(assignment);
            await _db.SaveChangesAsync();

            // Create initial history entry (after assignment is saved so we have the ID)
            var history = new DeliveryAssignmentHistory
            {
                AssignmentId = assignment.Id,
                OrderId = orderId,
                FromAgentId = null,
                ToAgentId = agentId,
                FromStatus = null,
                ToStatus = DeliveryStatus.Assigned,
                ChangeType = "Assignment",
                ChangedByUserId = changedByUserId,
                CorrelationId = correlationId
            };
            _db.DeliveryAssignmentHistories.Add(history);
            await _db.SaveChangesAsync();

            var evt = new DeliveryLifecycleEvent
            {
                EventType = "delivery.assigned",
                OrderId = orderId,
                AssignmentId = assignment.Id,
                OldStatus = null,
                NewStatus = DeliveryStatus.Assigned,
                AgentId = agentId,
                ChangedByUserId = changedByUserId,
                CorrelationId = correlationId
            };

            _logger.LogInformation(
                "Delivery assigned: OrderId={OrderId}, AssignmentId={AssignmentId}, AgentId={AgentId}, By={ChangedBy}, CorrelationId={CorrelationId}",
                orderId, assignment.Id, agentId, changedByUserId, correlationId);

            await _eventPublisher.PublishAsync(evt);

            return DeliveryOperationResult.Ok(assignment, evt);
        }

        public async Task<DeliveryOperationResult> ReassignAsync(int orderId, string newAgentId, string changedByUserId, string? reason = null, string? correlationId = null)
        {
            var assignment = await _db.DeliveryAssignments
                .Include(a => a.Order)
                .FirstOrDefaultAsync(a => a.OrderId == orderId);

            if (assignment == null)
            {
                return DeliveryOperationResult.Error("No existing assignment found for this order.");
            }

            if (assignment.Status == DeliveryStatus.Delivered)
            {
                return DeliveryOperationResult.Error("Cannot reassign a delivered order.");
            }

            var oldAgentId = assignment.DeliveryAgentId;
            var oldStatus = assignment.Status;

            // Update assignment
            assignment.DeliveryAgentId = newAgentId;
            assignment.Status = DeliveryStatus.Assigned;
            assignment.AssignedAt = DateTime.UtcNow;
            assignment.AcceptedAt = null;
            assignment.PickedUpAt = null;

            // Record history
            var history = new DeliveryAssignmentHistory
            {
                AssignmentId = assignment.Id,
                OrderId = orderId,
                FromAgentId = oldAgentId,
                ToAgentId = newAgentId,
                FromStatus = oldStatus,
                ToStatus = DeliveryStatus.Assigned,
                ChangeType = "Reassignment",
                Reason = reason,
                ChangedByUserId = changedByUserId,
                CorrelationId = correlationId
            };
            _db.DeliveryAssignmentHistories.Add(history);

            await _db.SaveChangesAsync();

            var evt = new DeliveryLifecycleEvent
            {
                EventType = "delivery.reassigned",
                OrderId = orderId,
                AssignmentId = assignment.Id,
                OldStatus = oldStatus,
                NewStatus = DeliveryStatus.Assigned,
                AgentId = newAgentId,
                ChangedByUserId = changedByUserId,
                CorrelationId = correlationId,
                Metadata = new Dictionary<string, object>
                {
                    ["previousAgentId"] = oldAgentId,
                    ["reason"] = reason ?? ""
                }
            };

            _logger.LogInformation(
                "Delivery reassigned: OrderId={OrderId}, AssignmentId={AssignmentId}, FromAgent={FromAgent}, ToAgent={ToAgent}, By={ChangedBy}, Reason={Reason}",
                orderId, assignment.Id, oldAgentId, newAgentId, changedByUserId, reason);

            await _eventPublisher.PublishAsync(evt);

            return DeliveryOperationResult.Ok(assignment, evt);
        }

        public async Task<DeliveryOperationResult> AcceptAsync(int assignmentId, string agentId, string? correlationId = null)
        {
            var assignment = await _db.DeliveryAssignments
                .Include(a => a.Order)
                .FirstOrDefaultAsync(a => a.Id == assignmentId);

            if (assignment == null)
            {
                return DeliveryOperationResult.Error("Assignment not found.");
            }

            if (assignment.DeliveryAgentId != agentId)
            {
                return DeliveryOperationResult.Error("Only the assigned agent can accept this delivery.");
            }

            // Check if V2 lifecycle is enabled for acceptance flow
            if (!_featureFlags.IsEnabled(FeatureFlags.DeliveryLifecycleV2))
            {
                return DeliveryOperationResult.Error("Acceptance flow is not enabled.");
            }

            if (!IsValidTransition(assignment.Status, DeliveryStatus.Accepted))
            {
                return DeliveryOperationResult.Error($"Invalid status transition from {assignment.Status} to Accepted.");
            }

            var oldStatus = assignment.Status;
            assignment.Status = DeliveryStatus.Accepted;
            assignment.AcceptedAt = DateTime.UtcNow;

            RecordStatusChange(assignment, oldStatus, DeliveryStatus.Accepted, agentId, correlationId);

            await _db.SaveChangesAsync();

            var evt = new DeliveryLifecycleEvent
            {
                EventType = "delivery.accepted",
                OrderId = assignment.OrderId,
                AssignmentId = assignmentId,
                OldStatus = oldStatus,
                NewStatus = DeliveryStatus.Accepted,
                AgentId = agentId,
                ChangedByUserId = agentId,
                CorrelationId = correlationId
            };

            _logger.LogInformation(
                "Delivery accepted: OrderId={OrderId}, AssignmentId={AssignmentId}, AgentId={AgentId}",
                assignment.OrderId, assignmentId, agentId);

            await _eventPublisher.PublishAsync(evt);

            return DeliveryOperationResult.Ok(assignment, evt);
        }

        public async Task<DeliveryOperationResult> PickupAsync(int assignmentId, string agentId, string? correlationId = null)
        {
            var assignment = await _db.DeliveryAssignments
                .Include(a => a.Order)
                .FirstOrDefaultAsync(a => a.Id == assignmentId);

            if (assignment == null)
            {
                return DeliveryOperationResult.Error("Assignment not found.");
            }

            if (assignment.DeliveryAgentId != agentId)
            {
                return DeliveryOperationResult.Error("Only the assigned agent can pick up this delivery.");
            }

            if (!IsValidTransition(assignment.Status, DeliveryStatus.PickedUp))
            {
                return DeliveryOperationResult.Error($"Invalid status transition from {assignment.Status} to PickedUp.");
            }

            var oldStatus = assignment.Status;
            assignment.Status = DeliveryStatus.PickedUp;
            assignment.PickedUpAt = DateTime.UtcNow;

            // Update order status to PickedUp (this is the coupling point)
            assignment.Order.Status = OrderStatus.PickedUp;
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = assignment.OrderId,
                Status = OrderStatus.PickedUp,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = agentId
            });

            RecordStatusChange(assignment, oldStatus, DeliveryStatus.PickedUp, agentId, correlationId);

            await _db.SaveChangesAsync();

            var evt = new DeliveryLifecycleEvent
            {
                EventType = "delivery.picked_up",
                OrderId = assignment.OrderId,
                AssignmentId = assignmentId,
                OldStatus = oldStatus,
                NewStatus = DeliveryStatus.PickedUp,
                AgentId = agentId,
                ChangedByUserId = agentId,
                CorrelationId = correlationId
            };

            _logger.LogInformation(
                "Delivery picked up: OrderId={OrderId}, AssignmentId={AssignmentId}, AgentId={AgentId}, OrderStatus updated to PickedUp",
                assignment.OrderId, assignmentId, agentId);

            await _eventPublisher.PublishAsync(evt);

            return DeliveryOperationResult.Ok(assignment, evt);
        }

        public async Task<DeliveryOperationResult> DeliverAsync(int assignmentId, string agentId, string? deliveryProof = null, string? correlationId = null)
        {
            var assignment = await _db.DeliveryAssignments
                .Include(a => a.Order)
                .FirstOrDefaultAsync(a => a.Id == assignmentId);

            if (assignment == null)
            {
                return DeliveryOperationResult.Error("Assignment not found.");
            }

            if (assignment.DeliveryAgentId != agentId)
            {
                return DeliveryOperationResult.Error("Only the assigned agent can deliver this order.");
            }

            if (!IsValidTransition(assignment.Status, DeliveryStatus.Delivered))
            {
                return DeliveryOperationResult.Error($"Invalid status transition from {assignment.Status} to Delivered.");
            }

            var oldStatus = assignment.Status;
            assignment.Status = DeliveryStatus.Delivered;
            assignment.DeliveredAt = DateTime.UtcNow;
            assignment.DeliveryProof = deliveryProof;

            // Update order status to Delivered
            assignment.Order.Status = OrderStatus.Delivered;
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = assignment.OrderId,
                Status = OrderStatus.Delivered,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = agentId
            });

            RecordStatusChange(assignment, oldStatus, DeliveryStatus.Delivered, agentId, correlationId);

            await _db.SaveChangesAsync();

            var evt = new DeliveryLifecycleEvent
            {
                EventType = "delivery.delivered",
                OrderId = assignment.OrderId,
                AssignmentId = assignmentId,
                OldStatus = oldStatus,
                NewStatus = DeliveryStatus.Delivered,
                AgentId = agentId,
                ChangedByUserId = agentId,
                CorrelationId = correlationId,
                Metadata = new Dictionary<string, object>
                {
                    ["hasProof"] = !string.IsNullOrEmpty(deliveryProof)
                }
            };

            _logger.LogInformation(
                "Delivery completed: OrderId={OrderId}, AssignmentId={AssignmentId}, AgentId={AgentId}, OrderStatus updated to Delivered",
                assignment.OrderId, assignmentId, agentId);

            await _eventPublisher.PublishAsync(evt);

            return DeliveryOperationResult.Ok(assignment, evt);
        }

        public async Task<DeliveryOperationResult> FailAsync(int assignmentId, string agentId, DeliveryFailureReason reason, string? notes = null, string? correlationId = null)
        {
            var assignment = await _db.DeliveryAssignments
                .Include(a => a.Order)
                .FirstOrDefaultAsync(a => a.Id == assignmentId);

            if (assignment == null)
            {
                return DeliveryOperationResult.Error("Assignment not found.");
            }

            if (assignment.DeliveryAgentId != agentId)
            {
                return DeliveryOperationResult.Error("Only the assigned agent can report delivery failure.");
            }

            if (!IsValidTransition(assignment.Status, DeliveryStatus.Failed))
            {
                return DeliveryOperationResult.Error($"Invalid status transition from {assignment.Status} to Failed.");
            }

            var oldStatus = assignment.Status;
            assignment.Status = DeliveryStatus.Failed;
            assignment.FailedAt = DateTime.UtcNow;
            assignment.FailureReason = reason;
            assignment.FailureNotes = notes;

            // Keep order in Processing status for re-dispatch
            // Don't change order status on failure

            var history = new DeliveryAssignmentHistory
            {
                AssignmentId = assignment.Id,
                OrderId = assignment.OrderId,
                FromStatus = oldStatus,
                ToStatus = DeliveryStatus.Failed,
                ChangeType = "StatusChange",
                FailureReason = reason,
                Reason = notes,
                ChangedByUserId = agentId,
                CorrelationId = correlationId
            };
            _db.DeliveryAssignmentHistories.Add(history);

            await _db.SaveChangesAsync();

            var evt = new DeliveryLifecycleEvent
            {
                EventType = "delivery.failed",
                OrderId = assignment.OrderId,
                AssignmentId = assignmentId,
                OldStatus = oldStatus,
                NewStatus = DeliveryStatus.Failed,
                AgentId = agentId,
                ChangedByUserId = agentId,
                CorrelationId = correlationId,
                Metadata = new Dictionary<string, object>
                {
                    ["failureReason"] = reason.ToString(),
                    ["notes"] = notes ?? ""
                }
            };

            _logger.LogWarning(
                "Delivery failed: OrderId={OrderId}, AssignmentId={AssignmentId}, AgentId={AgentId}, Reason={Reason}, Notes={Notes}",
                assignment.OrderId, assignmentId, agentId, reason, notes);

            await _eventPublisher.PublishAsync(evt);

            return DeliveryOperationResult.Ok(assignment, evt);
        }

        public async Task<DeliveryAssignment?> GetAssignmentAsync(int assignmentId)
        {
            return await _db.DeliveryAssignments
                .Include(a => a.Order)
                .Include(a => a.DeliveryAgent)
                .FirstOrDefaultAsync(a => a.Id == assignmentId);
        }

        public async Task<DeliveryAssignment?> GetAssignmentByOrderAsync(int orderId)
        {
            return await _db.DeliveryAssignments
                .Include(a => a.Order)
                .Include(a => a.DeliveryAgent)
                .FirstOrDefaultAsync(a => a.OrderId == orderId);
        }

        private bool IsValidTransition(DeliveryStatus current, DeliveryStatus next)
        {
            // Core hybrid flow transitions (always allowed)
            var coreValid = (current, next) switch
            {
                // Claim/Assign → Pickup → Deliver flow
                (DeliveryStatus.Assigned, DeliveryStatus.InTransit) => true,
                (DeliveryStatus.Assigned, DeliveryStatus.PickedUp) => true,
                (DeliveryStatus.InTransit, DeliveryStatus.PickedUp) => true,
                (DeliveryStatus.PickedUp, DeliveryStatus.Delivered) => true,
                // Failure from any active state (hybrid flow supports this)
                (DeliveryStatus.Assigned, DeliveryStatus.Failed) => true,
                (DeliveryStatus.InTransit, DeliveryStatus.Failed) => true,
                (DeliveryStatus.PickedUp, DeliveryStatus.Failed) => true,
                _ => false
            };

            if (coreValid) return true;

            // V2 transitions (acceptance flow - only if feature flag is enabled)
            if (_featureFlags.IsEnabled(FeatureFlags.DeliveryLifecycleV2))
            {
                return (current, next) switch
                {
                    (DeliveryStatus.Assigned, DeliveryStatus.Accepted) => true,
                    (DeliveryStatus.Accepted, DeliveryStatus.PickedUp) => true,
                    (DeliveryStatus.Accepted, DeliveryStatus.InTransit) => true,
                    (DeliveryStatus.InTransit, DeliveryStatus.Delivered) => true,
                    (DeliveryStatus.Accepted, DeliveryStatus.Failed) => true,
                    _ => false
                };
            }

            return false;
        }

        private void RecordStatusChange(DeliveryAssignment assignment, DeliveryStatus oldStatus, DeliveryStatus newStatus, string userId, string? correlationId)
        {
            var history = new DeliveryAssignmentHistory
            {
                AssignmentId = assignment.Id,
                OrderId = assignment.OrderId,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangeType = "StatusChange",
                ChangedByUserId = userId,
                CorrelationId = correlationId
            };
            _db.DeliveryAssignmentHistories.Add(history);
        }
    }
}
