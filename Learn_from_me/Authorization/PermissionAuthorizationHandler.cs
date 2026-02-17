using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace OvensHug.Authorization
{
    /// <summary>
    /// Authorization handler that verifies whether the current user has a given
    /// permission.  Permissions are associated with roles via the RolePermission
    /// table.  Users inherit permissions from all of their roles.
    /// </summary>
    public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ApplicationDbContext _db;

        public PermissionAuthorizationHandler(
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            ApplicationDbContext db)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _db = db;
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
        {
            if (context.User?.Identity == null || !context.User.Identity.IsAuthenticated)
            {
                return;
            }

            var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return;
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return;
            }

            // Inactive users cannot pass authorization
            if (user.IsActive == false)
            {
                return;
            }

            // Get role names assigned to the user
            var roleNames = await _userManager.GetRolesAsync(user);
            if (roleNames == null || roleNames.Count == 0)
            {
                return;
            }
            // Translate role names into role IDs
            var roleIds = await _roleManager.Roles
                .Where(r => r.Name != null && roleNames.Contains(r.Name))
                .Select(r => r.Id)
                .ToListAsync();

            if (roleIds.Count == 0)
            {
                return;
            }

            // Check if any of the user's roles has the required permission
            var hasPermission = await _db.RolePermissions
                .Include(rp => rp.Permission)
                .AnyAsync(rp => roleIds.Contains(rp.RoleId) && rp.Permission.Name == requirement.PermissionName);

            if (hasPermission)
            {
                context.Succeed(requirement);
            }
        }
    }
}