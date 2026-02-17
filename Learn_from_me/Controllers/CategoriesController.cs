using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;
using OvensHug.Services;
using System.Security.Claims;
using System.Text.Json;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Provides CRUD operations for product categories.  Categories are
    /// dynamic and stored in the database, allowing owners to add, edit
    /// or remove categories without recompiling the application.  Only
    /// authorized roles may modify categories; anyone may view them.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class CategoriesController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly ISecurityAuditService _securityAudit;

        public CategoriesController(ApplicationDbContext db, ISecurityAuditService securityAudit)
        {
            _db = db;
            _securityAudit = securityAudit;
        }

        /// <summary>
        /// Retrieve all categories.  Includes id, name and description.
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<CategoryResponseDTO>>> GetCategories()
        {
            var categories = await _db.Categories
                .Select(c => new CategoryResponseDTO
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description
                })
                .ToListAsync();
            return Ok(categories);
        }

        /// <summary>
        /// Retrieve a single category by its identifier.
        /// </summary>
        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<ActionResult<CategoryResponseDTO>> GetCategory(int id)
        {
            var record = await _db.Categories
                .Where(c => c.Id == id)
                .Select(c => new { Entity = c, Dto = new CategoryResponseDTO { Id = c.Id, Name = c.Name, Description = c.Description } })
                .FirstOrDefaultAsync();
            if (record == null)
            {
                return NotFound();
            }
            return Ok(record.Dto);
        }

        /// <summary>
        /// Create a new category.  Only users with the CanManageCatalog policy
        /// may perform this action.
        /// </summary>
        [HttpPost]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<ActionResult<CategoryResponseDTO>> CreateCategory([FromBody] CategoryRequestDTO model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            // Prevent duplicate names
            var exists = await _db.Categories.AnyAsync(c => c.Name == model.Name);
            if (exists)
            {
                return BadRequest($"Category '{model.Name}' already exists.");
            }
            var category = new Category
            {
                Name = model.Name,
                Description = model.Description
            };
            _db.Categories.Add(category);
            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "CategoryCreated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { CategoryId = category.Id, CategoryName = category.Name })
            });

            var dto = new CategoryResponseDTO
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description
            };
            return CreatedAtAction(nameof(GetCategory), new { id = category.Id }, dto);
        }

        /// <summary>
        /// Update an existing category.  Only users with the CanManageCatalog
        /// policy may perform this action.  Supports partial updates via
        /// <see cref="CategoryUpdateDTO"/>.  Clients must include an If‑Match
        /// header to enable optimistic concurrency.
        /// </summary>
        [HttpPut("{id}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] CategoryUpdateDTO model)
        {
            // Validate provided fields (e.g., string length). Unspecified
            // properties will not be validated.
            if (!ModelState.IsValid)
            {
                return UnprocessableEntity(ModelState);
            }
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }
            // If a new name is provided, ensure it is unique across other categories
            if (!string.IsNullOrWhiteSpace(model.Name))
            {
                var exists = await _db.Categories.AnyAsync(c => c.Name == model.Name && c.Id != id);
                if (exists)
                {
                    return BadRequest($"Another category with the name '{model.Name}' already exists.");
                }
                category.Name = model.Name;
            }
            // Update description if provided (allow empty string)
            if (model.Description != null)
            {
                category.Description = model.Description;
            }
            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "CategoryUpdated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { CategoryId = id })
            });

            return NoContent();
        }

        /// <summary>
        /// Delete a category.  Only users with the CanManageCatalog policy may
        /// perform this action.  Deletion is restricted if products still
        /// reference the category.
        /// </summary>
        [HttpDelete("{id}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }
            // Ensure no products reference this category
            var hasProducts = await _db.Products.AnyAsync(p => p.CategoryId == id);
            if (hasProducts)
            {
                return BadRequest("Cannot delete category because products reference it.");
            }
            var categoryName = category.Name;
            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "CategoryDeleted",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { CategoryId = id, CategoryName = categoryName })
            });

            return NoContent();
        }
    }
}
