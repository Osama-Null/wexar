using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.DTOs.Shared;
using OvensHug.Models;
using OvensHug.Services;
using Microsoft.EntityFrameworkCore;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Handles creation and retrieval of shopping carts.  Carts allow both guests
    /// and authenticated users to accumulate items prior to checkout.  Authenticated
    /// carts are tied to a customer whereas guest carts are anonymous.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class CartController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly OptionValidationService _optionValidation;

        public CartController(ApplicationDbContext db, OptionValidationService optionValidation)
        {
            _db = db;
            _optionValidation = optionValidation;
        }

        /// <summary>
        /// Create a new cart or update an existing cart with the provided items.  If
        /// CartId is omitted, a new cart will be created and returned.  Authenticated
        /// users will have their carts linked to their customer record.  Guests will
        /// receive a cart that is not associated with a customer.
        /// </summary>
        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult<CartDTO>> UpsertCart([FromBody] CartUpdateDTO model)
        {
            if (model.Items == null || model.Items.Count == 0)
            {
                return BadRequest(new { Message = "Cart items cannot be empty." });
            }

            // Determine current customer if authenticated
            Customer? customer = null;
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
                    if (customer == null)
                    {
                        return NotFound("Customer not found.");
                    }
                }
            }

            Cart? cart = null;
            if (model.CartId.HasValue)
            {
                cart = await _db.Carts
                    .Include(c => c.CartItems)
                        .ThenInclude(ci => ci.SelectedOptions)
                    .FirstOrDefaultAsync(c => c.Id == model.CartId.Value);
                if (cart == null)
                {
                    return NotFound();
                }
                // Ensure the cart belongs to the current customer (or is anonymous)
                if (customer != null && cart.CustomerId != null && cart.CustomerId != customer.Id)
                {
                    return Forbid();
                }
            }

            if (cart == null)
            {
                cart = new Cart
                {
                    CustomerId = customer?.Id
                };
                _db.Carts.Add(cart);
                await _db.SaveChangesAsync();
            }

            // Remove existing items and their options to simplify update semantics
            var existingItems = await _db.CartItems
                .Include(ci => ci.SelectedOptions)
                .Where(ci => ci.CartId == cart.Id)
                .ToListAsync();
            if (existingItems.Any())
            {
                foreach (var item in existingItems)
                {
                    _db.CartItemOptions.RemoveRange(item.SelectedOptions);
                }
                _db.CartItems.RemoveRange(existingItems);
            }

            // Validate and add new items
            foreach (var item in model.Items)
            {
                if (item.Quantity <= 0)
                {
                    return BadRequest(new { Message = "Quantity must be greater than zero." });
                }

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

                // Create cart item with selected options
                var cartItem = new CartItem
                {
                    CartId = cart.Id,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity
                };
                _db.CartItems.Add(cartItem);
                await _db.SaveChangesAsync(); // Need to save to get CartItem.Id

                // Add selected options
                foreach (var optionId in item.SelectedOptionIds.Distinct())
                {
                    _db.CartItemOptions.Add(new CartItemOption
                    {
                        CartItemId = cartItem.Id,
                        OptionId = optionId
                    });
                }
            }

            await _db.SaveChangesAsync();

            // Build response DTO
            var dto = new CartDTO
            {
                Id = cart.Id,
                CustomerId = cart.CustomerId,
                CreatedAt = cart.CreatedAt,
                Items = model.Items.ToList()
            };
            return Ok(dto);
        }

        /// <summary>
        /// Retrieve a cart by its identifier.  Anyone with the cart ID can view the
        /// contents.  Authenticated users may only view their own carts or anonymous
        /// carts.  If the cart does not exist, 404 is returned.
        /// </summary>
        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<ActionResult<CartDTO>> GetCart(Guid id)
        {
            var cart = await _db.Carts
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.SelectedOptions)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (cart == null)
            {
                return NotFound();
            }

            // If authenticated, ensure the cart belongs to the user or is anonymous
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
                    if (customer != null && cart.CustomerId != null && cart.CustomerId != customer.Id)
                    {
                        return Forbid();
                    }
                }
            }

            var dto = new CartDTO
            {
                Id = cart.Id,
                CustomerId = cart.CustomerId,
                CreatedAt = cart.CreatedAt,
                Items = cart.CartItems.Select(ci => new CartItemDTO
                {
                    ProductId = ci.ProductId,
                    Quantity = ci.Quantity,
                    SelectedOptionIds = ci.SelectedOptions.Select(o => o.OptionId).ToList()
                }).ToList()
            };
            return Ok(dto);
        }
    }
}
