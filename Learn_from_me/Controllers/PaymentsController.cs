using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.Models;
using OvensHug.Services;
using System.Security.Claims;
using System.Text.Json;
using System.Globalization;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Simple payment controller to demonstrate integration with an external payment provider.
    /// In production, this would need additional security (idempotency checks, signature verification, etc.).
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class PaymentsController : ControllerBase
    {
        private readonly IUpaymentsService _paymentService;
        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorization;
        private readonly IPaymentConfigService _paymentConfigService;
        private readonly ISecurityAuditService _securityAudit;

        public PaymentsController(
            IUpaymentsService paymentService,
            ApplicationDbContext db,
            IAuthorizationService authorization,
            IPaymentConfigService paymentConfigService,
            ISecurityAuditService securityAudit)
        {
            _paymentService = paymentService;
            _db = db;
            _authorization = authorization;
            _paymentConfigService = paymentConfigService;
            _securityAudit = securityAudit;
        }

        private const int MaxPaymentAttempts = 5;

        /// <summary>
        /// Initiate a payment for the specified order.  Returns a URL where the customer can complete the payment.
        /// Supports both authenticated users (who must own the order) and guest checkout.
        /// </summary>
        [HttpPost("initiate/{orderId:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> Initiate(int orderId)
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
            // Check if online payment is enabled
            var paymentConfig = await _paymentConfigService.GetConfigAsync();
            if (!paymentConfig.OnlinePaymentEnabled)
            {
                return BadRequest(new
                {
                    Message = paymentConfig.DisabledMessage ?? "Online payment is temporarily unavailable. Please use cash on delivery."
                });
            }

            // Authorization logic:
            // 1. Guest orders (CustomerId is null) can be initiated by anyone with the orderId
            //    This is acceptable because:
            //    - The orderId is only known by the guest who just created it
            //    - The payment provider will send the user back with a callback token we verify
            //    - The actual payment is handled by the external provider (no sensitive action here)
            // 2. Authenticated orders require the user to be the owner OR have CanManageOrders permission
            
            bool isGuestOrder = order.CustomerId == null;
            
            if (!isGuestOrder)
            {
                // Authenticated order - verify ownership or elevated permissions
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var canManageOrders = (await _authorization.AuthorizeAsync(User, null, "CanManageOrders")).Succeeded;
                bool isOwner = order.Customer != null && order.Customer.ApplicationUserId == userId;
                
                if (!isOwner && !canManageOrders)
                {
                    return Forbid();
                }
            }
            // Only online orders can be initiated for payment.  Cash orders are
            // collected upon delivery and should not hit this endpoint.
            if (order.PaymentMethod != PaymentMethod.Online)
            {
                return BadRequest(new { Message = "Payment initiation is only allowed for online payment orders." });
            }
            // Do not allow initiation if payment has already been processed
            if (order.IsPaid)
            {
                return BadRequest(new { Message = "Order has already been paid." });
            }

            // Check if order already has a successful payment transaction
            var successfulTransaction = order.PaymentTransactions
                .FirstOrDefault(t => t.Status == PaymentTransactionStatus.Succeeded);
            if (successfulTransaction != null)
            {
                return BadRequest(new { Message = "Order already has a successful payment." });
            }

            // Determine attempt number and check max retries
            int attemptNumber = order.PaymentTransactions.Count > 0
                ? order.PaymentTransactions.Max(t => t.AttemptNumber) + 1
                : 1;

            if (attemptNumber > MaxPaymentAttempts)
            {
                return BadRequest(new { Message = $"Maximum payment attempts ({MaxPaymentAttempts}) exceeded." });
            }

            // Optional idempotency to prevent duplicate initiation requests
            var idemKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
            if (!string.IsNullOrEmpty(idemKey))
            {
                var existingKey = await _db.IdempotencyKeys.FirstOrDefaultAsync(k => k.Key == idemKey);
                if (existingKey != null)
                {
                    return Ok(new { Message = "Payment initiation already processed for this key." });
                }
                _db.IdempotencyKeys.Add(new IdempotencyKey { Key = idemKey });
                await _db.SaveChangesAsync();
            }

            // Generate callback token if not already set (for spoofed callback prevention)
            if (string.IsNullOrEmpty(order.CallbackToken))
            {
                order.CallbackToken = Guid.NewGuid().ToString("N");
                await _db.SaveChangesAsync();
            }

            // Build charge request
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
                    Description = $"Order #{order.Id}",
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
                return BadRequest(new { Message = result.ErrorMessage ?? "Failed to initiate payment" });
            }

            // Store track ID for callback verification
            order.PaymentTrackId = result.TrackId;

            // Create PaymentTransaction record
            var transaction = new PaymentTransaction
            {
                OrderId = order.Id,
                ProviderTransactionId = result.TrackId,
                AttemptNumber = attemptNumber,
                Amount = order.TotalAmount,
                Status = PaymentTransactionStatus.Initiated,
                IdempotencyKey = idemKey,
                CreatedAt = DateTime.UtcNow
            };
            _db.PaymentTransactions.Add(transaction);

            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                ActorEmail = isGuestOrder ? order.ContactEmail : order.Customer?.Email,
                Action = "PaymentInitiated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = orderId, TrackId = result.TrackId, Amount = order.TotalAmount, AttemptNumber = attemptNumber })
            });

            return Ok(new { PaymentUrl = result.PaymentLink, TrackId = result.TrackId, AttemptNumber = attemptNumber });
        }

        /// <summary>
        /// Callback endpoint for the payment provider to notify us of payment completion.
        /// The payment provider should redirect the customer to this URL with relevant query parameters.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("callback")]
        public async Task<IActionResult> Callback(
            [FromQuery] int orderId, 
            [FromQuery] string trackId,
            [FromQuery] string? state)
        {
            var order = await _db.Orders.FindAsync(orderId);
            if (order == null)
            {
                return NotFound();
            }

            // Verify callback token to prevent spoofed callbacks
            if (!string.IsNullOrEmpty(order.CallbackToken))
            {
                if (string.IsNullOrEmpty(state) || !string.Equals(order.CallbackToken, state, StringComparison.Ordinal))
                {
                    return BadRequest(new { Message = "Invalid callback token." });
                }
            }

            // Verify that the trackId matches what we stored when initiating payment
            if (!string.IsNullOrEmpty(order.PaymentTrackId) &&
                !string.Equals(order.PaymentTrackId, trackId, StringComparison.Ordinal))
            {
                return BadRequest(new { Message = "Invalid track ID." });
            }

            // Find the PaymentTransaction by ProviderTransactionId
            var transaction = await _db.PaymentTransactions
                .FirstOrDefaultAsync(t => t.ProviderTransactionId == trackId);

            // Critical: Check if order already has a Succeeded transaction (prevent duplicate success)
            var existingSuccessfulTransaction = await _db.PaymentTransactions
                .FirstOrDefaultAsync(t => t.OrderId == orderId && t.Status == PaymentTransactionStatus.Succeeded);
            if (existingSuccessfulTransaction != null)
            {
                return Ok(new { Message = "Order already has a successful payment." });
            }

            // If already paid, treat callback as idempotent success
            if (order.IsPaid)
            {
                return Ok(new { Message = "Order already paid." });
            }

            // Check if this track ID was already used for a different order (replay attack prevention)
            var existingPayment = await _db.Payments.FirstOrDefaultAsync(p => p.TransactionId == trackId);
            if (existingPayment != null)
            {
                if (existingPayment.OrderId != orderId)
                {
                    return BadRequest(new { Message = "Transaction already used for another order." });
                }

                // Same order: idempotent re-call, ensure order is marked as paid
                order.IsPaid = true;
                if (order.Status != OrderStatus.Processing)
                {
                    order.Status = OrderStatus.Processing;
                    _db.OrderStatusHistories.Add(new OrderStatusHistory
                    {
                        OrderId = order.Id,
                        Status = OrderStatus.Processing,
                        ChangedAt = DateTime.UtcNow,
                        ChangedByUserId = null
                    });
                }
                await _db.SaveChangesAsync();
                return Ok(new { Message = "Payment already processed." });
            }

            // Validate the payment status via the payment service with full verification
            var paymentStatus = await _paymentService.GetPaymentStatusAsync(trackId);
            
            // Build gateway response for storing
            var gatewayResponse = paymentStatus != null ? JsonSerializer.Serialize(new
            {
                paymentStatus.Success,
                paymentStatus.IsCaptured,
                paymentStatus.Result,
                paymentStatus.TrackId,
                paymentStatus.PaymentId,
                paymentStatus.TotalPrice,
                paymentStatus.CurrencyType,
                paymentStatus.TransactionDate,
                paymentStatus.ErrorMessage
            }) : null;

            if (paymentStatus == null || !paymentStatus.IsPaid)
            {
                // Update transaction as Failed if it exists
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Failed;
                    transaction.FailureCode = "VALIDATION_FAILED";
                    transaction.FailureMessage = paymentStatus?.ErrorMessage ?? "Payment validation failed";
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
                return BadRequest(new { Message = "Payment validation failed." });
            }

            // Verify that the transaction belongs to this order
            if (!string.Equals(paymentStatus.OrderReference, order.Id.ToString(), StringComparison.Ordinal))
            {
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Failed;
                    transaction.FailureCode = "ORDER_MISMATCH";
                    transaction.FailureMessage = "Transaction does not belong to this order";
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
                return BadRequest(new { Message = "Transaction does not belong to this order." });
            }

            // Verify the amount matches (within tolerance for decimal precision)
            if (paymentStatus.Amount != order.TotalAmount)
            {
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Failed;
                    transaction.FailureCode = "AMOUNT_MISMATCH";
                    transaction.FailureMessage = $"Expected {order.TotalAmount}, got {paymentStatus.Amount}";
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
                return BadRequest(new { Message = "Payment amount mismatch." });
            }

            // Verify currency
            if (!string.Equals(paymentStatus.Currency, "KWD", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Failed;
                    transaction.FailureCode = "INVALID_CURRENCY";
                    transaction.FailureMessage = $"Expected KWD, got {paymentStatus.Currency}";
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
                return BadRequest(new { Message = "Invalid payment currency." });
            }

            // Update PaymentTransaction as Succeeded
            if (transaction != null)
            {
                transaction.Status = PaymentTransactionStatus.Succeeded;
                transaction.GatewayResponse = gatewayResponse;
                transaction.UpdatedAt = DateTime.UtcNow;
            }

            // Create payment record and update order
            var payment = new Payment
            {
                OrderId = order.Id,
                PaymentDate = DateTime.UtcNow,
                TransactionId = trackId,
                Status = "Captured"
            };
            order.Status = OrderStatus.Processing;
            order.Payment = payment;
            order.IsPaid = true;

            // Clear the callback token after successful payment (optional security measure)
            order.CallbackToken = null;

            // Record status transition to Processing
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                Status = OrderStatus.Processing,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = null
            });
            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = null,
                Action = "PaymentCallbackProcessed",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = orderId, TrackId = trackId, Amount = order.TotalAmount })
            });

            return Ok(new { Message = "Payment processed successfully" });
        }

        /// <summary>
        /// Webhook endpoint for uPayments to notify us of payment results.
        /// This is the primary source of truth for payment confirmation.
        /// </summary>
        [AllowAnonymous]
        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook([FromBody] UpaymentsWebhookDTO payload)
        {
            var correlationId = Guid.NewGuid().ToString("N")[..8];

            // Validate required fields
            if (string.IsNullOrEmpty(payload.TrackId) || string.IsNullOrEmpty(payload.Result))
            {
                return Ok(); // Return 200 to prevent retries for malformed requests
            }

            // Check for duplicate webhook (idempotency)
            var existingEvent = await _db.WebhookEvents
                .FirstOrDefaultAsync(w => w.Provider == "upayments" && w.TrackId == payload.TrackId);

            if (existingEvent != null)
            {
                // Already processed, return success
                return Ok();
            }

            // Parse order ID from the webhook payload
            int? orderId = null;
            if (!string.IsNullOrEmpty(payload.RequestedOrderId) && 
                int.TryParse(payload.RequestedOrderId, out var parsedOrderId))
            {
                orderId = parsedOrderId;
            }

            // Sanitize payload for storage (remove sensitive data if any)
            var sanitizedPayload = JsonSerializer.Serialize(new
            {
                payload.Result,
                payload.OrderId,
                payload.PaymentId,
                payload.InvoiceId,
                payload.TrackId,
                payload.TranId,
                payload.RequestedOrderId,
                payload.TotalPrice,
                payload.CurrencyType,
                payload.PaymentType,
                payload.TransactionDate,
                CorrelationId = correlationId
            });

            // Create webhook event record
            var webhookEvent = new WebhookEvent
            {
                Provider = "upayments",
                EventType = payload.Result ?? "UNKNOWN",
                TrackId = payload.TrackId,
                PaymentId = payload.PaymentId,
                OrderId = orderId,
                RawPayload = sanitizedPayload,
                Processed = false,
                ReceivedAt = DateTime.UtcNow
            };

            _db.WebhookEvents.Add(webhookEvent);
            await _db.SaveChangesAsync();

            // Handle refund webhooks
            if (string.Equals(payload.Result, "REFUNDED", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(payload.RefundOrderId))
            {
                await ProcessRefundWebhookAsync(payload, webhookEvent);
                return Ok();
            }

            // Find PaymentTransaction by ProviderTransactionId (TrackId)
            var transaction = await _db.PaymentTransactions
                .FirstOrDefaultAsync(t => t.ProviderTransactionId == payload.TrackId);

            // Build gateway response JSON
            var gatewayResponse = JsonSerializer.Serialize(new
            {
                payload.Result,
                payload.OrderId,
                payload.PaymentId,
                payload.InvoiceId,
                payload.TrackId,
                payload.TranId,
                payload.TotalPrice,
                payload.CurrencyType,
                payload.PaymentType,
                payload.TransactionDate
            });

            // Handle non-CAPTURED results (CANCELLED, FAILED, etc.)
            if (!string.Equals(payload.Result, "CAPTURED", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction != null)
                {
                    if (string.Equals(payload.Result, "CANCELLED", StringComparison.OrdinalIgnoreCase))
                    {
                        transaction.Status = PaymentTransactionStatus.Cancelled;
                    }
                    else
                    {
                        transaction.Status = PaymentTransactionStatus.Failed;
                        transaction.FailureCode = payload.Result;
                        transaction.FailureMessage = $"Payment {payload.Result?.ToLower()}";
                    }
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                }
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                webhookEvent.ProcessingError = $"Non-captured result: {payload.Result}";
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Find the order
            if (!orderId.HasValue)
            {
                webhookEvent.ProcessingError = "Missing or invalid order ID";
                await _db.SaveChangesAsync();
                return Ok();
            }

            var order = await _db.Orders.FindAsync(orderId.Value);
            if (order == null)
            {
                webhookEvent.ProcessingError = $"Order {orderId} not found";
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Critical: Check if order already has a Succeeded transaction (prevent duplicate success)
            var existingSuccessfulTransaction = await _db.PaymentTransactions
                .FirstOrDefaultAsync(t => t.OrderId == orderId && t.Status == PaymentTransactionStatus.Succeeded);
            if (existingSuccessfulTransaction != null)
            {
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Validate currency
            if (!string.Equals(payload.CurrencyType, "KWD", StringComparison.OrdinalIgnoreCase))
            {
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Failed;
                    transaction.FailureCode = "INVALID_CURRENCY";
                    transaction.FailureMessage = $"Expected KWD, got {payload.CurrencyType}";
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                }
                webhookEvent.ProcessingError = $"Invalid currency: {payload.CurrencyType}";
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Validate amount
            if (!string.IsNullOrEmpty(payload.TotalPrice) &&
                decimal.TryParse(payload.TotalPrice, out var webhookAmount))
            {
                if (webhookAmount != order.TotalAmount)
                {
                    if (transaction != null)
                    {
                        transaction.Status = PaymentTransactionStatus.Failed;
                        transaction.FailureCode = "AMOUNT_MISMATCH";
                        transaction.FailureMessage = $"Expected {order.TotalAmount}, got {webhookAmount}";
                        transaction.GatewayResponse = gatewayResponse;
                        transaction.UpdatedAt = DateTime.UtcNow;
                    }
                    webhookEvent.ProcessingError = $"Amount mismatch: webhook={webhookAmount}, order={order.TotalAmount}";
                    await _db.SaveChangesAsync();
                    return Ok();
                }
            }

            // Validate track ID matches what we stored
            if (!string.IsNullOrEmpty(order.PaymentTrackId) &&
                !string.Equals(order.PaymentTrackId, payload.TrackId, StringComparison.Ordinal))
            {
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Failed;
                    transaction.FailureCode = "TRACK_ID_MISMATCH";
                    transaction.FailureMessage = $"Expected {order.PaymentTrackId}, got {payload.TrackId}";
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                }
                webhookEvent.ProcessingError = $"Track ID mismatch: webhook={payload.TrackId}, order={order.PaymentTrackId}";
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Check if already paid (idempotent)
            if (order.IsPaid)
            {
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Check if payment record already exists for this track ID
            var existingPayment = await _db.Payments.FirstOrDefaultAsync(p => p.TransactionId == payload.TrackId);
            if (existingPayment != null)
            {
                if (existingPayment.OrderId != orderId)
                {
                    webhookEvent.ProcessingError = "Track ID already used for different order";
                    await _db.SaveChangesAsync();
                    return Ok();
                }
                // Same order, mark as paid and update transaction
                order.IsPaid = true;
                if (transaction != null)
                {
                    transaction.Status = PaymentTransactionStatus.Succeeded;
                    transaction.GatewayResponse = gatewayResponse;
                    transaction.UpdatedAt = DateTime.UtcNow;
                }
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                return Ok();
            }

            // Update PaymentTransaction as Succeeded
            if (transaction != null)
            {
                transaction.Status = PaymentTransactionStatus.Succeeded;
                transaction.GatewayResponse = gatewayResponse;
                transaction.UpdatedAt = DateTime.UtcNow;
            }

            // Create payment record and update order atomically
            var payment = new Payment
            {
                OrderId = order.Id,
                PaymentDate = DateTime.UtcNow,
                TransactionId = payload.TrackId,
                Status = "Captured"
            };

            order.Payment = payment;
            order.IsPaid = true;

            // Transition to Processing if still Pending
            if (order.Status == OrderStatus.Pending)
            {
                order.Status = OrderStatus.Processing;
                _db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.Id,
                    Status = OrderStatus.Processing,
                    ChangedAt = DateTime.UtcNow,
                    ChangedByUserId = null
                });
            }

            // Clear callback token after successful payment
            order.CallbackToken = null;

            webhookEvent.Processed = true;
            webhookEvent.ProcessedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = null,
                Action = "PaymentWebhookProcessed",
                Result = AuditResult.Success,
                Severity = AuditSeverity.High,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                CorrelationId = correlationId,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = orderId, TrackId = payload.TrackId, Amount = order.TotalAmount })
            });

            return Ok();
        }

        private async Task ProcessRefundWebhookAsync(UpaymentsWebhookDTO payload, WebhookEvent webhookEvent)
        {
            if (string.IsNullOrEmpty(payload.RefundOrderId))
            {
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                webhookEvent.ProcessingError = "Missing refund order ID";
                await _db.SaveChangesAsync();
                return;
            }

            var refund = await _db.Refunds
                .Include(r => r.Order)
                .FirstOrDefaultAsync(r => r.RefundOrderId == payload.RefundOrderId);

            if (refund == null)
            {
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                webhookEvent.ProcessingError = $"Refund not found for RefundOrderId: {payload.RefundOrderId}";
                await _db.SaveChangesAsync();
                return;
            }

            if (refund.Status == RefundStatus.Completed || refund.Status == RefundStatus.Failed)
            {
                webhookEvent.Processed = true;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                return;
            }

            if (string.Equals(payload.Result, "REFUNDED", StringComparison.OrdinalIgnoreCase))
            {
                refund.Status = RefundStatus.Completed;
                refund.RefundArn = payload.RefundArn ?? refund.RefundArn;
                refund.ProcessedAt = DateTime.UtcNow;
            }
            else if (string.Equals(payload.Result, "FAILED", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(payload.Result, "ERROR", StringComparison.OrdinalIgnoreCase))
            {
                refund.Status = RefundStatus.Failed;
                refund.ErrorMessage = payload.ErrorMessage ?? "Refund failed";
                refund.ProcessedAt = DateTime.UtcNow;
            }

            webhookEvent.Processed = true;
            webhookEvent.ProcessedAt = DateTime.UtcNow;
            webhookEvent.OrderId = refund.OrderId;

            await _db.SaveChangesAsync();
        }
    }
}
