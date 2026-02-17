using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OvensHug.Models;
using OvensHug.Services;
using System.Security.Claims;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Handles delivery assignment lifecycle operations.
    /// Provides granular endpoints for each step of the delivery process.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class AssignmentsController : ControllerBase
    {
        private readonly IDeliveryLifecycleService _deliveryService;
        private readonly IFeatureFlagService _featureFlags;
        private readonly ILogger<AssignmentsController> _logger;

        public AssignmentsController(
            IDeliveryLifecycleService deliveryService,
            IFeatureFlagService featureFlags,
            ILogger<AssignmentsController> logger)
        {
            _deliveryService = deliveryService;
            _featureFlags = featureFlags;
            _logger = logger;
        }

        /// <summary>
        /// Get a specific delivery assignment.
        /// </summary>
        [HttpGet("{id:int}")]
        [Authorize]
        public async Task<IActionResult> GetAssignment(int id)
        {
            var assignment = await _deliveryService.GetAssignmentAsync(id);
            if (assignment == null)
            {
                return NotFound();
            }

            // Check if user is the assigned agent or has order management permission
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var isAssignedAgent = assignment.DeliveryAgentId == userId;
            var canManageOrders = User.HasClaim("Permission", "CanManageOrders") || 
                                  User.HasClaim("Permission", "CanManageAll");

            if (!isAssignedAgent && !canManageOrders)
            {
                return Forbid();
            }

            return Ok(MapToDto(assignment));
        }

        /// <summary>
        /// Create a new delivery assignment for an order.
        /// Requires CanManageOrders permission.
        /// </summary>
        [HttpPost]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<IActionResult> CreateAssignment([FromBody] CreateAssignmentRequest request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "system";
            var correlationId = GetCorrelationId();

            var result = await _deliveryService.AssignAsync(
                request.OrderId, 
                request.DeliveryAgentId, 
                userId, 
                correlationId);

            if (!result.Success)
            {
                return BadRequest(new { Message = result.ErrorMessage });
            }

            _logger.LogInformation(
                "Assignment created via API: OrderId={OrderId}, AssignmentId={AssignmentId}, CorrelationId={CorrelationId}",
                request.OrderId, result.Assignment!.Id, correlationId);

            return CreatedAtAction(
                nameof(GetAssignment), 
                new { id = result.Assignment!.Id }, 
                MapToDto(result.Assignment));
        }

        /// <summary>
        /// Reassign an order to a different delivery agent.
        /// Requires CanManageOrders permission.
        /// </summary>
        [HttpPost("{id:int}/reassign")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<IActionResult> Reassign(int id, [FromBody] ReassignRequest request)
        {
            var assignment = await _deliveryService.GetAssignmentAsync(id);
            if (assignment == null)
            {
                return NotFound();
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "system";
            var correlationId = GetCorrelationId();

            var result = await _deliveryService.ReassignAsync(
                assignment.OrderId,
                request.NewAgentId,
                userId,
                request.Reason,
                correlationId);

            if (!result.Success)
            {
                return BadRequest(new { Message = result.ErrorMessage });
            }

            return Ok(MapToDto(result.Assignment!));
        }

        /// <summary>
        /// Agent accepts the delivery assignment.
        /// Only available when DeliveryLifecycleV2 feature flag is enabled.
        /// </summary>
        [HttpPost("{id:int}/accept")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<IActionResult> Accept(int id)
        {
            if (!_featureFlags.IsEnabled(FeatureFlags.DeliveryLifecycleV2))
            {
                return StatusCode(501, new { Message = "Acceptance flow is not enabled." });
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var correlationId = GetCorrelationId();
            var result = await _deliveryService.AcceptAsync(id, userId, correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage?.Contains("not found") == true)
                    return NotFound(new { Message = result.ErrorMessage });
                if (result.ErrorMessage?.Contains("Only the assigned") == true)
                    return Forbid();
                return BadRequest(new { Message = result.ErrorMessage });
            }

            return Ok(MapToDto(result.Assignment!));
        }

        /// <summary>
        /// Agent confirms physical pickup of the order.
        /// This updates both delivery status and order status.
        /// </summary>
        [HttpPost("{id:int}/pickup")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<IActionResult> Pickup(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var correlationId = GetCorrelationId();
            var result = await _deliveryService.PickupAsync(id, userId, correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage?.Contains("not found") == true)
                    return NotFound(new { Message = result.ErrorMessage });
                if (result.ErrorMessage?.Contains("Only the assigned") == true)
                    return Forbid();
                return BadRequest(new { Message = result.ErrorMessage });
            }

            return Ok(MapToDto(result.Assignment!));
        }

        /// <summary>
        /// Agent confirms delivery to customer.
        /// This updates both delivery status and order status.
        /// </summary>
        [HttpPost("{id:int}/deliver")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<IActionResult> Deliver(int id, [FromBody] DeliverRequest? request = null)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var correlationId = GetCorrelationId();
            var result = await _deliveryService.DeliverAsync(
                id, 
                userId, 
                request?.DeliveryProof, 
                correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage?.Contains("not found") == true)
                    return NotFound(new { Message = result.ErrorMessage });
                if (result.ErrorMessage?.Contains("Only the assigned") == true)
                    return Forbid();
                return BadRequest(new { Message = result.ErrorMessage });
            }

            return Ok(MapToDto(result.Assignment!));
        }

        /// <summary>
        /// Agent reports delivery failure.
        /// </summary>
        [HttpPost("{id:int}/fail")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<IActionResult> Fail(int id, [FromBody] FailRequest request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var correlationId = GetCorrelationId();
            var result = await _deliveryService.FailAsync(
                id, 
                userId, 
                request.Reason, 
                request.Notes, 
                correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage?.Contains("not found") == true)
                    return NotFound(new { Message = result.ErrorMessage });
                if (result.ErrorMessage?.Contains("Only the assigned") == true)
                    return Forbid();
                return BadRequest(new { Message = result.ErrorMessage });
            }

            return Ok(MapToDto(result.Assignment!));
        }

        private string? GetCorrelationId()
        {
            return HttpContext.Items.TryGetValue("CorrelationId", out var correlationId) 
                ? correlationId?.ToString() 
                : null;
        }

        private static AssignmentDto MapToDto(DeliveryAssignment assignment)
        {
            return new AssignmentDto
            {
                Id = assignment.Id,
                OrderId = assignment.OrderId,
                DeliveryAgentId = assignment.DeliveryAgentId,
                DeliveryAgentName = assignment.DeliveryAgent != null 
                    ? $"{assignment.DeliveryAgent.FirstName} {assignment.DeliveryAgent.LastName}" 
                    : null,
                Status = assignment.Status,
                StatusLabel = GetStatusLabel(assignment.Status),
                AssignedAt = assignment.AssignedAt,
                AcceptedAt = assignment.AcceptedAt,
                PickedUpAt = assignment.PickedUpAt,
                DeliveredAt = assignment.DeliveredAt,
                FailedAt = assignment.FailedAt,
                FailureReason = assignment.FailureReason,
                FailureNotes = assignment.FailureNotes,
                HasDeliveryProof = !string.IsNullOrEmpty(assignment.DeliveryProof)
            };
        }

        /// <summary>
        /// Maps internal delivery status to customer-facing label.
        /// </summary>
        private static string GetStatusLabel(DeliveryStatus status)
        {
            return status switch
            {
                DeliveryStatus.Unassigned => "Awaiting Dispatch",
                DeliveryStatus.Assigned => "Assigned to Delivery Agent",
                DeliveryStatus.Accepted => "Delivery Agent Accepted",
                DeliveryStatus.InTransit => "Out for Delivery",
                DeliveryStatus.PickedUp => "Out for Delivery",
                DeliveryStatus.Delivered => "Delivered",
                DeliveryStatus.Failed => "Delivery Attempted",
                _ => "Unknown"
            };
        }
    }

    #region Request/Response DTOs

    public class CreateAssignmentRequest
    {
        public int OrderId { get; set; }
        public string DeliveryAgentId { get; set; } = null!;
    }

    public class ReassignRequest
    {
        public string NewAgentId { get; set; } = null!;
        public string? Reason { get; set; }
    }

    public class DeliverRequest
    {
        public string? DeliveryProof { get; set; }
    }

    public class FailRequest
    {
        public DeliveryFailureReason Reason { get; set; }
        public string? Notes { get; set; }
    }

    public class AssignmentDto
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string DeliveryAgentId { get; set; } = null!;
        public string? DeliveryAgentName { get; set; }
        public DeliveryStatus Status { get; set; }
        public string StatusLabel { get; set; } = null!;
        public DateTime AssignedAt { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public DateTime? PickedUpAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? FailedAt { get; set; }
        public DeliveryFailureReason? FailureReason { get; set; }
        public string? FailureNotes { get; set; }
        public bool HasDeliveryProof { get; set; }
    }

    #endregion
}
