using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using OvensHug.Services;
using System.Security.Claims;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Admin endpoints for managing payment configuration and refunds.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/admin")]
    public class AdminPaymentController : ControllerBase
    {
        private readonly IPaymentConfigService _paymentConfigService;
        private readonly ILogger<AdminPaymentController> _logger;
        private readonly ApplicationDbContext _db;
        private readonly IUpaymentsService _upaymentsService;
        private readonly IAuthorizationService _authorizationService;

        public AdminPaymentController(
            IPaymentConfigService paymentConfigService,
            ILogger<AdminPaymentController> logger,
            ApplicationDbContext db,
            IUpaymentsService upaymentsService,
            IAuthorizationService authorizationService)
        {
            _paymentConfigService = paymentConfigService;
            _logger = logger;
            _db = db;
            _upaymentsService = upaymentsService;
            _authorizationService = authorizationService;
        }

        /// <summary>
        /// Get the current payment configuration.
        /// </summary>
        [Authorize(Policy = "CanManageAll")]
        [HttpGet("payment-config")]
        public async Task<ActionResult<PaymentConfigDTO>> GetConfig()
        {
            var config = await _paymentConfigService.GetConfigAsync();
            return Ok(new PaymentConfigDTO
            {
                OnlinePaymentEnabled = config.OnlinePaymentEnabled,
                DisabledMessage = config.DisabledMessage,
                UpdatedAt = config.UpdatedAt
            });
        }

        /// <summary>
        /// Update the payment configuration (enable/disable online payments).
        /// </summary>
        [Authorize(Policy = "CanManageAll")]
        [HttpPut("payment-config")]
        public async Task<ActionResult<PaymentConfigDTO>> UpdateConfig([FromBody] PaymentConfigUpdateDTO model)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            var config = await _paymentConfigService.UpdateConfigAsync(
                model.OnlinePaymentEnabled,
                model.DisabledMessage);

            _logger.LogInformation("Payment config updated by admin: OnlinePaymentEnabled={Enabled}",
                model.OnlinePaymentEnabled);

            return Ok(new PaymentConfigDTO
            {
                OnlinePaymentEnabled = config.OnlinePaymentEnabled,
                DisabledMessage = config.DisabledMessage,
                UpdatedAt = config.UpdatedAt
            });
        }

        /// <summary>
        /// Create a refund for an order.
        /// Refund types:
        /// - ProductRefund: refunds order.Subtotal only (excludes delivery fee)
        /// - FullRefund: refunds order.TotalAmount (not allowed if order is Delivered)
        /// - CustomRefund: custom amount (requires CanCustomRefund permission - Owner only)
        /// </summary>
        [Authorize(Policy = "CanManageOrders")]
        [HttpPost("orders/{orderId:int}/refund")]
        public async Task<ActionResult<RefundDTO>> CreateRefund(int orderId, [FromBody] RefundRequestDTO model)
        {
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            var order = await _db.Orders
                .Include(o => o.Payment)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                return NotFound(new { Message = "Order not found." });
            }

            if (!order.IsPaid || order.Payment == null)
            {
                return BadRequest(new { Message = "Order has not been paid." });
            }

            // Check CanCustomRefund permission for CustomRefund type
            if (model.RefundType == RefundType.CustomRefund)
            {
                var authResult = await _authorizationService.AuthorizeAsync(User, null, "CanCustomRefund");
                if (!authResult.Succeeded)
                {
                    return Forbid();
                }
            }

            // FullRefund not allowed for delivered orders (delivery service was provided)
            if (model.RefundType == RefundType.FullRefund && order.Status == OrderStatus.Delivered)
            {
                return BadRequest(new { Message = "Full refund is not allowed for delivered orders. The delivery service was already provided. Use ProductRefund to refund the product cost only." });
            }

            // Calculate existing refunds with allocation tracking
            var existingRefunds = await _db.Refunds
                .Where(r => r.OrderId == orderId && r.Status != RefundStatus.Failed && r.Status != RefundStatus.Cancelled)
                .ToListAsync();

            var refundedSubtotal = existingRefunds.Sum(r => r.SubtotalRefunded);
            var refundedDeliveryFee = existingRefunds.Sum(r => r.DeliveryFeeRefunded);
            var remainingSubtotal = order.Subtotal - refundedSubtotal;
            var remainingDeliveryFee = order.DeliveryFee - refundedDeliveryFee;

            decimal subtotalToRefund;
            decimal deliveryFeeToRefund;

            switch (model.RefundType)
            {
                case RefundType.ProductRefund:
                    subtotalToRefund = remainingSubtotal;
                    deliveryFeeToRefund = 0;
                    if (subtotalToRefund <= 0)
                    {
                        return BadRequest(new { Message = "No remaining subtotal to refund." });
                    }
                    break;

                case RefundType.FullRefund:
                    subtotalToRefund = remainingSubtotal;
                    deliveryFeeToRefund = remainingDeliveryFee;
                    if (subtotalToRefund <= 0 && deliveryFeeToRefund <= 0)
                    {
                        return BadRequest(new { Message = "Order has already been fully refunded." });
                    }
                    break;

                case RefundType.CustomRefund:
                    var customAmount = model.CustomAmount!.Value;
                    // For delivered orders, custom refund cannot include delivery fee
                    if (order.Status == OrderStatus.Delivered)
                    {
                        if (customAmount > remainingSubtotal)
                        {
                            return BadRequest(new { Message = $"Custom refund amount exceeds remaining subtotal. Maximum refundable for delivered orders: {remainingSubtotal:F3} KWD (delivery fee cannot be refunded)." });
                        }
                        subtotalToRefund = customAmount;
                        deliveryFeeToRefund = 0;
                    }
                    else
                    {
                        var maxRefundable = remainingSubtotal + remainingDeliveryFee;
                        if (customAmount > maxRefundable)
                        {
                            return BadRequest(new { Message = $"Custom refund amount exceeds remaining balance. Maximum refundable: {maxRefundable:F3} KWD." });
                        }
                        // Allocate custom amount: prioritize subtotal, then delivery fee
                        if (customAmount <= remainingSubtotal)
                        {
                            subtotalToRefund = customAmount;
                            deliveryFeeToRefund = 0;
                        }
                        else
                        {
                            subtotalToRefund = remainingSubtotal;
                            deliveryFeeToRefund = customAmount - remainingSubtotal;
                        }
                    }
                    break;

                default:
                    return BadRequest(new { Message = "Invalid refund type." });
            }

            var totalAmount = subtotalToRefund + deliveryFeeToRefund;
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var refund = new Refund
            {
                PaymentId = order.Payment.Id,
                OrderId = orderId,
                Amount = totalAmount,
                SubtotalRefunded = subtotalToRefund,
                DeliveryFeeRefunded = deliveryFeeToRefund,
                Currency = "KWD",
                Status = RefundStatus.Processing,
                RefundType = model.RefundType,
                UpOrderId = order.Payment.UpOrderId ?? order.PaymentTrackId,
                Reason = model.Reason,
                InitiatedBy = userId
            };

            _db.Refunds.Add(refund);
            await _db.SaveChangesAsync();

            var customerName = order.Customer?.Name ?? order.ContactName ?? "Customer";
            var customerEmail = order.Customer?.Email ?? order.ContactEmail;
            var customerPhone = order.Customer?.PhoneNumber ?? order.ContactPhone;

            var refundRequest = new RefundRequest
            {
                OrderId = refund.UpOrderId ?? order.Id.ToString(),
                TotalPrice = totalAmount,
                CustomerFirstName = customerName,
                CustomerEmail = customerEmail,
                CustomerMobileNumber = customerPhone,
                Reference = $"Refund-{refund.Id}"
            };

            var result = await _upaymentsService.CreateRefundAsync(refundRequest);

            if (!result.Success)
            {
                refund.Status = RefundStatus.Failed;
                refund.ErrorMessage = result.ErrorMessage;
                refund.ProcessedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                _logger.LogWarning("Refund failed for order {OrderId}: {Error}", orderId, result.ErrorMessage);
                return BadRequest(new { Message = result.ErrorMessage ?? "Refund request failed." });
            }

            refund.RefundOrderId = result.RefundOrderId;
            refund.RefundArn = result.RefundArn;
            refund.Status = RefundStatus.Completed;
            refund.ProcessedAt = DateTime.UtcNow;

            order.Payment.UpRefundOrderId = result.RefundOrderId;

            // Only auto-cancel if order is not Delivered and fully refunded
            var newRefundedSubtotal = refundedSubtotal + subtotalToRefund;
            var newRefundedDeliveryFee = refundedDeliveryFee + deliveryFeeToRefund;
            var isFullyRefunded = newRefundedSubtotal >= order.Subtotal && newRefundedDeliveryFee >= order.DeliveryFee;

            if (isFullyRefunded && order.Status != OrderStatus.Delivered)
            {
                order.Status = OrderStatus.Cancelled;
                _db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.Id,
                    Status = OrderStatus.Cancelled,
                    ChangedAt = DateTime.UtcNow,
                    ChangedByUserId = userId
                });
            }

            await _db.SaveChangesAsync();

            _logger.LogInformation(
                "Refund {RefundId} created for order {OrderId}: {RefundType}, subtotal={SubtotalRefunded}, delivery={DeliveryFeeRefunded}, total={Amount} KWD",
                refund.Id, orderId, model.RefundType, subtotalToRefund, deliveryFeeToRefund, totalAmount);

            return Ok(new RefundDTO
            {
                Id = refund.Id,
                OrderId = refund.OrderId,
                Amount = refund.Amount,
                Currency = refund.Currency,
                Status = refund.Status.ToString(),
                RefundType = refund.RefundType.ToString(),
                SubtotalRefunded = refund.SubtotalRefunded,
                DeliveryFeeRefunded = refund.DeliveryFeeRefunded,
                Reason = refund.Reason,
                RefundOrderId = refund.RefundOrderId,
                CreatedAt = refund.CreatedAt,
                ProcessedAt = refund.ProcessedAt
            });
        }

        /// <summary>
        /// List refunds for an order.
        /// </summary>
        [Authorize(Policy = "CanManageOrders")]
        [HttpGet("orders/{orderId:int}/refunds")]
        public async Task<ActionResult<IEnumerable<RefundDTO>>> GetRefunds(int orderId)
        {
            var orderExists = await _db.Orders.AnyAsync(o => o.Id == orderId);
            if (!orderExists)
            {
                return NotFound(new { Message = "Order not found." });
            }

            var refunds = await _db.Refunds
                .Where(r => r.OrderId == orderId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new RefundDTO
                {
                    Id = r.Id,
                    OrderId = r.OrderId,
                    Amount = r.Amount,
                    Currency = r.Currency,
                    Status = r.Status.ToString(),
                    RefundType = r.RefundType.ToString(),
                    SubtotalRefunded = r.SubtotalRefunded,
                    DeliveryFeeRefunded = r.DeliveryFeeRefunded,
                    Reason = r.Reason,
                    RefundOrderId = r.RefundOrderId,
                    CreatedAt = r.CreatedAt,
                    ProcessedAt = r.ProcessedAt
                })
                .ToListAsync();

            return Ok(refunds);
        }
    }
}
