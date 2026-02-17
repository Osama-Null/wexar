using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Manages the address book for authenticated users.  Users may store
    /// multiple addresses, each with a separate phone number, and perform
    /// CRUD operations on them.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [Authorize]
    public class AddressesController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public AddressesController(ApplicationDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Returns all saved addresses for the current user.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<AddressResponseDTO>>> GetAddresses()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null) return NotFound("Customer not found.");
            var addresses = await _db.Addresses
                .Where(a => a.CustomerId == customer.Id)
                .Select(a => new AddressResponseDTO
                {
                    Id = a.Id,
                    Governorate = a.Governorate,
                    Area = a.Area,
                    Block = a.Block,
                    Street = a.Street,
                    HouseNumber = a.HouseNumber,
                    AdditionalDetails = a.AdditionalDetails,
                    PhoneNumber = a.PhoneNumber
                }).ToListAsync();
            return Ok(addresses);
        }

        /// <summary>
        /// Create a new address for the current user.
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<AddressResponseDTO>> CreateAddress([FromBody] AddressRequestDTO dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null) return NotFound("Customer not found.");
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }
            var address = new Address
            {
                CustomerId = customer.Id,
                Governorate = dto.Governorate,
                Area = dto.Area,
                Block = dto.Block,
                Street = dto.Street,
                HouseNumber = dto.HouseNumber,
                AdditionalDetails = dto.AdditionalDetails,
                PhoneNumber = dto.PhoneNumber
            };
            _db.Addresses.Add(address);
            await _db.SaveChangesAsync();
            var response = new AddressResponseDTO
            {
                Id = address.Id,
                Governorate = address.Governorate,
                Area = address.Area,
                Block = address.Block,
                Street = address.Street,
                HouseNumber = address.HouseNumber,
                AdditionalDetails = address.AdditionalDetails,
                PhoneNumber = address.PhoneNumber
            };
            return CreatedAtAction(nameof(GetAddress), new { id = address.Id }, response);
        }

        /// <summary>
        /// Retrieve a specific address by id.  Only the owner may access this address.
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<AddressResponseDTO>> GetAddress(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null) return NotFound("Customer not found.");
            var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.CustomerId == customer.Id);
            if (address == null) return NotFound();
            var dto = new AddressResponseDTO
            {
                Id = address.Id,
                Governorate = address.Governorate,
                Area = address.Area,
                Block = address.Block,
                Street = address.Street,
                HouseNumber = address.HouseNumber,
                AdditionalDetails = address.AdditionalDetails,
                PhoneNumber = address.PhoneNumber
            };
            return Ok(dto);
        }

        /// <summary>
        /// Update an existing address.  Only the owner may modify it.  This
        /// endpoint supports partial updates; only fields provided in the
        /// payload will be changed.  Unspecified fields remain unchanged.
        /// </summary>
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateAddress(int id, [FromBody] AddressUpdateDTO dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null) return NotFound("Customer not found.");
            var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.CustomerId == customer.Id);
            if (address == null) return NotFound();
            // Validate model state for provided values only
            if (!ModelState.IsValid) return UnprocessableEntity(ModelState);
            // Apply updates only for non-null properties
            if (dto.Governorate != null) address.Governorate = dto.Governorate;
            if (dto.Area != null) address.Area = dto.Area;
            if (dto.Block != null) address.Block = dto.Block;
            if (dto.Street != null) address.Street = dto.Street;
            if (dto.HouseNumber != null) address.HouseNumber = dto.HouseNumber;
            if (dto.AdditionalDetails != null) address.AdditionalDetails = dto.AdditionalDetails;
            if (dto.PhoneNumber != null) address.PhoneNumber = dto.PhoneNumber;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// Delete an address.  Only the owner may remove it.
        /// </summary>
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteAddress(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == userId);
            if (customer == null) return NotFound("Customer not found.");
            var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.CustomerId == customer.Id);
            if (address == null) return NotFound();
            _db.Addresses.Remove(address);
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }
}
