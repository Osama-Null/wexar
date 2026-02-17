using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using OvensHug.Services;
using System.Security.Claims;
using System.Text.Json;

namespace OvensHug.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class PaymentTransactionsController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly ISecurityAuditService _securityAudit;
        private readonly IUpaymentsService _paymentService;
        private readonly IConfiguration _configuration;
        private readonly IAuthorizationService _authorization;

        public PaymentTransactionsController(
            ApplicationDbContext db,
            ISecurityAuditService securityAudit,
            IUpaymentsService paymentService,
            IConfiguration configuration,
            IAuthorizationService authorization)
        {
            _db = db;
            _securityAudit = securityAudit;
            _paymentService = paymentService;
            _configuration = configuration;
            _authorization = authorization;
        }

        [HttpGet("order/{orderId:int}")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<ActionResult<List<PaymentTransactionDetailDTO>>> GetByOrder(int orderId)
        {
            var order = await _db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null)
            {
                return NotFound();
            }

            var transactions = await _db.PaymentTransactions
                .AsNoTracking()
                .Where(pt => pt.OrderId == orderId)
                .OrderByDescending(pt => pt.AttemptNumber)
                .Select(pt => new PaymentTransactionDetailDTO
                {
                    Id = pt.Id,
                    OrderId = pt.OrderId,
                    ProviderTransactionId = pt.ProviderTransactionId,
                    AttemptNumber = pt.AttemptNumber,
                    Amount = pt.Amount,
                    Status = pt.Status.ToString(),
                    FailureCode = pt.FailureCode,
                    FailureMessage = pt.FailureMessage,
                    CreatedAt = pt.CreatedAt,
                    UpdatedAt = pt.UpdatedAt,
                    GatewayResponse = pt.GatewayResponse,
                    IdempotencyKey = pt.IdempotencyKey
                })
                .ToListAsync();

            return Ok(transactions);
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<ActionResult<PaymentTransactionDetailDTO>> GetById(int id)
        {
            var transaction = await _db.PaymentTransactions
                .AsNoTracking()
                .Where(pt => pt.Id == id)
                .Select(pt => new PaymentTransactionDetailDTO
                {
                    Id = pt.Id,
                    OrderId = pt.OrderId,
                    ProviderTransactionId = pt.ProviderTransactionId,
                    AttemptNumber = pt.AttemptNumber,
                    Amount = pt.Amount,
                    Status = pt.Status.ToString(),
                    FailureCode = pt.FailureCode,
                    FailureMessage = pt.FailureMessage,
                    CreatedAt = pt.CreatedAt,
                    UpdatedAt = pt.UpdatedAt,
                    GatewayResponse = pt.GatewayResponse,
                    IdempotencyKey = pt.IdempotencyKey
                })
                .FirstOrDefaultAsync();

            if (transaction == null)
            {
                return NotFound();
            }

            return Ok(transaction);
        }

        [HttpPost("retry/{orderId:int}")]
        [Authorize]
        public async Task<IActionResult> RetryPayment(int orderId)
        {
            var order = await _db.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Include(o => o.PaymentTransactions)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                return NotFound();
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var canManageOrders = (await _authorization.AuthorizeAsync(User, null, "CanManageOrders")).Succeeded;
            bool isOwner = order.Customer != null && order.Customer.ApplicationUserId == userId;

            if (!isOwner && !canManageOrders)
            {
                return Forbid();
            }

            if (order.IsPaid)
            {
                return BadRequest(new { Message = "Order has already been paid." });
            }

            if (order.PaymentMethod != PaymentMethod.Online)
            {
                return BadRequest(new { Message = "Payment retry is only allowed for online payment orders." });
            }

            var maxRetries = _configuration.GetValue<int>("Payment:MaxRetryCount", 3);
            var currentAttemptCount = order.PaymentTransactions.Count;

            if (currentAttemptCount >= maxRetries)
            {
                return BadRequest(new { Message = $"Maximum retry attempts ({maxRetries}) exceeded." });
            }

            var newAttemptNumber = currentAttemptCount + 1;

            order.CallbackToken = Guid.NewGuid().ToString("N");

            var transaction = new PaymentTransaction
            {
                OrderId = orderId,
                AttemptNumber = newAttemptNumber,
                Amount = order.TotalAmount,
                Status = PaymentTransactionStatus.Initiated,
                CreatedAt = DateTime.UtcNow
            };

            _db.PaymentTransactions.Add(transaction);
            await _db.SaveChangesAsync();

            var chargeRequest = new ChargeRequest
            {
                Products = order.OrderItems?.Select(oi => new ChargeProduct
                {
                    Name = oi.Product?.Name ?? "Product",
                    Description = oi.Product?.Description,
                    Price = oi.Price,
                    Quantity = oi.Quantity
                }).ToList() ?? new List<ChargeProduct>
                {
                    new() { Name = "Order", Price = order.TotalAmount, Quantity = 1 }
                },
                Order = new ChargeOrder
                {
                    Id = order.Id.ToString(),
                    Reference = order.CallbackToken,
                    Description = $"Order #{order.Id} (Retry {newAttemptNumber})",
                    Currency = "KWD",
                    Amount = order.TotalAmount
                },
                Customer = new ChargeCustomer
                {
                    UniqueId = order.Customer?.ApplicationUserId ?? order.Id.ToString(),
                    Name = order.Customer?.Name ?? order.ContactName ?? "Guest",
                    Email = order.Customer?.Email ?? order.ContactEmail,
                    Mobile = order.Customer?.PhoneNumber ?? order.ContactPhone
                },
                CustomerExtraData = order.CallbackToken
            };

            var result = await _paymentService.CreateChargeAsync(chargeRequest);

            if (!result.Success)
            {
                transaction.Status = PaymentTransactionStatus.Failed;
                transaction.FailureMessage = result.ErrorMessage;
                transaction.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                return BadRequest(new { Message = result.ErrorMessage ?? "Failed to initiate payment" });
            }

            transaction.ProviderTransactionId = result.TrackId;
            transaction.Status = PaymentTransactionStatus.Processing;
            transaction.UpdatedAt = DateTime.UtcNow;

            order.PaymentTrackId = result.TrackId;
            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userId,
                ActorEmail = User.FindFirst(ClaimTypes.Email)?.Value,
                Action = "PaymentRetryInitiated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new 
                { 
                    OrderId = orderId, 
                    AttemptNumber = newAttemptNumber,
                    TrackId = result.TrackId,
                    Amount = order.TotalAmount 
                })
            });

            return Ok(new { PaymentUrl = result.PaymentLink, TrackId = result.TrackId, AttemptNumber = newAttemptNumber });
        }
    }
}
