using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Authorization;
using Wexar.Data;
using Wexar.Models;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class RolesController : Controller
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public RolesController(RoleManager<ApplicationRole> roleManager, UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _roleManager = roleManager;
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var roles = await _roleManager.Roles.ToListAsync();
            var model = new List<AdminRoleListVm>();

            foreach (var role in roles)
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name!);
                var permissions = await _context.RolePermissions
                    .Where(rp => rp.RoleId == role.Id)
                    .Include(rp => rp.Permission)
                    .Select(rp => rp.Permission.Name)
                    .ToListAsync();

                model.Add(new AdminRoleListVm
                {
                    Id = role.Id,
                    Name = role.Name!,
                    Description = role.Description,
                    IsSystem = role.IsSystem,
                    UserCount = usersInRole.Count,
                    Permissions = permissions
                });
            }

            return View(model);
        }

        public async Task<IActionResult> EditPermissions(string id)
        {
            var role = await _roleManager.FindByIdAsync(id);
            if (role == null) return NotFound();

            var allPermissions = await _context.Permissions.ToListAsync();
            var rolePermissionIds = await _context.RolePermissions
                .Where(rp => rp.RoleId == id)
                .Select(rp => rp.PermissionId)
                .ToListAsync();

            var model = new AdminRolePermissionsEditVm
            {
                RoleId = role.Id,
                RoleName = role.Name!,
                Permissions = allPermissions.Select(p => new PermissionToggleVm
                {
                    PermissionId = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    IsGranted = rolePermissionIds.Contains(p.Id)
                }).ToList()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPermissions(AdminRolePermissionsEditVm model)
        {
            var existing = await _context.RolePermissions
                .Where(rp => rp.RoleId == model.RoleId)
                .ToListAsync();
            _context.RolePermissions.RemoveRange(existing);

            foreach (var perm in model.Permissions.Where(p => p.IsGranted))
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = model.RoleId,
                    PermissionId = perm.PermissionId
                });
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Permissions updated. Users must re-login for changes to take effect.";
            return RedirectToAction("Index");
        }
    }
}
