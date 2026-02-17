using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using OvensHug.Data;
using OvensHug.Models;
using Microsoft.EntityFrameworkCore;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.Services;
using OvensHug.Authorization;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Provides administrative CRUD operations for managing application users
    /// and their role assignments.  User management endpoints require
    /// CanManageUsers permission. Permission/Role listing requires CanManageAll.
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ApplicationDbContext _db;
        private readonly ISecurityAuditService _securityAudit;
        private readonly IUserAccessService _userAccess;
        private readonly IAuthorizationService _authService;

        public AdminController(
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            ApplicationDbContext db,
            ISecurityAuditService securityAudit,
            IUserAccessService userAccess,
            IAuthorizationService authService)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _db = db;
            _securityAudit = securityAudit;
            _userAccess = userAccess;
            _authService = authService;
        }

        /// <summary>
        /// Returns a paginated list of users along with their roles.  The
        /// results are ordered by email address.  Pagination parameters are
        /// optional; defaults will return the first page of 20 users.  Pagination
        /// metadata is returned via X-Total-Count, X-Page-Number and X-Page-Size headers.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpGet("users/all")]
        public async Task<ActionResult<IEnumerable<AdminUserResponseDTO>>> GetUsers(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20)
        {
            if (pageNumber < 1 || pageSize < 1)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Invalid paging parameters",
                    Detail = "Page number and page size must be greater than zero."
                });
            }
            var query = _userManager.Users
                .OrderBy(u => u.Email);
            var total = await query.CountAsync();
            var users = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            var result = new List<AdminUserResponseDTO>(users.Count);
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                result.Add(new AdminUserResponseDTO
                {
                    Id = user.Id,
                    Email = user.Email!,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Phone = user.PhoneNumber!,
                    Roles = roles
                });
            }
            Response.Headers["X-Total-Count"] = total.ToString();
            Response.Headers["X-Page-Number"] = pageNumber.ToString();
            Response.Headers["X-Page-Size"] = pageSize.ToString();
            return Ok(result);
        }

        /// <summary>
        /// Retrieves a single user by identifier.  Returns 404 if the user
        /// does not exist.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpGet("users/{id}")]
        public async Task<ActionResult<AdminUserResponseDTO>> GetUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }
            var roles = await _userManager.GetRolesAsync(user);
            var dto = new AdminUserResponseDTO
            {
                Id = user.Id,
                Email = user.Email!,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Phone = user.PhoneNumber!,
                Roles = roles
            };
            return Ok(dto);
        }

        /// <summary>
        /// Creates a new user.  The caller must supply at least an email
        /// address, password, phone number, first and last name.  Optionally
        /// a list of roles can be provided; if omitted the user will be
        /// assigned to the default "User" role.  Returns 201 Created with
        /// the location header pointing to the newly created user.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpPost("users/create")]
        public async Task<ActionResult<AdminUserResponseDTO>> CreateUser([FromBody] AdminUserCreateDTO model)
        {
            if (!ModelState.IsValid)
            {
                var problem = new ValidationProblemDetails(ModelState)
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "Validation failed",
                    Detail = "One or more validation errors occurred. See the 'errors' field for details."
                };
                return UnprocessableEntity(problem);
            }
            // Determine roles; default to "User" if none provided
            var requestedRoles = (model.Roles?.ToList() ?? new List<string> { "User" })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var roleName in requestedRoles)
            {
                if (!await _roleManager.RoleExistsAsync(roleName))
                {
                    return BadRequest(new ProblemDetails
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "Invalid role",
                        Detail = $"Role '{roleName}' does not exist."
                    });
                }
            }
            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                PhoneNumber = model.Phone,
                EmailConfirmed = true
            };
            var createResult = await _userManager.CreateAsync(user, model.Password);
            if (!createResult.Succeeded)
            {
                var errors = createResult.Errors.Select(e => e.Description).ToList();
                return BadRequest(new { Errors = errors });
            }
            var roleResult = await _userManager.AddToRolesAsync(user, requestedRoles);
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                var errors = roleResult.Errors.Select(e => e.Description).ToList();
                return BadRequest(new { Errors = errors });
            }

            // Create a Customer record if the user is assigned the "User" role
            if (requestedRoles.Any(r => r.Equals("User", StringComparison.OrdinalIgnoreCase)))
            {
                var customer = new Customer
                {
                    ApplicationUserId = user.Id,
                    Name = $"{model.FirstName} {model.LastName}",
                    Email = user.Email!,
                    PhoneNumber = model.Phone
                };
                _db.Customers.Add(customer);
            }

            await _db.SaveChangesAsync();
            var roles = await _userManager.GetRolesAsync(user);
            var responseDto = new AdminUserResponseDTO
            {
                Id = user.Id,
                Email = user.Email!,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Phone = user.PhoneNumber!,
                Roles = roles
            };
            return CreatedAtAction(nameof(GetUser), new { id = user.Id, version = (object?)RouteData.Values["version"] }, responseDto);
        }

        /// <summary>
        /// Updates an existing user.  Only fields provided in the payload
        /// will be updated.  To update role assignments, include a Roles
        /// collection containing the complete desired set of roles.  If
        /// Password is supplied the user's password will be replaced.
        /// Returns 404 NotFound if the user does not exist.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpPut("users/edit/{id}")]
        public async Task<ActionResult<AdminUserResponseDTO>> UpdateUser(string id, [FromBody] AdminUserUpdateDTO model)
        {
            if (!ModelState.IsValid)
            {
                var problem = new ValidationProblemDetails(ModelState)
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "Validation failed",
                    Detail = "One or more validation errors occurred. See the 'errors' field for details."
                };
                return UnprocessableEntity(problem);
            }
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }
            var authResult = await _authService.AuthorizeAsync(User, user, new UserManagementRequirement(UserManagementRequirement.Actions.Update));
            if (!authResult.Succeeded)
            {
                return Forbid();
            }
            bool userModified = false;
            if (!string.IsNullOrWhiteSpace(model.FirstName) && model.FirstName != user.FirstName)
            {
                user.FirstName = model.FirstName;
                userModified = true;
            }
            if (!string.IsNullOrWhiteSpace(model.LastName) && model.LastName != user.LastName)
            {
                user.LastName = model.LastName;
                userModified = true;
            }
            if (!string.IsNullOrWhiteSpace(model.Email) && model.Email != user.Email)
            {
                user.Email = model.Email;
                user.UserName = model.Email;
                userModified = true;
            }
            if (!string.IsNullOrWhiteSpace(model.Phone) && model.Phone != user.PhoneNumber)
            {
                user.PhoneNumber = model.Phone;
                userModified = true;
            }
            if (userModified)
            {
                var updateResult = await _userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    var errors = updateResult.Errors.Select(e => e.Description).ToList();
                    return BadRequest(new { Errors = errors });
                }
            }
            if (!string.IsNullOrWhiteSpace(model.Password))
            {
                var hasPassword = await _userManager.HasPasswordAsync(user);
                if (hasPassword)
                {
                    var removeRes = await _userManager.RemovePasswordAsync(user);
                    if (!removeRes.Succeeded)
                    {
                        var errors = removeRes.Errors.Select(e => e.Description).ToList();
                        return BadRequest(new { Errors = errors });
                    }
                }
                var addRes = await _userManager.AddPasswordAsync(user, model.Password);
                if (!addRes.Succeeded)
                {
                    var errors = addRes.Errors.Select(e => e.Description).ToList();
                    return BadRequest(new { Errors = errors });
                }
            }
            if (model.Roles != null)
            {
                var newRoles = model.Roles
                    .Where(r => !string.IsNullOrWhiteSpace(r))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                foreach (var roleName in newRoles)
                {
                    if (!await _roleManager.RoleExistsAsync(roleName))
                    {
                        return BadRequest(new ProblemDetails
                        {
                            Status = StatusCodes.Status400BadRequest,
                            Title = "Invalid role",
                            Detail = $"Role '{roleName}' does not exist."
                        });
                    }
                }
                var currentRoles = await _userManager.GetRolesAsync(user);
                var rolesToAdd = newRoles.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();
                var rolesToRemove = currentRoles.Except(newRoles, StringComparer.OrdinalIgnoreCase).ToList();
                if (rolesToRemove.Count > 0)
                {
                    var remRes = await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
                    if (!remRes.Succeeded)
                    {
                        var errors = remRes.Errors.Select(e => e.Description).ToList();
                        return BadRequest(new { Errors = errors });
                    }
                }
                if (rolesToAdd.Count > 0)
                {
                    var addRes = await _userManager.AddToRolesAsync(user, rolesToAdd);
                    if (!addRes.Succeeded)
                    {
                        var errors = addRes.Errors.Select(e => e.Description).ToList();
                        return BadRequest(new { Errors = errors });
                    }
                }
            }
            var updatedRoles = await _userManager.GetRolesAsync(user);
            var hasUserRole = updatedRoles.Any(r => r.Equals("User", StringComparison.OrdinalIgnoreCase));
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == user.Id);

            // Create Customer record if user now has "User" role but no Customer exists
            if (hasUserRole && customer == null)
            {
                customer = new Customer
                {
                    ApplicationUserId = user.Id,
                    Name = $"{user.FirstName} {user.LastName}",
                    Email = user.Email!,
                    PhoneNumber = user.PhoneNumber
                };
                _db.Customers.Add(customer);
                await _db.SaveChangesAsync();
            }
            else if (customer != null)
            {
                bool custModified = false;
                if (!string.IsNullOrWhiteSpace(model.FirstName) || !string.IsNullOrWhiteSpace(model.LastName))
                {
                    var fname = model.FirstName ?? user.FirstName;
                    var lname = model.LastName ?? user.LastName;
                    var fullName = $"{fname} {lname}";
                    if (customer.Name != fullName)
                    {
                        customer.Name = fullName;
                        custModified = true;
                    }
                }
                if (!string.IsNullOrWhiteSpace(model.Email) && customer.Email != model.Email)
                {
                    customer.Email = model.Email;
                    custModified = true;
                }
                if (!string.IsNullOrWhiteSpace(model.Phone) && customer.PhoneNumber != model.Phone)
                {
                    customer.PhoneNumber = model.Phone;
                    custModified = true;
                }
                if (custModified)
                {
                    _db.Customers.Update(customer);
                    await _db.SaveChangesAsync();
                }
            }
            var responseDto = new AdminUserResponseDTO
            {
                Id = user.Id,
                Email = user.Email!,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Phone = user.PhoneNumber!,
                Roles = updatedRoles
            };
            return Ok(responseDto);
        }

        /// <summary>
        /// Deletes an existing user and associated customer record.  Returns
        /// 204 NoContent on successful deletion or 404 if the user does not
        /// exist.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpDelete("users/delete/{id}")]
        public async Task<IActionResult> DeleteUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }
            var authResult = await _authService.AuthorizeAsync(User, user, new UserManagementRequirement(UserManagementRequirement.Actions.Deactivate));
            if (!authResult.Succeeded)
            {
                return Forbid();
            }

            var activeAssignments = await _db.DeliveryAssignments
                .AnyAsync(d => d.DeliveryAgentId == user.Id && d.Status != DeliveryStatus.Delivered && d.Status != DeliveryStatus.Failed);
            if (activeAssignments)
            {
                return BadRequest(new { Errors = new[] { "Cannot delete user with active delivery assignments. Reassign or cancel them first." } });
            }

            await _db.LoginOtps.Where(o => o.UserId == user.Id).ExecuteDeleteAsync();
            await _db.EmailEvents.Where(e => e.UserId == user.Id).ExecuteDeleteAsync();
            await _db.DeliveryAssignments.Where(d => d.DeliveryAgentId == user.Id).ExecuteDeleteAsync();
            await _db.DeliveryAssignmentHistories.Where(h => h.ChangedByUserId == user.Id).ExecuteDeleteAsync();

            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.ApplicationUserId == user.Id);

            if (customer != null)
            {
                var cart = await _db.Carts.Include(c => c.CartItems).FirstOrDefaultAsync(c => c.CustomerId == customer.Id);
                if (cart != null)
                {
                    await _db.CartItemOptions.Where(cio => cio.CartItem.CartId == cart.Id).ExecuteDeleteAsync();
                    _db.CartItems.RemoveRange(cart.CartItems);
                    _db.Carts.Remove(cart);
                }
            }

            if (customer != null)
            {
                _db.Customers.Remove(customer);
            }

            await _db.SaveChangesAsync();

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                var errors = result.Errors.Select(e => e.Description).ToList();
                return BadRequest(new { Errors = errors });
            }
            return NoContent();
        }

        /// <summary>
        /// Returns all available permissions in the system.
        /// Used by admin UIs to populate role management interfaces.
        /// </summary>
        [Authorize(Policy = "CanManageAll")]
        [HttpGet("permissions")]
        public async Task<ActionResult<IEnumerable<PermissionDTO>>> GetAllPermissions()
        {
            var permissions = await _db.Permissions
                .OrderBy(p => p.Name)
                .Select(p => new PermissionDTO
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    IsSystem = p.IsSystem
                })
                .ToListAsync();

            return Ok(permissions);
        }

        /// <summary>
        /// Returns all available roles in the system with their assigned permissions.
        /// Used by admin UIs for role management.
        /// </summary>
        [Authorize(Policy = "CanManageAll")]
        [HttpGet("roles")]
        public async Task<ActionResult<IEnumerable<RoleWithPermissionsDTO>>> GetAllRoles()
        {
            var roles = await _roleManager.Roles.ToListAsync();
            var result = new List<RoleWithPermissionsDTO>();

            foreach (var role in roles)
            {
                var permissionNames = await _db.RolePermissions
                    .Include(rp => rp.Permission)
                    .Where(rp => rp.RoleId == role.Id)
                    .Select(rp => rp.Permission.Name)
                    .ToListAsync();

                result.Add(new RoleWithPermissionsDTO
                {
                    Id = role.Id,
                    Name = role.Name ?? "",
                    Description = role.Description,
                    IsSystem = role.IsSystem,
                    Permissions = permissionNames
                });
            }

            return Ok(result.OrderBy(r => r.Name));
        }

        /// <summary>
        /// Gets the access status of a user including lockout state, active status, and MFA status.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpGet("users/{id}/access-status")]
        public async Task<ActionResult<UserAccessStatusDTO>> GetUserAccessStatus(string id)
        {
            var targetUser = await _userManager.FindByIdAsync(id);
            if (targetUser == null)
            {
                return NotFound();
            }
            var authResult = await _authService.AuthorizeAsync(User, targetUser, new UserManagementRequirement(UserManagementRequirement.Actions.View));
            if (!authResult.Succeeded)
            {
                return Forbid();
            }
            var status = await _userAccess.GetAccessStatusAsync(id);
            return Ok(status);
        }

        /// <summary>
        /// Updates user access settings (active status, force password reset).
        /// Cannot be used to modify privileged accounts unless caller has sufficient privileges.
        /// </summary>
        [Authorize(Policy = "CanManageUsers")]
        [HttpPut("users/{id}/access-status")]
        public async Task<ActionResult<UserAccessStatusDTO>> UpdateUserAccessStatus(string id, [FromBody] UserAccessUpdateDTO model)
        {
            var targetUser = await _userManager.FindByIdAsync(id);
            if (targetUser == null)
            {
                return NotFound();
            }
            var authResult = await _authService.AuthorizeAsync(User, targetUser, new UserManagementRequirement(UserManagementRequirement.Actions.Update));
            if (!authResult.Succeeded)
            {
                return Forbid();
            }
            if (model.IsActive.HasValue)
            {
                await _userAccess.SetActiveStatusAsync(targetUser, model.IsActive.Value, User);
            }
            if (model.ForcePasswordReset.HasValue)
            {
                await _userAccess.SetForcePasswordResetAsync(targetUser, model.ForcePasswordReset.Value, User);
            }
            var status = await _userAccess.GetAccessStatusAsync(id);
            return Ok(status);
        }

        /// <summary>
        /// Gets paginated security audit logs. Only accessible to users with CanManageAudit permission.
        /// Returns a paginated response with items, totalCount, page, pageSize, and totalPages.
        /// </summary>
        [Authorize(Policy = "CanManageAudit")]
        [HttpGet("audit-logs")]
        public async Task<ActionResult<PaginatedResponseDTO<SecurityAuditLogDTO>>> GetAuditLogs(
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            [FromQuery] string? action,
            [FromQuery] string? actorUserId,
            [FromQuery] string? targetUserId,
            [FromQuery] AuditSeverity? minSeverity,
            [FromQuery] string? controller,
            [FromQuery] string? category,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1 || pageSize < 1)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Invalid paging parameters",
                    Detail = "Page and page size must be greater than zero."
                });
            }
            var query = new SecurityAuditQuery
            {
                StartDate = startDate,
                EndDate = endDate,
                Action = action,
                ActorUserId = actorUserId,
                TargetUserId = targetUserId,
                MinSeverity = minSeverity,
                Controller = controller,
                Category = category,
                PageNumber = page,
                PageSize = pageSize
            };
            var logs = await _securityAudit.GetLogsAsync(query);
            var totalCount = await _securityAudit.GetTotalCountAsync(query);
            var items = logs.Select(log => new SecurityAuditLogDTO
            {
                Id = log.Id,
                ActorEmail = log.ActorEmail,
                TargetEmail = log.TargetEmail,
                Action = log.Action,
                Result = log.Result.ToString(),
                Severity = log.Severity.ToString(),
                TimestampUtc = log.Timestamp,
                IpAddress = log.IpAddress,
                CorrelationId = log.CorrelationId,
                Controller = log.Controller,
                Category = log.Category
            }).ToList();
            return Ok(new PaginatedResponseDTO<SecurityAuditLogDTO>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            });
        }
    }
}
