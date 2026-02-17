using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using OvensHug.Data;
using OvensHug.Models;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.DTOs.Shared;
using OvensHug.DTOs.Mappers;
using Microsoft.EntityFrameworkCore;
using OvensHug.Services;
using Microsoft.Extensions.Caching.Memory;
using System.Text.Json;

namespace OvensHug.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class OrdersController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAuditService _audit;
        private readonly IAuthorizationService _authorization;
        private readonly OptionValidationService _optionValidation;
        private readonly IDeliveryFeeService _deliveryFeeService;
        private readonly ISecurityAuditService _securityAudit;
        private readonly IEmailService _emailService;
        private readonly ILogger<OrdersController> _logger;

        public OrdersController(ApplicationDbContext db,
                                UserManager<ApplicationUser> userManager,
                                IAuditService audit,
                                IAuthorizationService authorization,
                                OptionValidationService optionValidation,
                                IDeliveryFeeService deliveryFeeService,
                                ISecurityAuditService securityAudit,
                                IEmailService emailService,
                                ILogger<OrdersController> logger)
        {
            _db = db;
            _userManager = userManager;
            _audit = audit;
            _authorization = authorization;
            _optionValidation = optionValidation;
            _deliveryFeeService = deliveryFeeService;
            _securityAudit = securityAudit;
            _emailService = emailService;
            _logger = logger;
        }

        private async Task<Dictionary<int, RefundSummaryDTO>> GetRefundSummariesAsync(List<int> orderIds, Dictionary<int, (PaymentMethod Method, bool IsPaid, decimal TotalAmount)> orderInfo)
        {
            if (orderIds.Count == 0)
                return new Dictionary<int, RefundSummaryDTO>();

            var refundData = await _db.Refunds
                .Where(r => orderIds.Contains(r.OrderId))
                .GroupBy(r => r.OrderId)
                .Select(g => new
                {
                    OrderId = g.Key,
                    TotalRefunded = g.Where(r => r.Status == RefundStatus.Completed).Sum(r => r.Amount),
                    HasPending = g.Any(r => r.Status == RefundStatus.Pending || r.Status == RefundStatus.Processing),
                    HasCompleted = g.Any(r => r.Status == RefundStatus.Completed),
                    AllFailed = g.All(r => r.Status == RefundStatus.Failed)
                })
                .ToDictionaryAsync(x => x.OrderId);

            var result = new Dictionary<int, RefundSummaryDTO>();

            foreach (var orderId in orderIds)
            {
                if (!orderInfo.TryGetValue(orderId, out var info))
                    continue;

                var refundable = info.Method == PaymentMethod.Online && info.IsPaid;

                if (!refundData.TryGetValue(orderId, out var data))
                {
                    result[orderId] = new RefundSummaryDTO
                    {
                        Refundable = refundable,
                        TotalRefunded = 0,
                        Status = "None"
                    };
                    continue;
                }

                string status;
                if (data.HasPending)
                {
                    status = "Pending";
                }
                else if (data.TotalRefunded >= info.TotalAmount - 0.001m)
                {
                    status = "Refunded";
                }
                else if (data.HasCompleted && data.TotalRefunded > 0)
                {
                    status = "PartiallyRefunded";
                }
                else if (data.AllFailed)
                {
                    status = "Failed";
                }
                else
                {
                    status = "None";
                }

                result[orderId] = new RefundSummaryDTO
                {
                    Refundable = refundable,
                    TotalRefunded = data.TotalRefunded,
                    Status = status
                };
            }

            return result;
        }

        private RefundSummaryDTO ComputeRefundSummaryForNewOrder(Order order)
        {
            return new RefundSummaryDTO
            {
                Refundable = order.PaymentMethod == PaymentMethod.Online && order.IsPaid,
                TotalRefunded = 0,
                Status = "None"
            };
        }

        // POST: api/v{version}/orders
        /// Create a new order. Supports both authenticated users and guest checkout.
        /// Optionally accepts an Idempotency-Key header to deduplicate submissions.
        /// The client may specify either a CartId (to convert an existing cart into an
        /// order) or explicit OrderItems in the request body. For guest checkouts,
        /// include GuestName, GuestEmail and GuestPhone.
        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult<OrderDTO>> CreateOrder([FromBody] OrderCreateDTO model)
        {
            // Validate model state
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }

            // Optional idempotency: if provided, dedupe repeated submissions.
            var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
            IdempotencyKey? keyRecord = null;
            if (!string.IsNullOrEmpty(idempotencyKey))
            {
                keyRecord = await _db.IdempotencyKeys
                    .Include(k => k.Order)
                    .FirstOrDefaultAsync(k => k.Key == idempotencyKey);

                if (keyRecord?.OrderId is int existingOrderId)
                {
                    var existingOrder = await _db.Orders
                        .Include(o => o.ShippingAddress)
                        .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.SelectedOptions)
                        .Include(o => o.Customer)
                            .ThenInclude(c => c!.ApplicationUser)
                        .FirstOrDefaultAsync(o => o.Id == existingOrderId);
                    if (existingOrder != null)
                    {
                        // Determine CustomerRole for existing order
                        string? existingCustomerRole = null;
                        if (existingOrder.CustomerId == null)
                        {
                            existingCustomerRole = "Guest";
                        }
                        else if (existingOrder.Customer?.ApplicationUser != null)
                        {
                            var existingRoles = await _userManager.GetRolesAsync(existingOrder.Customer.ApplicationUser);
                            existingCustomerRole = existingRoles.FirstOrDefault() ?? "User";
                        }

                        var existingOrderIds = new List<int> { existingOrder.Id };
                        var existingOrderInfo = new Dictionary<int, (PaymentMethod Method, bool IsPaid, decimal TotalAmount)>
                        {
                            { existingOrder.Id, (existingOrder.PaymentMethod, existingOrder.IsPaid, existingOrder.TotalAmount) }
                        };
                        var existingRefundSummaries = await GetRefundSummariesAsync(existingOrderIds, existingOrderInfo);

                        var existingDto = new OrderDTO
                        {
                            Id = existingOrder.Id,
                            CustomerId = existingOrder.CustomerId,
                            OrderDate = existingOrder.OrderDate,
                            Subtotal = existingOrder.Subtotal,
                            DeliveryFee = existingOrder.DeliveryFee,
                            TotalAmount = existingOrder.TotalAmount,
                            Status = existingOrder.Status,
                            ShippingAddress = new ShippingAddressDTO
                            {
                                Governorate = existingOrder.ShippingAddress.Governorate,
                                Area = existingOrder.ShippingAddress.Area,
                                Block = existingOrder.ShippingAddress.Block,
                                Street = existingOrder.ShippingAddress.Street,
                                HouseNumber = existingOrder.ShippingAddress.HouseNumber,
                                AdditionalDetails = existingOrder.ShippingAddress.AdditionalDetails
                            },
                            OrderItems = existingOrder.OrderItems.Select(oi => new OrderItemDTO
                            {
                                ProductId = oi.ProductId,
                                Quantity = oi.Quantity,
                                SelectedOptionIds = oi.SelectedOptions.Select(so => so.OptionId).ToList(),
                                Price = oi.Price
                            }).ToList(),
                            PaymentMethod = existingOrder.PaymentMethod,
                            IsPaid = existingOrder.IsPaid,
                            Note = existingOrder.Note,
                            ContactName = existingOrder.ContactName,
                            ContactEmail = existingOrder.ContactEmail,
                            ContactPhone = existingOrder.ContactPhone,
                            RequestedDeliveryDate = existingOrder.RequestedDeliveryDate,
                            CustomerRole = existingCustomerRole,
                            RefundSummary = existingRefundSummaries.GetValueOrDefault(existingOrder.Id)
                        };
                        return Ok(existingDto);
                    }
                }

                if (keyRecord == null)
                {
                    keyRecord = new IdempotencyKey { Key = idempotencyKey };
                    _db.IdempotencyKeys.Add(keyRecord);
                    await _db.SaveChangesAsync();
                }
            }

            // Determine current customer if authenticated (guests do not create Customer rows)
            Customer? customer = null;
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId)) return Unauthorized();

                customer = await _db.Customers
                    .Include(c => c.ApplicationUser)
                    .FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
                if (customer == null) return NotFound("Customer not found.");
            }
            else
            {
                // Guest path – validate required guest info, but DO NOT create a Customer
                if (string.IsNullOrWhiteSpace(model.GuestName) || string.IsNullOrWhiteSpace(model.GuestEmail))
                    return BadRequest(new { Message = "GuestName and GuestEmail are required for guest checkout." });

                // Validate that GuestName looks like a real name (not a technical identifier)
                var trimmedName = model.GuestName.Trim();
                if (trimmedName.Contains('_') || trimmedName.Length < 2 || trimmedName.Length > 100)
                {
                    return UnprocessableEntity(new { Message = "GuestName must be a valid name (2-100 characters, no underscores)." });
                }
            }


            // Determine items (from cart or explicit items) and compute total
            var orderItems = new List<OrderItem>();
            decimal totalAmount = 0;

            if (model.CartId.HasValue)
            {
                var cart = await _db.Carts
                    .Include(c => c.CartItems)
                        .ThenInclude(ci => ci.SelectedOptions)
                    .FirstOrDefaultAsync(c => c.Id == model.CartId.Value);
                if (cart == null) return BadRequest(new { Message = "Cart not found." });

                foreach (var cartItem in cart.CartItems)
                {
                    var selectedOptionIds = cartItem.SelectedOptions.Select(so => so.OptionId).ToList();
                    
                    // Validate options using the service
                    var validationResult = await _optionValidation.ValidateOptionsAsync(
                        cartItem.ProductId, 
                        selectedOptionIds);

                    if (!validationResult.IsValid)
                    {
                        return BadRequest(new { Message = validationResult.ErrorMessage });
                    }

                    var orderItem = new OrderItem
                    {
                        ProductId = cartItem.ProductId,
                        Quantity = cartItem.Quantity,
                        Price = validationResult.TotalPrice
                    };
                    orderItems.Add(orderItem);
                    
                    // Store selected option IDs for later (after order item is saved)
                    orderItem.SelectedOptions = selectedOptionIds.Select(optionId => new OrderItemOption
                    {
                        OptionId = optionId
                    }).ToList();

                    totalAmount += validationResult.TotalPrice * cartItem.Quantity;
                }

                // Remove the cart after converting to order
                // For Cash, we can remove immediately.
                // For Online, we keep the cart so the user can retry payment if needed.
                if (model.PaymentMethod == PaymentMethod.Cash)
                {
                    foreach (var ci in cart.CartItems)
                    {
                        _db.CartItemOptions.RemoveRange(ci.SelectedOptions);
                    }
                    _db.CartItems.RemoveRange(cart.CartItems);
                    _db.Carts.Remove(cart);
                }
            }
            else if (model.OrderItems != null && model.OrderItems.Count > 0)
            {
                foreach (var item in model.OrderItems)
                {
                    if (item.SelectedOptionIds == null || item.SelectedOptionIds.Count == 0)
                    {
                        return BadRequest(new { Message = $"No options selected for product ID {item.ProductId}." });
                    }

                    // Validate options using the service
                    var validationResult = await _optionValidation.ValidateOptionsAsync(
                        item.ProductId, 
                        item.SelectedOptionIds);

                    if (!validationResult.IsValid)
                    {
                        return BadRequest(new { Message = validationResult.ErrorMessage });
                    }

                    var orderItem = new OrderItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        Price = validationResult.TotalPrice
                    };
                    
                    // Store selected option IDs for later (after order item is saved)
                    orderItem.SelectedOptions = item.SelectedOptionIds.Distinct().Select(optionId => new OrderItemOption
                    {
                        OptionId = optionId
                    }).ToList();

                    orderItems.Add(orderItem);
                    totalAmount += validationResult.TotalPrice * item.Quantity;
                }
            }
            else
            {
                return BadRequest(new { Message = "Either CartId or OrderItems must be provided." });
            }

            // Shipping address
            var shippingAddress = new ShippingAddress
            {
                Governorate = model.ShippingAddress.Governorate,
                Area = model.ShippingAddress.Area,
                Block = model.ShippingAddress.Block,
                Street = model.ShippingAddress.Street,
                HouseNumber = model.ShippingAddress.HouseNumber,
                AdditionalDetails = model.ShippingAddress.AdditionalDetails
            };

            // Requested date validation (no time component, ensured by DateOnly type)
            if (model.RequestedDeliveryDate.HasValue && model.RequestedDeliveryDate.Value < DateOnly.FromDateTime(DateTime.UtcNow.Date))
            {
                return BadRequest(new { Message = "Requested delivery date must be today or a future date." });
            }

            // Calculate delivery fee based on shipping address
            var deliveryFeeResult = await _deliveryFeeService.CalculateFeeAsync(
                model.ShippingAddress.Governorate,
                model.ShippingAddress.Area);

            if (!deliveryFeeResult.Success)
            {
                if (deliveryFeeResult.ErrorCode == "INVALID_GOVERNORATE")
                {
                    return BadRequest(new { Message = deliveryFeeResult.ErrorMessage });
                }
                if (deliveryFeeResult.ErrorCode == "DELIVERY_AREA_NOT_FOUND")
                {
                    return BadRequest(new
                    {
                        Message = "Delivery is not available for the specified area.",
                        ErrorCode = deliveryFeeResult.ErrorCode,
                        Details = new
                        {
                            governorate = deliveryFeeResult.Governorate,
                            area = deliveryFeeResult.Area
                        }
                    });
                }
                return BadRequest(new { Message = deliveryFeeResult.ErrorMessage });
            }

            var subtotal = Math.Round(totalAmount, 3);
            var deliveryFee = deliveryFeeResult.DeliveryFee;
            var orderTotal = Math.Round(subtotal + deliveryFee, 3);

            var order = new Order
            {
                CustomerId = customer?.Id, // null for guests
                ContactName = customer?.Name ?? model.GuestName,
                ContactEmail = customer?.Email ?? model.GuestEmail,
                ContactPhone = customer?.PhoneNumber ?? model.GuestPhone,
                OrderDate = DateTime.UtcNow,
                Subtotal = subtotal,
                DeliveryFee = deliveryFee,
                TotalAmount = orderTotal,
                Status = OrderStatus.Pending,
                ShippingAddress = shippingAddress,
                OrderItems = orderItems,
                // Preserve the customer's chosen payment method.  Online orders are created
                // immediately with IsPaid=false and will be marked paid by the payment callback.
                PaymentMethod = model.PaymentMethod,
                IsPaid = false,
                Note = model.Note,
                RequestedDeliveryDate = model.RequestedDeliveryDate
            };

            // Begin transaction right before writing the order + idempotency link
            await using var tx = await _db.Database.BeginTransactionAsync();

            // Persist the new order
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            // Record the initial status history for this order.  Use the
            // current authenticated user id (if any) as the actor.  For
            // guest checkouts this will be null.
            var actorId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var history = new OrderStatusHistory
            {
                OrderId = order.Id,
                Status = order.Status,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = actorId
            };
            _db.OrderStatusHistories.Add(history);
            await _db.SaveChangesAsync();

            // Link idempotency key record to the order if provided
            if (keyRecord != null)
            {
                keyRecord.OrderId = order.Id;
                await _db.SaveChangesAsync();
            }

            await tx.CommitAsync();

            // Determine CustomerRole for the newly created order
            string? newOrderCustomerRole = null;
            if (customer == null)
            {
                newOrderCustomerRole = "Guest";
            }
            else if (customer.ApplicationUser != null)
            {
                var newOrderRoles = await _userManager.GetRolesAsync(customer.ApplicationUser);
                newOrderCustomerRole = newOrderRoles.FirstOrDefault() ?? "User";
            }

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
                StatusHistory = new List<OrderStatusHistoryDTO>
                {
                    new OrderStatusHistoryDTO { Status = order.Status, ChangedAt = history.ChangedAt }
                },
                CustomerRole = newOrderCustomerRole,
                RefundSummary = ComputeRefundSummaryForNewOrder(order)
            };

            // Audit
            var userIdForAudit = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            await _audit.LogAsync("Order", "Create", userIdForAudit);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userIdForAudit,
                Action = "OrderCreated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = order.Id, TotalAmount = order.TotalAmount, PaymentMethod = order.PaymentMethod.ToString() })
            });

            // Enqueue an outbox message for this order.  This allows other
            // systems (e.g., email notification, analytics) to react to the
            // order creation without coupling to the request handler.  The
            // payload contains the order id; additional details can be
            // included as needed.  The actual publishing is handled by the
            // OutboxPublisherHostedService.
            var outboxMessage = new OutboxMessage
            {
                Type = "OrderCreated",
                Payload = System.Text.Json.JsonSerializer.Serialize(new { OrderId = order.Id })
            };

            _db.OutboxMessages.Add(outboxMessage);
            await _db.SaveChangesAsync();

            // Send order confirmation email
            try
            {
                var customerEmail = order.ContactEmail ?? customer?.Email;
                if (!string.IsNullOrEmpty(customerEmail))
                {
                    await _emailService.SendOrderConfirmationAsync(customerEmail, order, customer!);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send order confirmation email for order {OrderId}", order.Id);
                // Don't fail the order creation if email fails
            }

            return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, dto);
        }

        // GET: api/v{version}/orders
        [HttpGet]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<ActionResult<IEnumerable<OrderDTO>>> GetAllOrders()
        {
            // Retrieve basic order information with Customer -> ApplicationUser for role lookup
            var orderEntities = await _db.Orders
                .Include(o => o.ShippingAddress)
                .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.SelectedOptions)
                .Include(o => o.Customer)
                    .ThenInclude(c => c!.ApplicationUser)
                .Include(o => o.PaymentTransactions)
                .ToListAsync();

            // Batch-fetch roles for all customers with ApplicationUsers
            var applicationUserIds = orderEntities
                .Where(o => o.Customer?.ApplicationUser != null)
                .Select(o => o.Customer!.ApplicationUserId)
                .Distinct()
                .ToList();

            var userRolesLookup = new Dictionary<string, string>();
            if (applicationUserIds.Count > 0)
            {
                foreach (var appUserId in applicationUserIds)
                {
                    var appUser = orderEntities
                        .Where(o => o.Customer?.ApplicationUserId == appUserId)
                        .Select(o => o.Customer!.ApplicationUser)
                        .FirstOrDefault();
                    if (appUser != null)
                    {
                        var roles = await _userManager.GetRolesAsync(appUser);
                        userRolesLookup[appUserId] = roles.FirstOrDefault() ?? "User";
                    }
                }
            }

            // Preload status history for all orders to avoid N+1 queries
            var orderIds = orderEntities.Select(o => o.Id).ToList();
            var histories = await _db.OrderStatusHistories
                .Where(h => orderIds.Contains(h.OrderId))
                .OrderBy(h => h.ChangedAt)
                .ToListAsync();
            var historyLookup = histories.GroupBy(h => h.OrderId)
                                         .ToDictionary(g => g.Key, g => g.ToList());

            // Bulk fetch refund summaries to avoid N+1 queries
            var orderInfoForRefunds = orderEntities.ToDictionary(
                o => o.Id,
                o => (o.PaymentMethod, o.IsPaid, o.TotalAmount));
            var refundSummaries = await GetRefundSummariesAsync(orderIds, orderInfoForRefunds);

            // Map to DTO with CustomerRole
            var orders = orderEntities.Select(o =>
            {
                string? customerRole = null;
                if (o.CustomerId == null)
                {
                    customerRole = "Guest";
                }
                else if (o.Customer?.ApplicationUserId != null && 
                         userRolesLookup.TryGetValue(o.Customer.ApplicationUserId, out var role))
                {
                    customerRole = role;
                }

                var dto = new OrderDTO
                {
                    Id = o.Id,
                    CustomerId = o.CustomerId,
                    OrderDate = o.OrderDate,
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    ShippingAddress = new ShippingAddressDTO
                    {
                        Governorate = o.ShippingAddress.Governorate,
                        Area = o.ShippingAddress.Area,
                        Block = o.ShippingAddress.Block,
                        Street = o.ShippingAddress.Street,
                        HouseNumber = o.ShippingAddress.HouseNumber,
                        AdditionalDetails = o.ShippingAddress.AdditionalDetails
                    },
                    OrderItems = o.OrderItems.Select(oi => new OrderItemDTO
                    {
                        ProductId = oi.ProductId,
                        Quantity = oi.Quantity,
                        SelectedOptionIds = oi.SelectedOptions.Select(so => so.OptionId).ToList(),
                        Price = oi.Price
                    }).ToList(),
                    PaymentMethod = o.PaymentMethod,
                    IsPaid = o.IsPaid,
                    Note = o.Note,
                    ContactName = o.ContactName,
                    ContactEmail = o.ContactEmail,
                    ContactPhone = o.ContactPhone,
                    RequestedDeliveryDate = o.RequestedDeliveryDate,
                    StatusHistory = historyLookup.TryGetValue(o.Id, out var list)
                        ? list.Select(h => new OrderStatusHistoryDTO { Status = h.Status, ChangedAt = h.ChangedAt }).ToList()
                        : new List<OrderStatusHistoryDTO>(),
                    CustomerRole = customerRole,
                    RefundSummary = refundSummaries.GetValueOrDefault(o.Id),
                    PaymentTransactions = o.PaymentTransactions?
                        .OrderByDescending(t => t.AttemptNumber)
                        .Select(t => new PaymentTransactionDTO
                        {
                            Id = t.Id,
                            OrderId = t.OrderId,
                            ProviderTransactionId = t.ProviderTransactionId,
                            AttemptNumber = t.AttemptNumber,
                            Amount = t.Amount,
                            Status = t.Status.ToString(),
                            FailureCode = t.FailureCode,
                            FailureMessage = t.FailureMessage,
                            CreatedAt = t.CreatedAt,
                            UpdatedAt = t.UpdatedAt
                        }).ToList()
                };
                return dto;
            }).ToList();

            // Attach delivery assignment information if available
            var assignmentsForList = await _db.DeliveryAssignments
                .Where(a => orderIds.Contains(a.OrderId))
                .Include(a => a.DeliveryAgent)
                .ToListAsync();
            var assignmentLookupForList = assignmentsForList.ToDictionary(a => a.OrderId, a => a);
            foreach (var dto in orders)
            {
                if (assignmentLookupForList.TryGetValue(dto.Id, out var assignment))
                {
                    dto.DeliveryAssignment = assignment.ToDTO();
                }
            }

            return Ok(orders);
        }

        // GET: api/v{version}/orders/my-orders
        [HttpGet("my-orders")]
        [Authorize]
        public async Task<ActionResult<IEnumerable<OrderDTO>>> GetMyOrders()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var customer = await _db.Customers
                .Include(c => c.ApplicationUser)
                .FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null)
            {
                return NotFound("Customer not found.");
            }

            // Get the current user's role for CustomerRole field
            var currentUserRoles = await _userManager.GetRolesAsync(customer.ApplicationUser);
            var currentUserRole = currentUserRoles.FirstOrDefault() ?? "User";

            // Retrieve the current customer's orders
            var orderEntities = await _db.Orders
                .Where(o => o.CustomerId == customer.Id)
                .Include(o => o.ShippingAddress)
                .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.SelectedOptions)
                .ToListAsync();

            // Preload status history for these orders
            var orderIds = orderEntities.Select(o => o.Id).ToList();
            var histories = await _db.OrderStatusHistories
                .Where(h => orderIds.Contains(h.OrderId))
                .OrderBy(h => h.ChangedAt)
                .ToListAsync();
            var historyLookup = histories.GroupBy(h => h.OrderId)
                                         .ToDictionary(g => g.Key, g => g.ToList());

            // Bulk fetch refund summaries to avoid N+1 queries
            var myOrderInfoForRefunds = orderEntities.ToDictionary(
                o => o.Id,
                o => (o.PaymentMethod, o.IsPaid, o.TotalAmount));
            var myRefundSummaries = await GetRefundSummariesAsync(orderIds, myOrderInfoForRefunds);

            // Map to DTOs
            var orders = orderEntities.Select(o =>
            {
                var dto = new OrderDTO
                {
                    Id = o.Id,
                    CustomerId = o.CustomerId,
                    OrderDate = o.OrderDate,
                    Subtotal = o.Subtotal,
                    DeliveryFee = o.DeliveryFee,
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    ShippingAddress = new ShippingAddressDTO
                    {
                        Governorate = o.ShippingAddress.Governorate,
                        Area = o.ShippingAddress.Area,
                        Block = o.ShippingAddress.Block,
                        Street = o.ShippingAddress.Street,
                        HouseNumber = o.ShippingAddress.HouseNumber,
                        AdditionalDetails = o.ShippingAddress.AdditionalDetails
                    },
                    OrderItems = o.OrderItems.Select(oi => new OrderItemDTO
                    {
                        ProductId = oi.ProductId,
                        Quantity = oi.Quantity,
                        SelectedOptionIds = oi.SelectedOptions.Select(so => so.OptionId).ToList(),
                        Price = oi.Price
                    }).ToList(),
                    PaymentMethod = o.PaymentMethod,
                    IsPaid = o.IsPaid,
                    Note = o.Note,
                    ContactName = o.ContactName,
                    ContactEmail = o.ContactEmail,
                    ContactPhone = o.ContactPhone,
                    RequestedDeliveryDate = o.RequestedDeliveryDate,
                    StatusHistory = historyLookup.TryGetValue(o.Id, out var list)
                        ? list.Select(h => new OrderStatusHistoryDTO { Status = h.Status, ChangedAt = h.ChangedAt }).ToList()
                        : new List<OrderStatusHistoryDTO>(),
                    CustomerRole = currentUserRole,
                    RefundSummary = myRefundSummaries.GetValueOrDefault(o.Id)
                };
                return dto;
            }).ToList();

            // Attach delivery assignment information if available
            var assignments = await _db.DeliveryAssignments
                .Where(a => orderIds.Contains(a.OrderId))
                .Include(a => a.DeliveryAgent)
                .ToListAsync();
            var assignmentLookup = assignments.ToDictionary(a => a.OrderId, a => a);
            foreach (var dto in orders)
            {
                if (assignmentLookup.TryGetValue(dto.Id, out var assignment))
                {
                    dto.DeliveryAssignment = assignment.ToDTO();
                }
            }

            return Ok(orders);
        }

        // GET: api/v{version}/orders/{id}
        [HttpGet("{id}")]
        [Authorize]
        public async Task<ActionResult<OrderDTO>> GetOrder(int id)
        {
            var order = await _db.Orders
                .Include(o => o.ShippingAddress)
                .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.SelectedOptions)
                .Include(o => o.Customer)
                    .ThenInclude(c => c!.ApplicationUser)
                .Include(o => o.PaymentTransactions)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            
            // Check ownership or elevated permissions via policy (not role checks)
            var canManageOrders = (await _authorization.AuthorizeAsync(User, null, "CanManageOrders")).Succeeded;
            
            // User must either own the order OR have CanManageOrders permission
            bool isOwner = customer != null && order.CustomerId == customer.Id;
            if (!isOwner && !canManageOrders)
            {
                return Forbid();
            }

            // Determine CustomerRole
            string? customerRole = null;
            if (order.CustomerId == null)
            {
                customerRole = "Guest";
            }
            else if (order.Customer?.ApplicationUser != null)
            {
                var roles = await _userManager.GetRolesAsync(order.Customer.ApplicationUser);
                customerRole = roles.FirstOrDefault() ?? "User";
            }

            // Load status history for this order
            // If the user isn’t elevated, they must have a customer record and own the order
            // Load status history for this order
            var historyEntries = await _db.OrderStatusHistories
                .Where(h => h.OrderId == order.Id)
                .OrderBy(h => h.ChangedAt)
                .ToListAsync();

            // Fetch refund summary for this single order
            var singleOrderIds = new List<int> { order.Id };
            var singleOrderInfo = new Dictionary<int, (PaymentMethod Method, bool IsPaid, decimal TotalAmount)>
            {
                { order.Id, (order.PaymentMethod, order.IsPaid, order.TotalAmount) }
            };
            var singleRefundSummaries = await GetRefundSummariesAsync(singleOrderIds, singleOrderInfo);

            var orderDto = new OrderDTO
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
                StatusHistory = historyEntries.Select(h => new OrderStatusHistoryDTO { Status = h.Status, ChangedAt = h.ChangedAt }).ToList(),
                CustomerRole = customerRole,
                RefundSummary = singleRefundSummaries.GetValueOrDefault(order.Id),
                PaymentTransactions = order.PaymentTransactions?
                    .OrderByDescending(t => t.AttemptNumber)
                    .Select(t => new PaymentTransactionDTO
                    {
                        Id = t.Id,
                        OrderId = t.OrderId,
                        ProviderTransactionId = t.ProviderTransactionId,
                        AttemptNumber = t.AttemptNumber,
                        Amount = t.Amount,
                        Status = t.Status.ToString(),
                        FailureCode = t.FailureCode,
                        FailureMessage = t.FailureMessage,
                        CreatedAt = t.CreatedAt,
                        UpdatedAt = t.UpdatedAt
                    }).ToList()
            };

            // Attach delivery assignment information if available
            var assignment = await _db.DeliveryAssignments
                .Where(a => a.OrderId == order.Id)
                .Include(a => a.DeliveryAgent)
                .FirstOrDefaultAsync();
            if (assignment != null)
            {
                orderDto.DeliveryAssignment = assignment.ToDTO();
            }

            return Ok(orderDto);
        }

        // PATCH: api/v{version}/orders/{id}/status
        /// <summary>
        /// Update the status of an order.  Validates the requested state transition
        /// against a simple workflow to prevent invalid transitions (e.g., moving
        /// backward).  Only users satisfying the CanManageOrders policy may change
        /// order statuses.
        /// </summary>
        [HttpPatch("{id}/status")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<IActionResult> UpdateOrderStatus(int id, [FromBody] OrderStatus status, [FromQuery] string? cancellationReason = null)
        {
            var order = await _db.Orders
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == id);
            if (order == null)
            {
                return NotFound();
            }

            // Define allowed transitions
            bool IsValidTransition(OrderStatus current, OrderStatus requested)
            {
                return current switch
                {
                    OrderStatus.Pending => requested == OrderStatus.Processing || requested == OrderStatus.Cancelled,
                    OrderStatus.Processing => requested == OrderStatus.PickedUp || requested == OrderStatus.Cancelled,
                    OrderStatus.PickedUp => requested == OrderStatus.Delivered || requested == OrderStatus.Cancelled,
                    OrderStatus.Delivered => false,
                    OrderStatus.Cancelled => false,
                    _ => false
                };
            }

            if (!IsValidTransition(order.Status, status))
            {
                return BadRequest(new { Message = $"Invalid status transition from {order.Status} to {status}." });
            }

            // Update status and record history
            order.Status = status;
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                Status = status,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = userId
            });
            await _db.SaveChangesAsync();

            // Audit log for administrative tracking
            await _audit.LogAsync("Order", $"StatusUpdated:{status}", userId);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = userId,
                Action = "OrderStatusUpdated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = id, NewStatus = status.ToString() })
            });

            // Send order status update email
            try
            {
                var customerEmail = order.ContactEmail ?? order.Customer?.Email;
                if (!string.IsNullOrEmpty(customerEmail))
                {
                    await _emailService.SendOrderStatusUpdateAsync(customerEmail, order, status, cancellationReason);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send status update email for order {OrderId}", order.Id);
            }

            return NoContent();
        }

        // DELETE: api/v{version}/orders/{id}
        /// <summary>
        /// Cancel an order.  Rather than deleting the order, this operation marks the
        /// order as Cancelled so that the history is retained.  Orders that are
        /// already delivered cannot be cancelled.  Only users with CanManageOrders
        /// may perform this action.
        /// </summary>
        [HttpDelete("{id}")]
        [Authorize(Policy = "CanManageOrders")]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var order = await _db.Orders.FindAsync(id);
            if (order == null)
            {
                return NotFound();
            }
            if (order.Status == OrderStatus.Delivered)
            {
                return BadRequest(new { Message = "Delivered orders cannot be cancelled." });
            }
            // Mark cancelled and record history
            order.Status = OrderStatus.Cancelled;
            var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                Status = OrderStatus.Cancelled,
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = uid
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync("Order", "Cancelled", uid);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = uid,
                Action = "OrderCancelled",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { OrderId = id })
            });

            return NoContent();
        }
    }
}
