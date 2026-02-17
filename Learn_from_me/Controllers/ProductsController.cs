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
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IProductCacheService _cache;
        private readonly IAuthorizationService _authorization;
        private readonly ILogger<ProductsController> _logger;
        private readonly ISecurityAuditService _securityAudit;
        private readonly IImageSigningService _imageSigning;
        private readonly IR2StorageService _r2Storage;

        public ProductsController(
            ApplicationDbContext db,
            IProductCacheService cache,
            IAuthorizationService authorization,
            ILogger<ProductsController> logger,
            ISecurityAuditService securityAudit,
            IImageSigningService imageSigning,
            IR2StorageService r2Storage)
        {
            _db = db;
            _cache = cache;
            _authorization = authorization;
            _logger = logger;
            _securityAudit = securityAudit;
            _imageSigning = imageSigning;
            _r2Storage = r2Storage;
        }

        // GET: api/v{version}/products
        // Public users: only in-stock items
        // Staff (CanManageAll or CanManageCatalog): all items including out-of-stock
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<ProductDTO>>> GetProducts(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            pageNumber = pageNumber < 1 ? 1 : pageNumber;
            pageSize = pageSize <= 0 ? 10 : pageSize;
            pageSize = pageSize > 50 ? 50 : pageSize;

            var isAuthenticated = User?.Identity?.IsAuthenticated ?? false;
            var canManageAll = isAuthenticated
                && (await _authorization.AuthorizeAsync(User, null, "CanManageAll")).Succeeded;
            var canManageCatalog = !canManageAll && isAuthenticated
                && (await _authorization.AuthorizeAsync(User, null, "CanManageCatalog")).Succeeded;
            var isStaff = canManageAll || canManageCatalog;

            var cacheKey = isStaff
                ? $"products_all_{pageNumber}_{pageSize}"
                : $"products_{pageNumber}_{pageSize}";

            if (_cache.TryGet(cacheKey, out IEnumerable<ProductDTO>? cached))
                return Ok(cached);

            IQueryable<Product> query = _db.Products
                .Include(p => p.Category)
                .Include(p => p.ProductImages)
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options);

            if (!isStaff)
                query = query.Where(p => p.InStock);

            var entities = await query
                .OrderBy(p => p.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var items = entities.Select(p => MapToProductDTO(p, isStaff)).ToList();

            _cache.Set(cacheKey, items, TimeSpan.FromMinutes(5));

            return Ok(items);
        }

        // GET: api/v{version}/products/{id}
        // Public users are denied an out-of-stock product by returning 404.
        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<ActionResult<ProductDTO>> GetProduct(int id)
        {
            var isAuthenticated = User?.Identity?.IsAuthenticated ?? false;
            var canManageAll = isAuthenticated
                && (await _authorization.AuthorizeAsync(User, null, "CanManageAll")).Succeeded;
            var canManageCatalog = !canManageAll && isAuthenticated
                && (await _authorization.AuthorizeAsync(User, null, "CanManageCatalog")).Succeeded;
            var isStaff = canManageAll || canManageCatalog;

            var entity = await _db.Products
                .Include(p => p.Category)
                .Include(p => p.ProductImages)
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (entity == null)
                return NotFound();

            if (!isStaff && !entity.InStock)
                return NotFound(); // hide OOS from public

            var dto = MapToProductDTO(entity, isStaff);
            return Ok(dto);
        }

        // POST: api/v{version}/products (application/json)
        [HttpPost]
        [Authorize(Policy = "CanManageCatalog")]
        [Consumes("application/json")]
        public async Task<ActionResult<ProductDTO>> CreateProduct([FromBody] ProductInputDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            Category? category = null;
            if (model.CategoryId.HasValue)
            {
                category = await _db.Categories.FindAsync(model.CategoryId.Value);
                if (category == null)
                    return BadRequest($"Category with ID {model.CategoryId.Value} not found.");
            }

            var product = new Product
            {
                Name = model.Name,
                Description = model.Description,
                InStock = model.InStock
            };
            if (model.CategoryId.HasValue)
                product.CategoryId = model.CategoryId.Value;

            // Handle multiple OptionGroups (new API) or single OptionGroup (legacy)
#pragma warning disable CS0618 // Intentionally accessing obsolete OptionGroup for backward compatibility
            var inputGroups = model.OptionGroups ?? (model.OptionGroup != null ? new List<OptionGroupInputDTO> { model.OptionGroup } : null);
#pragma warning restore CS0618

            // Validate: must have at least one option group
            if (inputGroups == null || inputGroups.Count == 0)
            {
                return BadRequest(new { Message = "Product must have at least one option group." });
            }

            // Validate: must have at least one required option group
            if (!inputGroups.Any(g => g.IsRequired))
            {
                return BadRequest(new { Message = "Product must have at least one required option group." });
            }

            // Validate: must have at least one option with price > 0
            var hasValidPricing = inputGroups.Any(g => g.Options.Any(o => o.Price > 0));
            if (!hasValidPricing)
            {
                return BadRequest(new { Message = "Product must have at least one option with a price greater than 0 KWD." });
            }

            foreach (var g in inputGroups)
            {
                var group = new OptionGroup
                {
                    Name = string.IsNullOrWhiteSpace(g.Name) ? "Variant" : g.Name.Trim(),
                    IsRequired = g.IsRequired
                };
                foreach (var o in g.Options)
                    group.Options.Add(new Option { Name = o.Name, Price = o.Price });
                product.OptionGroups.Add(group);
            }

            _db.Products.Add(product);
            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            var dto = MapToProductDTO(product, canViewAll: true);

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "ProductCreated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = product.Id, ProductName = product.Name })
            });

            return CreatedAtAction(nameof(GetProduct), new { id = product.Id, version = RouteData.Values["version"] }, dto);
        }

        // PUT: api/v{version}/products/{id} (application/json)
        [HttpPut("{id}")]
        [Authorize(Policy = "CanManageCatalog")]
        [Consumes("application/json")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] ProductUpdateDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var product = await _db.Products
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null) return NotFound();

            if (model.CategoryId.HasValue)
            {
                if (model.CategoryId.Value == 0)
                    product.CategoryId = null;
                else
                {
                    var category = await _db.Categories.FindAsync(model.CategoryId.Value);
                    if (category == null)
                        return BadRequest($"Category with ID {model.CategoryId.Value} not found.");
                    product.CategoryId = model.CategoryId.Value;
                }
            }

            if (model.Name is not null) product.Name = model.Name;
            if (model.Description is not null) product.Description = model.Description;
            if (model.InStock.HasValue) product.InStock = model.InStock.Value;

            // Handle multiple OptionGroups (new API) or single OptionGroup (legacy)
#pragma warning disable CS0618 // Intentionally accessing obsolete OptionGroup for backward compatibility
            var inputGroups = model.OptionGroups ?? (model.OptionGroup != null ? new List<OptionGroupInputDTO> { model.OptionGroup } : null);
#pragma warning restore CS0618

            if (inputGroups != null)
            {
                // Validate: must have at least one option group
                if (inputGroups.Count == 0)
                {
                    return BadRequest(new { Message = "Product must have at least one option group." });
                }

                // Validate: must have at least one required option group
                if (!inputGroups.Any(g => g.IsRequired))
                {
                    return BadRequest(new { Message = "Product must have at least one required option group." });
                }

                // Validate: must have at least one option with price > 0
                var hasValidPricing = inputGroups.Any(g => g.Options.Any(o => o.Price > 0));
                if (!hasValidPricing)
                {
                    return BadRequest(new { Message = "Product must have at least one option with a price greater than 0 KWD." });
                }

                var existingGroups = await _db.OptionGroups
                    .Where(g => g.ProductId == product.Id)
                    .Include(g => g.Options)
                    .ToListAsync();

                if (existingGroups.Any())
                {
                    var existingOptionIds = existingGroups
                        .SelectMany(g => g.Options)
                        .Select(o => o.Id)
                        .ToList();

                    // Remove any cart item options that reference these options
                    var cartItemOptions = await _db.CartItemOptions
                        .Where(cio => existingOptionIds.Contains(cio.OptionId))
                        .ToListAsync();
                    if (cartItemOptions.Any())
                        _db.CartItemOptions.RemoveRange(cartItemOptions);

                    // Remove any order item options that reference these options
                    var orderItemOptions = await _db.OrderItemOptions
                        .Where(oio => existingOptionIds.Contains(oio.OptionId))
                        .ToListAsync();
                    if (orderItemOptions.Any())
                        _db.OrderItemOptions.RemoveRange(orderItemOptions);

                    _db.OptionGroups.RemoveRange(existingGroups);
                }

                // Add all new groups
                foreach (var g in inputGroups)
                {
                    var group = new OptionGroup
                    {
                        ProductId = product.Id,
                        Name = string.IsNullOrWhiteSpace(g.Name) ? "Variant" : g.Name.Trim(),
                        IsRequired = g.IsRequired
                    };
                    foreach (var o in g.Options)
                        group.Options.Add(new Option { Name = o.Name, Price = o.Price });
                    product.OptionGroups.Add(group);
                }
            }

            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "ProductUpdated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = id })
            });

            return NoContent();
        }


        // DELETE: api/v{version}/products/{id}
        [HttpDelete("{id}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> DeleteProduct(int id, CancellationToken ct)
        {
            var product = await _db.Products
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.Id == id, ct);
            if (product == null)
                return NotFound();

            // Delete all images from R2 before removing product
            foreach (var img in product.ProductImages)
            {
                if (!string.IsNullOrEmpty(img.ImageKey))
                {
                    try
                    {
                        await _r2Storage.DeleteImageAsync(img.ImageKey, ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to delete image {ImageKey} from R2 during product deletion", img.ImageKey);
                    }
                }
            }

            var productName = product.Name;
            _db.Products.Remove(product);
            await _db.SaveChangesAsync(ct);

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "ProductDeleted",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = id, ProductName = productName })
            });

            return NoContent();
        }

        // ----- Option Groups CRUD -----

        /// <summary>
        /// Get all option groups for a product.
        /// </summary>
        [HttpGet("{productId}/option-groups")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<OptionGroupDTO>>> GetOptionGroups(int productId)
        {
            var product = await _db.Products
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
                return NotFound();

            var groups = product.OptionGroups
                .OrderBy(g => g.Id)
                .Select(g => new OptionGroupDTO
                {
                    Id = g.Id,
                    Name = g.Name,
                    IsRequired = g.IsRequired,
                    Options = g.Options.Select(o => new OptionDTO
                    {
                        Id = o.Id,
                        Name = o.Name,
                        Price = o.Price
                    }).ToList()
                })
                .ToList();

            return Ok(groups);
        }

        /// <summary>
        /// Create a new option group for a product.
        /// </summary>
        [HttpPost("{productId}/option-groups")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<ActionResult<OptionGroupDTO>> CreateOptionGroup(int productId, [FromBody] OptionGroupInputDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var product = await _db.Products
                .Include(p => p.OptionGroups)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
                return NotFound();

            var group = new OptionGroup
            {
                ProductId = productId,
                Name = string.IsNullOrWhiteSpace(model.Name) ? "Variant" : model.Name.Trim(),
                IsRequired = model.IsRequired
            };

            foreach (var o in model.Options)
                group.Options.Add(new Option { Name = o.Name, Price = o.Price });

            product.OptionGroups.Add(group);
            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            var dto = new OptionGroupDTO
            {
                Id = group.Id,
                Name = group.Name,
                IsRequired = group.IsRequired,
                Options = group.Options.Select(o => new OptionDTO
                {
                    Id = o.Id,
                    Name = o.Name,
                    Price = o.Price
                }).ToList()
            };

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "OptionGroupCreated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionGroupId = group.Id, OptionGroupName = group.Name })
            });

            return CreatedAtAction(nameof(GetOptionGroups), new { productId, version = RouteData.Values["version"] }, dto);
        }

        /// <summary>
        /// Update an option group's name or required status.
        /// </summary>
        [HttpPut("{productId}/option-groups/{groupId}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> UpdateOptionGroup(int productId, int groupId, [FromBody] OptionGroupUpdateDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var group = await _db.OptionGroups
                .FirstOrDefaultAsync(g => g.Id == groupId && g.ProductId == productId);

            if (group == null)
                return NotFound();

            if (model.Name != null)
                group.Name = model.Name.Trim();
            if (model.IsRequired.HasValue)
                group.IsRequired = model.IsRequired.Value;

            await _db.SaveChangesAsync();
            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "OptionGroupUpdated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionGroupId = groupId })
            });

            return NoContent();
        }

        /// <summary>
        /// Delete an option group and all its options.
        /// </summary>
        [HttpDelete("{productId}/option-groups/{groupId}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> DeleteOptionGroup(int productId, int groupId)
        {
            var group = await _db.OptionGroups
                .Include(g => g.Options)
                .FirstOrDefaultAsync(g => g.Id == groupId && g.ProductId == productId);

            if (group == null)
                return NotFound();

            // Remove any cart/order item options that reference this group's options
            var optionIds = group.Options.Select(o => o.Id).ToList();
            if (optionIds.Any())
            {
                var cartItemOptions = await _db.CartItemOptions
                    .Where(cio => optionIds.Contains(cio.OptionId))
                    .ToListAsync();
                if (cartItemOptions.Any())
                    _db.CartItemOptions.RemoveRange(cartItemOptions);

                var orderItemOptions = await _db.OrderItemOptions
                    .Where(oio => optionIds.Contains(oio.OptionId))
                    .ToListAsync();
                if (orderItemOptions.Any())
                    _db.OrderItemOptions.RemoveRange(orderItemOptions);
            }

            var groupName = group.Name;
            _db.OptionGroups.Remove(group);
            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "OptionGroupDeleted",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionGroupId = groupId, OptionGroupName = groupName })
            });

            return NoContent();
        }

        // ----- Options (within groups) CRUD -----

        /// <summary>
        /// Add an option to a specific option group.
        /// </summary>
        [HttpPost("{productId}/option-groups/{groupId}/options")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<ActionResult<OptionDTO>> CreateOptionInGroup(int productId, int groupId, [FromBody] OptionInputDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var group = await _db.OptionGroups
                .Include(g => g.Options)
                .FirstOrDefaultAsync(g => g.Id == groupId && g.ProductId == productId);

            if (group == null)
                return NotFound();

            var option = new Option { Name = model.Name, Price = model.Price };
            group.Options.Add(option);
            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "OptionCreated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionGroupId = groupId, OptionId = option.Id, OptionName = option.Name })
            });

            var dto = new OptionDTO { Id = option.Id, Name = option.Name, Price = option.Price };
            return CreatedAtAction(nameof(GetOptionGroups), new { productId, version = RouteData.Values["version"] }, dto);
        }

        // ----- Legacy Variants (Options) CRUD -----

        /// <summary>
        /// Create a new variant (option) for a product.
        /// Adds to the first group or creates a required "Variant" group if none exists.
        /// </summary>
        [HttpPost("{productId}/options")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<ActionResult<OptionDTO>> CreateVariant(int productId, [FromBody] OptionInputDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var product = await _db.Products
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
                return NotFound();

            var group = product.OptionGroups.FirstOrDefault();
            if (group == null)
            {
                group = new OptionGroup
                {
                    ProductId = productId,
                    Name = "Variant",
                    IsRequired = true
                };
                product.OptionGroups.Add(group);
            }

            var option = new Option { Name = model.Name, Price = model.Price };
            group.Options.Add(option);
            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "VariantCreated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionId = option.Id, OptionName = option.Name })
            });

            var dto = new OptionDTO { Id = option.Id, Name = option.Name, Price = option.Price };
            return CreatedAtAction(nameof(GetProduct), new { id = productId, version = RouteData.Values["version"] }, dto);
        }

        /// <summary>
        /// Update a variant (option) name and/or price.
        /// </summary>
        [HttpPut("{productId}/options/{optionId}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> UpdateVariant(int productId, int optionId, [FromBody] OptionUpdateDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);
            if (model.Name == null && !model.Price.HasValue)
                return BadRequest(new { Message = "At least one of Name or Price must be provided." });

            var product = await _db.Products
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
                return NotFound();

            var option = product.OptionGroups.SelectMany(g => g.Options).FirstOrDefault(o => o.Id == optionId);
            if (option == null)
                return NotFound();

            if (model.Name != null) option.Name = model.Name;
            if (model.Price.HasValue) option.Price = model.Price.Value;

            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "VariantUpdated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionId = optionId })
            });

            return NoContent();
        }

        /// <summary>
        /// Delete a variant (option) from a product.
        /// Removes the group if it becomes empty.
        /// </summary>
        [HttpDelete("{productId}/options/{optionId}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> DeleteVariant(int productId, int optionId)
        {
            var product = await _db.Products
                .Include(p => p.OptionGroups).ThenInclude(g => g.Options)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
                return NotFound();

            var group = product.OptionGroups.FirstOrDefault(g => g.Options.Any(o => o.Id == optionId));
            if (group == null)
                return NotFound();

            var option = group.Options.FirstOrDefault(o => o.Id == optionId);
            if (option == null)
                return NotFound();

            var optionName = option.Name;
            group.Options.Remove(option);
            if (!group.Options.Any())
            {
                product.OptionGroups.Remove(group);
                _db.OptionGroups.Remove(group);
            }

            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "VariantDeleted",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, OptionId = optionId, OptionName = optionName })
            });

            return NoContent();
        }

        // POST: api/v{version}/products/{id}/images (multipart/form-data)
        [HttpPost("{id}/images")]
        [Authorize(Policy = "CanManageCatalog")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<IEnumerable<string>>> UploadProductImages(
            int id,
            [FromForm] List<IFormFile> files,
            CancellationToken ct)
        {
            var product = await _db.Products
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.Id == id, ct);

            if (product == null)
                return NotFound();

            if (files is null || files.Count == 0)
                return BadRequest("At least one file is required.");

            var added = new List<string>();
            var errors = new List<string>();

            foreach (var file in files)
            {
                try
                {
                    var objectKey = await UploadImageToR2(file, id, ct);
                    if (objectKey != null)
                    {
                        product.ProductImages.Add(new ProductImage
                        {
                            ImageKey = objectKey,
                            Image = "r2"
                        });
                        added.Add(objectKey);
                    }
                }
                catch (InvalidOperationException ex)
                {
                    errors.Add($"{file.FileName}: {ex.Message}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error uploading file {FileName}", file.FileName);
                    errors.Add($"{file.FileName}: Upload failed");
                }
            }

            if (added.Count == 0 && errors.Count > 0)
                return BadRequest(new { Message = "All uploads failed", Errors = errors });

            // Seed legacy primary if empty
            if (string.IsNullOrEmpty(product.Image))
                product.Image = "r2";

            await _db.SaveChangesAsync(ct);

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "ProductImagesUploaded",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = id, ImagesCount = added.Count })
            });

            return Ok(added.Select(key => _imageSigning.GetSignedImageUrl(key)));
        }

        // DELETE: api/v{version}/products/{productId}/images/{imageId}
        [HttpDelete("{productId}/images/{imageId}")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> DeleteProductImage(int productId, int imageId, CancellationToken ct)
        {
            var product = await _db.Products
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.Id == productId, ct);
            if (product == null) return NotFound();

            var img = product.ProductImages.FirstOrDefault(pi => pi.Id == imageId);
            if (img == null) return NotFound();

            // Delete from R2 if ImageKey exists
            if (!string.IsNullOrEmpty(img.ImageKey))
            {
                try
                {
                    await _r2Storage.DeleteImageAsync(img.ImageKey, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to delete image {ImageKey} from R2", img.ImageKey);
                }
            }

            _db.ProductImages.Remove(img);
            await _db.SaveChangesAsync(ct);

            // If primary was deleted, re-point legacy Image
            if (product.Image == img.Image)
            {
                product.Image = product.ProductImages.OrderBy(pi => pi.Id)
                                                     .Select(pi => pi.Image)
                                                     .FirstOrDefault();
                await _db.SaveChangesAsync();
            }

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "ProductImageDeleted",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, ImageId = imageId })
            });

            return NoContent();
        }

        // PUT: api/v{version}/products/{productId}/images/{imageId}/primary
        [HttpPut("{productId}/images/{imageId}/primary")]
        [Authorize(Policy = "CanManageCatalog")]
        public async Task<IActionResult> SetPrimaryImage(int productId, int imageId)
        {
            var product = await _db.Products
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.Id == productId);
            if (product == null) return NotFound();

            var img = product.ProductImages.FirstOrDefault(pi => pi.Id == imageId);
            if (img == null) return NotFound();

            product.Image = img.Image; // legacy primary pointer
            await _db.SaveChangesAsync();

            _cache.InvalidateAll();

            await _securityAudit.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                Action = "ProductPrimaryImageSet",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Info,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Request.Headers.UserAgent.ToString(),
                RequestPath = Request.Path,
                MetadataJson = JsonSerializer.Serialize(new { ProductId = productId, ImageId = imageId })
            });

            return NoContent();
        }

        // ----- helpers -----

        private async Task<string?> UploadImageToR2(IFormFile? imageFile, int productId, CancellationToken ct)
        {
            if (imageFile == null || imageFile.Length == 0)
                return null;

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            var extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
                throw new InvalidOperationException($"Invalid file type. Allowed: {string.Join(", ", allowedExtensions)}");

            if (imageFile.Length > 10 * 1024 * 1024)
                throw new InvalidOperationException("File size exceeds 10MB.");

            var objectKey = $"products/{productId}/{Guid.NewGuid()}{extension}";
            await using var stream = imageFile.OpenReadStream();
            await _r2Storage.UploadImageAsync(stream, objectKey, imageFile.ContentType, ct);

            return objectKey;
        }

        // Concurrency bump removed: no longer using RowVersion for optimistic concurrency.

        private string? GetImageUrl(ProductImage pi, bool canViewAll)
        {
            if (!string.IsNullOrEmpty(pi.ImageKey))
            {
                return _imageSigning.GetSignedImageUrl(pi.ImageKey);
            }
            return null;
        }

        private List<string> GetProductImageUrls(IEnumerable<ProductImage> images, bool canViewAll)
        {
            return images
                .OrderBy(pi => pi.Id)
                .Select(pi => GetImageUrl(pi, canViewAll))
                .Where(url => !string.IsNullOrEmpty(url))
                .ToList()!;
        }

        private ProductDTO MapToProductDTO(Product p, bool canViewAll)
        {
            return new ProductDTO
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description ?? string.Empty,
                CategoryId = p.CategoryId,
                CategoryName = p.Category?.Name,
                Images = GetProductImageUrls(p.ProductImages, canViewAll),
                OptionGroups = p.OptionGroups
                    .OrderBy(g => g.Id)
                    .Select(g => new OptionGroupDTO
                    {
                        Id = g.Id,
                        Name = g.Name,
                        IsRequired = g.IsRequired,
                        Options = g.Options.Select(o => new OptionDTO
                        {
                            Id = o.Id,
                            Name = o.Name,
                            Price = o.Price
                        }).ToList()
                    })
                    .ToList(),
                InStock = p.InStock
            };
        }
    }
}
