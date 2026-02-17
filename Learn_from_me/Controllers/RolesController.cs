using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;

namespace OvensHug.Controllers
{
    /// <summary>
    /// Provides management endpoints for roles and permissions.
    /// 
    /// RBAC Model:
    /// - System Roles (Owner, Developer, Admin, Employee, DeliveryAgent, User) are IMMUTABLE
    /// - System Permissions are predefined and IMMUTABLE
    /// - Custom Roles can be created, edited, and deleted
    /// - Permissions can only be assigned/unassigned to Custom Roles
    /// </summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    [Authorize]
    public class RolesController : ControllerBase
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;

        private static readonly HashSet<string> SystemRoleNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Owner", "Developer", "Admin", "Employee", "DeliveryAgent", "User"
        };

        public RolesController(
            RoleManager<ApplicationRole> roleManager,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db)
        {
            _roleManager = roleManager;
            _userManager = userManager;
            _db = db;
        }

        /// <summary>
        /// List all roles with their associated permissions.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<ActionResult<IEnumerable<RoleDTO>>> GetRoles()
        {
            var roles = await _roleManager.Roles.ToListAsync();
            var roleDtos = new List<RoleDTO>();

            foreach (var role in roles)
            {
                var permissions = await _db.RolePermissions
                    .Where(rp => rp.RoleId == role.Id)
                    .Include(rp => rp.Permission)
                    .Select(rp => new PermissionDTO
                    {
                        Id = rp.Permission.Id,
                        Name = rp.Permission.Name,
                        Description = rp.Permission.Description,
                        IsSystem = rp.Permission.IsSystem
                    })
                    .ToListAsync();

                var userCount = (await _userManager.GetUsersInRoleAsync(role.Name!)).Count;

                roleDtos.Add(new RoleDTO
                {
                    Id = role.Id,
                    Name = role.Name!,
                    Description = role.Description,
                    IsSystem = role.IsSystem,
                    Permissions = permissions,
                    UserCount = userCount
                });
            }

            return Ok(roleDtos);
        }

        /// <summary>
        /// Get a single role by ID.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpGet("{roleId}")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<ActionResult<RoleDTO>> GetRole(string roleId)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            var permissions = await _db.RolePermissions
                .Where(rp => rp.RoleId == role.Id)
                .Include(rp => rp.Permission)
                .Select(rp => new PermissionDTO
                {
                    Id = rp.Permission.Id,
                    Name = rp.Permission.Name,
                    Description = rp.Permission.Description,
                    IsSystem = rp.Permission.IsSystem
                })
                .ToListAsync();

            var userCount = (await _userManager.GetUsersInRoleAsync(role.Name!)).Count;

            return Ok(new RoleDTO
            {
                Id = role.Id,
                Name = role.Name!,
                Description = role.Description,
                IsSystem = role.IsSystem,
                Permissions = permissions,
                UserCount = userCount
            });
        }

        /// <summary>
        /// Create a new custom role.
        /// Requires CanManageRoles or CanManageAll permission.
        /// System role names (Owner, Developer, Admin, Employee, DeliveryAgent, User) are reserved.
        /// </summary>
        [HttpPost]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<IActionResult> CreateRole([FromBody] RoleCreateDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var roleName = model.Name.Trim();

            if (SystemRoleNames.Contains(roleName))
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "Reserved role name",
                    Detail = $"'{roleName}' is a reserved system role name and cannot be used for custom roles."
                });

            if (await _roleManager.RoleExistsAsync(roleName))
                return Conflict(new ProblemDetails
                {
                    Status = 409,
                    Title = "Role already exists",
                    Detail = $"A role with name '{roleName}' already exists."
                });

            var newRole = new ApplicationRole(roleName, isSystem: false, description: model.Description);
            var result = await _roleManager.CreateAsync(newRole);

            if (!result.Succeeded)
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });

            // Assign permissions if provided
            if (model.Permissions != null && model.Permissions.Count > 0)
            {
                var validPermissions = await _db.Permissions
                    .Where(p => model.Permissions.Contains(p.Name))
                    .ToListAsync();

                foreach (var perm in validPermissions)
                {
                    _db.RolePermissions.Add(new RolePermission
                    {
                        RoleId = newRole.Id,
                        PermissionId = perm.Id
                    });
                }
                await _db.SaveChangesAsync();
            }

            var createdRole = await _roleManager.FindByNameAsync(roleName);
            return CreatedAtAction(nameof(GetRole), new { roleId = createdRole?.Id }, new RoleDTO
            {
                Id = createdRole!.Id,
                Name = createdRole.Name!,
                Description = createdRole.Description,
                IsSystem = false,
                Permissions = new(),
                UserCount = 0
            });
        }

        /// <summary>
        /// Update a custom role (name and/or description).
        /// System roles cannot be updated.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpPut("{roleId}")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<IActionResult> UpdateRole(string roleId, [FromBody] RoleUpdateDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            if (role.IsSystem)
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "System role cannot be modified",
                    Detail = $"'{role.Name}' is a system role and cannot be modified."
                });

            if (!string.IsNullOrWhiteSpace(model.Name))
            {
                var newName = model.Name.Trim();

                if (SystemRoleNames.Contains(newName))
                    return BadRequest(new ProblemDetails
                    {
                        Status = 400,
                        Title = "Reserved role name",
                        Detail = $"'{newName}' is a reserved system role name."
                    });

                if (!newName.Equals(role.Name, StringComparison.OrdinalIgnoreCase))
                {
                    if (await _roleManager.RoleExistsAsync(newName))
                        return Conflict(new ProblemDetails
                        {
                            Status = 409,
                            Title = "Role name already exists",
                            Detail = $"A role with name '{newName}' already exists."
                        });

                    role.Name = newName;
                    role.NormalizedName = newName.ToUpperInvariant();
                }
            }

            if (model.Description != null)
                role.Description = model.Description;

            var result = await _roleManager.UpdateAsync(role);
            if (!result.Succeeded)
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });

            return NoContent();
        }

        /// <summary>
        /// Delete a custom role.
        /// System roles cannot be deleted.
        /// Roles with assigned users cannot be deleted.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpDelete("{roleId}")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<IActionResult> DeleteRole(string roleId)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            if (role.IsSystem)
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "System role cannot be deleted",
                    Detail = $"'{role.Name}' is a system role and cannot be deleted."
                });

            var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name!);
            if (usersInRole.Count > 0)
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "Role has assigned users",
                    Detail = $"Cannot delete role '{role.Name}' because it has {usersInRole.Count} user(s) assigned. Remove all users from this role first."
                });

            // Remove all role-permission assignments
            var assignments = _db.RolePermissions.Where(rp => rp.RoleId == roleId);
            _db.RolePermissions.RemoveRange(assignments);
            await _db.SaveChangesAsync();

            var result = await _roleManager.DeleteAsync(role);
            if (!result.Succeeded)
                return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });

            return NoContent();
        }

        /// <summary>
        /// Set permissions for a custom role (replaces existing permissions).
        /// System roles cannot have their permissions modified.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpPut("{roleId}/permissions")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<IActionResult> SetPermissions(string roleId, [FromBody] RolePermissionAssignDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            if (role.IsSystem)
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "System role permissions cannot be modified",
                    Detail = $"'{role.Name}' is a system role. System role permissions are managed by the system."
                });

            // Get valid permissions
            var validPermissions = await _db.Permissions
                .Where(p => model.Permissions.Contains(p.Name))
                .ToListAsync();

            // Remove existing assignments
            var existingAssignments = _db.RolePermissions.Where(rp => rp.RoleId == roleId);
            _db.RolePermissions.RemoveRange(existingAssignments);

            // Add new assignments
            foreach (var perm in validPermissions)
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = perm.Id
                });
            }

            await _db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// Add permissions to a custom role (additive).
        /// System roles cannot have permissions added.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpPost("{roleId}/permissions")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<IActionResult> AddPermissions(string roleId, [FromBody] RolePermissionAssignDTO model)
        {
            if (!ModelState.IsValid)
                return UnprocessableEntity(ModelState);

            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            if (role.IsSystem)
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "System role permissions cannot be modified",
                    Detail = $"'{role.Name}' is a system role. System role permissions are managed by the system."
                });

            var existingPermIds = (await _db.RolePermissions
                .Where(rp => rp.RoleId == roleId)
                .Select(rp => rp.PermissionId)
                .ToListAsync())
                .ToHashSet();

            var permissionsToAdd = await _db.Permissions
                .Where(p => model.Permissions.Contains(p.Name) && !existingPermIds.Contains(p.Id))
                .ToListAsync();

            foreach (var perm in permissionsToAdd)
            {
                _db.RolePermissions.Add(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = perm.Id
                });
            }

            await _db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// Remove a permission from a custom role.
        /// System roles cannot have permissions removed.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpDelete("{roleId}/permissions/{permissionName}")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<IActionResult> RemovePermission(string roleId, string permissionName)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            if (role.IsSystem)
                return BadRequest(new ProblemDetails
                {
                    Status = 400,
                    Title = "System role permissions cannot be modified",
                    Detail = $"'{role.Name}' is a system role. System role permissions are managed by the system."
                });

            var permission = await _db.Permissions.FirstOrDefaultAsync(p => p.Name == permissionName);
            if (permission == null)
                return NotFound(new ProblemDetails
                {
                    Status = 404,
                    Title = "Permission not found",
                    Detail = $"Permission '{permissionName}' does not exist."
                });

            var assignment = await _db.RolePermissions
                .FirstOrDefaultAsync(rp => rp.RoleId == roleId && rp.PermissionId == permission.Id);

            if (assignment == null)
                return NotFound(new ProblemDetails
                {
                    Status = 404,
                    Title = "Permission not assigned",
                    Detail = $"Permission '{permissionName}' is not assigned to role '{role.Name}'."
                });

            _db.RolePermissions.Remove(assignment);
            await _db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// List all system permissions available for assignment.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpGet("permissions")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<ActionResult<IEnumerable<PermissionDTO>>> GetPermissions()
        {
            var permissions = await _db.Permissions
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
        /// Get users assigned to a specific role.
        /// Requires CanManageRoles or CanManageAll permission.
        /// </summary>
        [HttpGet("{roleId}/users")]
        [Authorize(Policy = "CanManageRoles")]
        public async Task<ActionResult<IEnumerable<object>>> GetUsersInRole(string roleId)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return NotFound();

            var users = await _userManager.GetUsersInRoleAsync(role.Name!);
            var userDtos = users.Select(u => new
            {
                u.Id,
                u.UserName,
                u.Email,
                u.FirstName,
                u.LastName
            });

            return Ok(userDtos);
        }

        /// <summary>
        /// Get effective permissions for a user (union of all role permissions).
        /// Requires CanManageUsers or CanManageAll permission.
        /// </summary>
        [HttpGet("users/{userId}/effective-permissions")]
        [Authorize(Policy = "CanManageUsers")]
        public async Task<ActionResult<IEnumerable<PermissionDTO>>> GetEffectivePermissions(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return NotFound();

            var roleNames = await _userManager.GetRolesAsync(user);
            var roleIds = await _roleManager.Roles
                .Where(r => r.Name != null && roleNames.Contains(r.Name))
                .Select(r => r.Id)
                .ToListAsync();

            var permissions = await _db.RolePermissions
                .Where(rp => roleIds.Contains(rp.RoleId))
                .Include(rp => rp.Permission)
                .Select(rp => rp.Permission)
                .Distinct()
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
    }
}
