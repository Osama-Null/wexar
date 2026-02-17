using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.DTOs.Mappers;
using OvensHug.Models;
using Microsoft.EntityFrameworkCore;
using OvensHug.DTOs.Shared;
using OvensHug.Services;
using System.Text.Json;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Handles assignment of delivery agents to orders and allows delivery agents
    /// to update the status of their assigned deliveries.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class DeliveriesController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IDeliveryLifecycleService _deliveryService;
        private readonly ISecurityAuditService _securityAudit;

        public DeliveriesController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            IDeliveryLifecycleService deliveryService,
            ISecurityAuditService securityAudit)
        {
            _db = db;
            _userManager = userManager;
            _deliveryService = deliveryService;
            _securityAudit = securityAudit;
        }

        /// <summary>
        /// Get available orders that can be claimed by delivery agents.
        /// Returns orders that are in Processing status with no assignment or an Unassigned assignment.
        /// Requires the CanDeliverAssignedOrders permission.
        /// </summary>
        [HttpGet("available")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<ActionResult<IEnumerable<OrderDTO>>> GetAvailableOrders()
        {
            // Get orders that are Processing and either have no assignment or Unassigned status
            var ordersWithoutAssignment = await _db.Orders
                .Where(o => o.Status == OrderStatus.Processing)
                .Where(o => !_db.DeliveryAssignments.Any(a => a.OrderId == o.Id))
                .Include(o => o.ShippingAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.SelectedOptions)
                .ToListAsync();

            var ordersWithUnassigned = await _db.Orders
                .Where(o => o.Status == OrderStatus.Processing)
                .Where(o => _db.DeliveryAssignments.Any(a => a.OrderId == o.Id && a.Status == DeliveryStatus.Unassigned))
                .Include(o => o.ShippingAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.SelectedOptions)
                .ToListAsync();

            var allAvailable = ordersWithoutAssignment.Union(ordersWithUnassigned).ToList();
            var orderIds = allAvailable.Select(o => o.Id).ToList();

            var histories = await _db.OrderStatusHistories
                .Where(h => orderIds.Contains(h.OrderId))
                .OrderBy(h => h.ChangedAt)
                .ToListAsync();
            var historyLookup = histories.GroupBy(h => h.OrderId)
                                         .ToDictionary(g => g.Key, g => g.ToList());

            var dtoList = allAvailable.Select(order => new OrderDTO
            {
                Id = order.Id,
                CustomerId = order.CustomerId,
                OrderDate = order.OrderDate,
                Subtotal = order.Subtotal,
                DeliveryFee = order.DeliveryFee,
                TotalAmount = order.TotalAmount,
                Status = order.Status,
                ShippingAddress = order.ShippingAddress != null ? new ShippingAddressDTO
                {
                    Governorate = order.ShippingAddress.Governorate,
                    Area = order.ShippingAddress.Area,
                    Block = order.ShippingAddress.Block,
                    Street = order.ShippingAddress.Street,
                    HouseNumber = order.ShippingAddress.HouseNumber,
                    AdditionalDetails = order.ShippingAddress.AdditionalDetails
                } : null,
                OrderItems = order.OrderItems.Select(oi => new OrderItemDTO
                {
                    ProductId = oi.ProductId,
                    Quantity = oi.Quantity,
                    SelectedOptionIds = oi.SelectedOptions.Select(so => so.OptionId).ToList(),
                    Price = oi.Price
                }).ToList(),
                PaymentMethod = order.PaymentMethod,
                IsPaid = order.IsPaid,
                Note = order.Note,
                ContactName = order.ContactName,
                ContactEmail = order.ContactEmail,
                ContactPhone = order.ContactPhone,
                RequestedDeliveryDate = order.RequestedDeliveryDate,
                StatusHistory = historyLookup.TryGetValue(order.Id, out var list)
                    ? list.Select(h => new OrderStatusHistoryDTO { Status = h.Status, ChangedAt = h.ChangedAt }).ToList()
                    : new List<OrderStatusHistoryDTO>()
            }).ToList();

            return Ok(dtoList);
        }

        /// <summary>
        /// Self-claim an available order for delivery.
        /// The order must be in Processing status with no current assignment.
        /// Requires the CanDeliverAssignedOrders permission.
        /// </summary>
        [HttpPost("claim")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<ActionResult<DeliveryAssignmentDTO>> ClaimOrder([FromBody] ClaimOrderRequestDTO model)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            // Verify the current user is a delivery agent
            var agent = await _userManager.FindByIdAsync(userId);
            if (agent == null || !await _userManager.IsInRoleAsync(agent, "DeliveryAgent"))
            {
                return Forbid();
            }

            var correlationId = HttpContext.TraceIdentifier;

            var result = await _deliveryService.AssignAsync(
                model.OrderId,
                userId,
                userId,
                correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage!.Contains("not found"))
                    return NotFound(new { Message = result.ErrorMessage });
                if (result.ErrorMessage.Contains("already has"))
                    return Conflict(new { Message = result.ErrorMessage });
                if (result.ErrorMessage.Contains("must be Processing"))
                    return BadRequest(new { Message = result.ErrorMessage });
                return BadRequest(new { Message = result.ErrorMessage });
            }

            var assignment = await _db.DeliveryAssignments
                .Include(a => a.DeliveryAgent)
                .FirstAsync(a => a.Id == result.Assignment!.Id);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userId,
                Action = "DeliveryClaimed",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = model.OrderId, AssignmentId = assignment.Id })
            });

            return CreatedAtAction(nameof(ClaimOrder), new { }, assignment.ToDTO());
        }

        /// <summary>
        /// Get the list of orders assigned to the currently logged in delivery agent.
        /// Returns basic order details along with delivery assignment status.
        /// Requires the CanDeliverAssignedOrders permission.
        /// </summary>
        [HttpGet("my-assignments")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<ActionResult<IEnumerable<OrderDTO>>> GetMyAssignments()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var assignments = await _db.DeliveryAssignments
                .Where(a => a.DeliveryAgentId == userId)
                .Include(a => a.DeliveryAgent)
                .ToListAsync();
            if (assignments.Count == 0)
            {
                return Ok(new List<OrderDTO>());
            }
            var orderIds = assignments.Select(a => a.OrderId).ToList();
            var assignmentLookup = assignments.ToDictionary(a => a.OrderId, a => a);

            var orders = await _db.Orders
                .Where(o => orderIds.Contains(o.Id))
                .Include(o => o.ShippingAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.SelectedOptions)
                .ToListAsync();

            var histories = await _db.OrderStatusHistories
                .Where(h => orderIds.Contains(h.OrderId))
                .OrderBy(h => h.ChangedAt)
                .ToListAsync();
            var historyLookup = histories.GroupBy(h => h.OrderId)
                                         .ToDictionary(g => g.Key, g => g.ToList());

            var dtoList = new List<OrderDTO>();
            foreach (var order in orders)
            {
                var dto = new OrderDTO
                {
                    Id = order.Id,
                    CustomerId = order.CustomerId,
                    OrderDate = order.OrderDate,
                    Subtotal = order.Subtotal,
                    DeliveryFee = order.DeliveryFee,
                    TotalAmount = order.TotalAmount,
                    Status = order.Status,
                    ShippingAddress = new ShippingAddressDTO
                    {
                        Governorate = order.ShippingAddress.Governorate,
                        Area = order.ShippingAddress.Area,
                        Block = order.ShippingAddress.Block,
                        Street = order.ShippingAddress.Street,
                        HouseNumber = order.ShippingAddress.HouseNumber,
                        AdditionalDetails = order.ShippingAddress.AdditionalDetails
                    },
                    OrderItems = order.OrderItems.Select(oi => new OrderItemDTO
                    {
                        ProductId = oi.ProductId,
                        Quantity = oi.Quantity,
                        SelectedOptionIds = oi.SelectedOptions.Select(so => so.OptionId).ToList(),
                        Price = oi.Price
                    }).ToList(),
                    PaymentMethod = order.PaymentMethod,
                    IsPaid = order.IsPaid,
                    Note = order.Note,
                    ContactName = order.ContactName,
                    ContactEmail = order.ContactEmail,
                    ContactPhone = order.ContactPhone,
                    RequestedDeliveryDate = order.RequestedDeliveryDate,
                    StatusHistory = historyLookup.TryGetValue(order.Id, out var list)
                        ? list.Select(h => new OrderStatusHistoryDTO { Status = h.Status, ChangedAt = h.ChangedAt }).ToList()
                        : new List<OrderStatusHistoryDTO>()
                };

                if (assignmentLookup.TryGetValue(order.Id, out var assignment))
                {
                    dto.DeliveryAssignment = assignment.ToDTO();
                }

                dtoList.Add(dto);
            }

            return Ok(dtoList);
        }

        /// <summary>
        /// Assign a delivery agent to an order. Only users with order management
        /// permissions can perform this action. The assigned user must have
        /// the DeliveryAgent role.
        /// </summary>
        [HttpPost("assign")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<ActionResult<DeliveryAssignmentDTO>> AssignDelivery([FromBody] AssignDeliveryRequestDTO model)
        {
            var agent = await _userManager.FindByIdAsync(model.DeliveryAgentId);
            if (agent == null || !await _userManager.IsInRoleAsync(agent, "DeliveryAgent"))
            {
                return BadRequest(new { Message = "Invalid delivery agent." });
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "system";
            var correlationId = HttpContext.TraceIdentifier;

            var result = await _deliveryService.AssignAsync(
                model.OrderId,
                model.DeliveryAgentId,
                userId,
                correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage!.Contains("not found"))
                    return NotFound(new { Message = result.ErrorMessage });
                if (result.ErrorMessage.Contains("already has"))
                    return Conflict(new { Message = result.ErrorMessage });
                return BadRequest(new { Message = result.ErrorMessage });
            }

            var assignment = await _db.DeliveryAssignments
                .Include(a => a.DeliveryAgent)
                .FirstAsync(a => a.Id == result.Assignment!.Id);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userId,
                Action = "DeliveryAssigned",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = model.OrderId, DeliveryAgentId = model.DeliveryAgentId, AssignmentId = assignment.Id })
            });

            return CreatedAtAction(nameof(AssignDelivery), new { }, assignment.ToDTO());
        }

        /// <summary>
        /// Update the status of a delivery assignment. Only the assigned delivery
        /// agent may modify the status. This uses the legacy flow for backwards
        /// compatibility.
        /// </summary>
        [HttpPatch("{orderId}/status")]
        [Authorize(Policy = "CanDeliverAssignedOrders")]
        public async Task<IActionResult> UpdateDeliveryStatus(int orderId, [FromBody] DeliveryStatus status)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var assignment = await _deliveryService.GetAssignmentByOrderAsync(orderId);
            if (assignment == null)
            {
                return NotFound();
            }

            if (assignment.DeliveryAgentId != userId)
            {
                return Forbid();
            }

            var correlationId = HttpContext.TraceIdentifier;
            DeliveryOperationResult result;

            switch (status)
            {
                case DeliveryStatus.PickedUp:
                    result = await _deliveryService.PickupAsync(assignment.Id, userId, correlationId);
                    break;
                case DeliveryStatus.Delivered:
                    result = await _deliveryService.DeliverAsync(assignment.Id, userId, null, correlationId);
                    break;
                case DeliveryStatus.Accepted:
                    result = await _deliveryService.AcceptAsync(assignment.Id, userId, correlationId);
                    break;
                default:
                    return BadRequest(new { Message = $"Status {status} cannot be set via this endpoint." });
            }

            if (!result.Success)
            {
                return BadRequest(new { Message = result.ErrorMessage });
            }

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userId,
                Action = "DeliveryStatusUpdated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = orderId, NewStatus = status.ToString() })
            });

            return NoContent();
        }

        /// <summary>
        /// Reassign an order to a different delivery agent.
        /// </summary>
        [HttpPost("{orderId}/reassign")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<ActionResult<DeliveryAssignmentDTO>> ReassignDelivery(int orderId, [FromBody] ReassignDeliveryRequestDTO model)
        {
            var agent = await _userManager.FindByIdAsync(model.NewDeliveryAgentId);
            if (agent == null || !await _userManager.IsInRoleAsync(agent, "DeliveryAgent"))
            {
                return BadRequest(new { Message = "Invalid delivery agent." });
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "system";
            var correlationId = HttpContext.TraceIdentifier;

            var result = await _deliveryService.ReassignAsync(
                orderId,
                model.NewDeliveryAgentId,
                userId,
                model.Reason,
                correlationId);

            if (!result.Success)
            {
                if (result.ErrorMessage!.Contains("not found"))
                    return NotFound(new { Message = result.ErrorMessage });
                return BadRequest(new { Message = result.ErrorMessage });
            }

            var assignment = await _db.DeliveryAssignments
                .Include(a => a.DeliveryAgent)
                .FirstAsync(a => a.Id == result.Assignment!.Id);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userId,
                Action = "DeliveryReassigned",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = orderId, NewDeliveryAgentId = model.NewDeliveryAgentId, Reason = model.Reason })
            });

            return Ok(assignment.ToDTO());
        }
    }
}
