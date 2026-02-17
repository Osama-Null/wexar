using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wexar.Models;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.StoreManager.Controllers
{
    [Area("StoreManager")]
    [Authorize(Roles = "StoreManager,Admin")]
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public ProfileController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            var roles = await _userManager.GetRolesAsync(user);
            var model = new AdminProfileVm
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email!,
                Roles = roles.ToList(),
                MemberSince = user.CreatedAt
            };

            return View(model);
        }
    }
}
