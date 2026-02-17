using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Data;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.StoreManager;

namespace Wexar.Areas.StoreManager.Controllers
{
    [Area("StoreManager")]
    [Authorize(Roles = "StoreManager,Admin")]
    public class StaffController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IStoreService _storeService;

        public StaffController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IStoreService storeService)
        {
            _context = context;
            _userManager = userManager;
            _storeService = storeService;
        }

        private async Task<int?> GetCurrentStoreIdAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return null;
            var stores = await _storeService.GetStoresByUserAsync(user.Id);
            return stores.FirstOrDefault()?.Id;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = await GetCurrentStoreIdAsync();
            if (storeId == null) return RedirectToAction("Register", "Shop");

            var staff = await _context.StoreUsers
                .Include(su => su.User)
                .Where(su => su.StoreId == storeId)
                .Select(su => new StoreStaffListVm
                {
                    UserId = su.UserId,
                    FullName = $"{su.User.FirstName} {su.User.LastName}",
                    Email = su.User.Email!,
                    StoreRole = su.StoreRole.ToString(),
                    IsActive = su.IsActive,
                    JoinedAt = su.CreatedAt
                }).ToListAsync();

            return View(staff);
        }

        public IActionResult Invite()
        {
            return View(new StaffInviteVm());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Invite(StaffInviteVm model)
        {
            if (!ModelState.IsValid) return View(model);

            var storeId = await GetCurrentStoreIdAsync();
            if (storeId == null) return RedirectToAction("Register", "Shop");

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError("Email", "User not found. They must register first.");
                return View(model);
            }

            var existing = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.StoreId == storeId && su.UserId == user.Id);
            if (existing != null)
            {
                ModelState.AddModelError("Email", "User is already a member of this store.");
                return View(model);
            }

            if (!Enum.TryParse<StoreRole>(model.StoreRole, out var storeRole))
                storeRole = StoreRole.Employee;

            _context.StoreUsers.Add(new StoreUser
            {
                StoreId = storeId.Value,
                UserId = user.Id,
                StoreRole = storeRole,
                IsActive = true
            });
            await _context.SaveChangesAsync();

            if (!await _userManager.IsInRoleAsync(user, "StoreManager") && !await _userManager.IsInRoleAsync(user, "Employee"))
            {
                await _userManager.AddToRoleAsync(user, "Employee");
            }

            TempData["Success"] = $"{user.FirstName} {user.LastName} added to store.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(string userId)
        {
            var storeId = await GetCurrentStoreIdAsync();
            if (storeId == null) return NotFound();

            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.StoreId == storeId && su.UserId == userId);
            if (storeUser == null) return NotFound();

            storeUser.IsActive = !storeUser.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = storeUser.IsActive ? "Staff member activated." : "Staff member deactivated.";
            return RedirectToAction("Index");
        }
    }
}
